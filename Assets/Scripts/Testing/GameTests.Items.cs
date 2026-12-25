#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Economy;
using KingOfNothing.Game;
using KingOfNothing.Goblins;
using KingOfNothing.Interaction;
using KingOfNothing.Lore;
using KingOfNothing.Special;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Features;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Navigation;
using KingOfNothing.World.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace KingOfNothing.Testing
{
    /// <summary>Inventory, carrying, torches, books and plants.</summary>
    public partial class GameTests
    {
        static InventoryItem Item(Villager v, SpawnableDefinition d) => v.FindItem(d.name);

        IEnumerator S_InventoryButtons()
        {
            var v = V(Vector2.zero);
            var w = V(new Vector2(2f, 0f));
            yield return Wait(0.2f);
            // a slot holds ten
            int took = v.AddStack(C.wood.name, 12);
            var counts = new List<string>();
            foreach (var i in v.Inventory) counts.Add(i.Count.ToString());
            Check("ENV-002", took == 12 && v.Inventory.Count == 2 && v.Inventory[0].Count == 10 && v.Inventory[1].Count == 2, $"12 odun alınca yuvalar: {string.Join(" + ", counts)}");
            int more = v.AddStack(C.wood.name, 30);
            Check("ENV-002", more == 8 && v.RoomFor(C.wood.name) == 0, $"30 daha denenince yalnız {more} alındı (2 yuva x 10)");
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            // everything can be put down
            var bad = new List<string>();
            int n = 0, bones = 0;
            foreach (var d in StartingPartySpawner.Instance.Generator.FullDeveloperPalette())
            {
                if (d == null || (d.Kind != WorldObjectKind.Item && d.Kind != WorldObjectKind.Bone && d.Kind != WorldObjectKind.Skull && !d.IsCollectable) || !d.MovableByCharacters || d.name.Contains("Giant") || d.Footprint != Vector2Int.one) continue;
                n++;
                if (v.AddStack(d.name, 3) != 3) { bad.Add(d.DisplayName + " (alınmadı)"); continue; }
                bool bone = d.Kind == WorldObjectKind.Bone || d.Kind == WorldObjectKind.Skull;
                if (bone) bones++;
                int before = CountOnGround(d, v.GroundPoint, 4f);
                var it = Item(v, d);
                bool ran = ItemButton(v, it, bone ? "Yere koy" : "Yere bırak");
                yield return null;
                yield return null;
                if (bone) yield return Until(() => CountOnGround(d, v.GroundPoint, 4f) > before, 3f);
                int after = CountOnGround(d, v.GroundPoint, 4f);
                if (!ran || after <= before) bad.Add($"{d.DisplayName} (düğme {(ran ? "var" : "yok")}, yerde {after - before})");
                if (bone && Item(v, d) == null && after <= before) bad.Add(d.DisplayName + " kayboldu");
                foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
                ClearArena();
            }
            Check("ENV-004", bad.Count == 0, $"Oyundaki {n} taşınabilir eşyanın hepsi tek tek alınıp \"Yere bırak\" / \"Yere koy\" ile bırakıldı" + (bad.Count > 0 ? "; sorunlu: " + string.Join(", ", bad) : ""));
            Check("ENV-005", bad.Count == 0, $"{n} eşya tanımı da bulundu ve bırakıldı (kemik / kafatası: {bones})");
            // eat
            v.AddStack(C.bread.name, 5);
            v.Needs.Satiety.Set(30f);
            float s0 = v.Needs.Satiety.current;
            ItemButton(v, Item(v, C.bread), "Ye");
            float s1 = v.Needs.Satiety.current;
            Check("ENV-006", Mathf.Abs(s1 - s0 - C.bread.FoodValue) < 0.5f && Item(v, C.bread).Count == 4, $"Tokluk 30'dayken: {F(s0)} -> {F(s1)}, ekmek 5 -> {Item(v, C.bread).Count}");
            v.Needs.Satiety.Set(70f);
            s0 = v.Needs.Satiety.current;
            ItemButton(v, Item(v, C.bread), "Ye");
            s1 = v.Needs.Satiety.current;
            Check("ENV-006", Mathf.Abs(s1 - s0 - C.bread.FoodValue) < 0.5f && Item(v, C.bread).Count == 3, $"Tokluk 70'teyken: {F(s0)} -> {F(s1)}, ekmek 4 -> {Item(v, C.bread).Count}");
            v.AddStack(C.wood.name, 4);
            Check("ENV-007", !ItemButtonShown(v, Item(v, C.wood), "Ye") && ItemButtonShown(v, Item(v, C.bread), "Ye"), "Odunda \"Ye\" düğmesi yok, ekmekte var");
            // store
            var store = B(BuildingType.Storage, new Vector2(5f, 2f));
            yield return Wait(0.3f);
            int had = store.Inventory != null ? Building.TreasuryCount(C.wood) : -1;
            bool pressed = ItemButton(v, Item(v, C.wood), "Depoya koy");
            yield return Until(() => Item(v, C.wood) == null, 25f);
            int now = Building.TreasuryCount(C.wood);
            Check("ENV-009", pressed && now - had == 4 && Item(v, C.wood) == null, $"\"Depoya koy\": köylü yürüdü, depolardaki odun {had} -> {now}, envanterde odun kalmadı");
            store.Remove();
            _ = w;
        }

        IEnumerator S_GiveAndBooks()
        {
            var v = V(Vector2.zero);
            var w = V(new Vector2(2f, 0f));
            v.AddStack(C.bread.name, 5);
            CharacterWindows.Ensure().ShowBook(v);
            yield return Wait(0.3f);
            yield return Shot("book_items");
            // the "Ver" button works on the villager chosen in the book
            bool gave = GiveTo(v, Item(v, C.bread), w);
            yield return Wait(0.2f);
            Check("ENV-008", gave && Item(v, C.bread) == null && Item(w, C.bread) != null && Item(w, C.bread).Count == 5, $"\"Ver\": 5 ekmek öteki köylüye geçti (veren: {(Item(v, C.bread) == null ? 0 : Item(v, C.bread).Count)}, alan: {(Item(w, C.bread) == null ? 0 : Item(w, C.bread).Count)})");
            // full: nothing is given
            foreach (var i in new List<InventoryItem>(w.Inventory)) w.RemoveItem(i);
            w.AddStack(C.wood.name, 10);
            w.AddStack(C.stone.name, 10);
            v.AddStack(C.bread.name, 5);
            GiveTo(v, Item(v, C.bread), w);
            yield return Wait(0.2f);
            Check("ENV-008", Item(v, C.bread) != null && Item(v, C.bread).Count == 5 && Item(w, C.bread) == null, "Yeri olmayan köylüye verilmedi, ekmek verende kaldı");
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            // scroll: read, read again
            v.AddItem(new InventoryItem { id = ItemIds.Scroll, scroll = 26 });
            var it = v.FindItem(ItemIds.Scroll);
            float hour = GameClock.Now;
            ItemButton(v, it, "Oku");
            yield return Wait(0.6f);
            Check("ENV-010", ScrollReaderWindow.IsOpen, "\"Oku\" okuma ekranını açtı");
            Check("PRS-004", ScrollReaderWindow.IsOpen && GameClock.Now > hour && Time.timeScale > 0f, $"Okuma ekranı açıkken saat ilerledi ({F((GameClock.Now - hour) * 60f)} oyun dakikası)");
            Check("PRS-004", !v.Memory.inscriptionStats.Contains((int)ScrollDatabase.InscriptionStat(26).GetValueOrDefault()), "Ekran açıkken (okuma bitmeden) etki henüz verilmemişti");
            yield return Shot("scroll_reader");
            yield return Tap(Key.Escape);
            yield return Wait(0.2f);
            var st = ScrollDatabase.InscriptionStat(26);
            float m1 = v.XpMultiplier(st.Value);
            Check("PRS-004", !ScrollReaderWindow.IsOpen && v.Memory.readScrolls.Contains(26), "Esc ile kapanınca okundu sayıldı ve etkisi verildi");
            Check("KOY-007", v.Memory.inscriptionStats.Contains((int)st.Value), $"Kadim Yazıt No.26 ({StatInfo.Name(st.Value)}) okundu; bu statın deneyim çarpanı {F(m1)}");
            var plain = V(new Vector2(-2f, 0f));
            Note("KOY-007", $"okumamış köylüde aynı statın çarpanı {F(plain.XpMultiplier(st.Value))} (Yetenek farkı olabilir: yatkın {plain.HasAptitude(st.Value)} / {v.HasAptitude(st.Value)})");
            // the same one again: opens, gives nothing more
            it = v.FindItem(ItemIds.Inscription);
            bool shown = it != null && ItemButtonShown(v, it, "Oku");
            CharacterWindows.Ensure().ShowBook(v);
            yield return Wait(0.2f);
            ScrollReaderWindow.Open(26, v, null, true);
            yield return Wait(0.5f);
            bool open = ScrollReaderWindow.IsOpen;
            yield return Tap(Key.Escape);
            yield return Wait(0.2f);
            Check("KTP-006", open && Mathf.Approximately(v.XpMultiplier(st.Value), m1), $"\"Yeniden oku\": ekran açıldı, çarpan değişmedi ({F(m1)} -> {F(v.XpMultiplier(st.Value))}); yazıtta \"Oku\" düğmesi {(shown ? "var" : "yok")}");
            Check("KTP-006", CharacterWindows.Instance.BookOpen, "Esc yalnız parşömeni kapattı, kitap açık kaldı");
            yield return Shot("book_scrolls");
            // nectar
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            v.AddItem(new InventoryItem { id = ItemIds.Nectar, kind = (int)NectarKind.Step, takenAt = GameClock.Now });
            yield return Wait(0.4f);
            float walk0 = v.WalkMultiplier;
            ItemButton(v, v.FindItem(ItemIds.Nectar), "İç");
            yield return Wait(0.8f);
            float walk1 = v.WalkMultiplier;
            float left = v.Memory.essenceUntil - GameClock.Now;
            Check("ENV-010", v.FindItem(ItemIds.Nectar) == null && walk1 > walk0 * 1.15f, $"\"İç\": nektar bitti, yürüme çarpanı {F(walk0)} -> {F(walk1)}");
            Check("TRM-010", Mathf.Abs(left - 72f) < 1f, $"Etkinin kalan süresi {F(left)} oyun saati (3 gün)");
            Jump(71f);
            yield return Wait(0.8f);
            float mid = v.WalkMultiplier;
            Jump(2f);
            yield return Wait(0.8f);
            Check("TRM-010", mid > walk0 * 1.15f && Mathf.Abs(v.WalkMultiplier - walk0) < 0.02f, $"71. saatte çarpan {F(mid)} (etki sürüyor), 73. saatte {F(v.WalkMultiplier)} (bitti)");
            // wilts in the pocket
            v.AddItem(new InventoryItem { id = ItemIds.Nectar, kind = 1, takenAt = GameClock.Now });
            Jump(11f);
            yield return Wait(1f);
            bool still = v.FindItem(ItemIds.Nectar) != null;
            Jump(1.5f);
            yield return Until(() => v.FindItem(ItemIds.Nectar) == null, 4f);
            Check("TRM-011", still && v.FindItem(ItemIds.Nectar) == null, $"İçilmeyen nektar 11. saatte envanterdeydi, 12,5. saatte soldu (ayar: {F(C.nectarWiltHours)} saat)");
            // bone
            v.AddStack(C.smallBone.name, 2);
            bool put = ItemButton(v, Item(v, C.smallBone), "Yere koy");
            yield return Until(() => CountOnGround(C.smallBone, v.GroundPoint, 4f) > 0, 4f);
            Check("ENV-010", put && CountOnGround(C.smallBone, v.GroundPoint, 4f) > 0, "\"Yere koy\": kemik yere kondu");
        }

        /// <summary>What the book's "Ver" button does with the chosen receiver.</summary>
        static bool GiveTo(Villager from, InventoryItem item, Villager to)
        {
            foreach (var name in new[] { "Give", "GiveItem", "HandOver" })
                try
                {
                    foreach (var m in typeof(CharacterWindows).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                        if (m.Name == name && m.GetParameters().Length == 3)
                        {
                            m.Invoke(m.IsStatic ? null : CharacterWindows.Ensure(), new object[] { from, item, to });
                            return true;
                        }
                }
                catch (Exception) { }
            return false;
        }

        IEnumerator S_CarryLook()
        {
            var v = V(new Vector2(-6f, 0f));
            yield return Wait(0.3f);
            var set = v.Movement.Animations;
            var seen = new HashSet<string>();
            // wood
            v.AddStack(C.wood.name, 3);
            yield return Watch(v.Movement.Body, 1f, seen);
            string idle = Names(seen);
            seen.Clear();
            Go(v, A + new Vector2(6f, 0f));
            yield return Wait(0.15f);
            seen.Clear();
            yield return Watch(v.Movement.Body, 1.4f, seen);
            Check("ENV-012", OnlyFrom(seen, set.runWood) && idle.Length > 0, $"Odunla yürürken: {Names(seen)}");
            yield return WorldShot("carry_wood", v.GroundPoint + Vector2.up * 0.5f, 3f);
            // wood and bread
            v.AddStack(C.bread.name, 2);
            yield return Wait(0.3f);
            Check("ENV-022", !HeldShown(v) && FramesOf(v, set.idleWood, set.runWood), "Odun + ekmek: odun çizimi, başın üstünde ekmek yok");
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            // gold ore
            v.Movement.Stop();
            v.AddStack(C.goldOre.name, 2);
            yield return Wait(0.15f);
            seen.Clear();
            yield return Watch(v.Movement.Body, 1f, seen);
            bool idleGold = OnlyFrom(seen, set.idleGold);
            string gi = Names(seen);
            seen.Clear();
            Go(v, A + new Vector2(-6f, 0f));
            yield return Wait(0.1f);
            yield return Watch(v.Movement.Body, 1.2f, seen);
            Check("ENV-013", idleGold && OnlyFrom(seen, set.runGold), $"Altın cevheri: dururken {gi}; yürürken {Names(seen)}");
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            // bread
            v.Movement.Stop();
            v.AddStack(C.bread.name, 2);
            yield return Wait(0.2f);
            seen.Clear();
            yield return Watch(v.Movement.Body, 1.6f, seen);
            bool holdIdle = OnlyFrom(seen, set.holdIdle) && seen.Count == 8;
            string hi = $"{seen.Count} kare";
            float headY = v.Movement.Body.transform.position.y;
            yield return WorldShot("carry_bread_idle", v.GroundPoint + Vector2.up * 0.5f, 3f);
            var held = Held(v);
            string pic = held != null && held.sprite != null ? held.sprite.name : "-";
            float size = held != null ? Mathf.Max(held.bounds.size.x, held.bounds.size.y) : 0f;
            Vector2 rel = held != null ? (Vector2)held.transform.position - (Vector2)v.Movement.Body.transform.position : Vector2.zero;
            seen.Clear();
            Go(v, A + new Vector2(2f, 0f));
            yield return Wait(0.1f);
            yield return Watch(v.Movement.Body, 1.2f, seen);
            Check("ENV-014", holdIdle && OnlyFrom(seen, set.holdRun) && seen.Count == 6 && pic.Contains("Bread"), $"Ekmekle dururken Pawn_Holding_Item {hi}, yürürken Pawn_Run_Holding_Item {seen.Count} kare, başın üstündeki resim: {pic}");
            yield return WorldShot("carry_bread_run", v.GroundPoint + Vector2.up * 0.5f, 3f);
            Check("ENV-016", Mathf.Abs(size - 0.42f) < 0.03f && Mathf.Abs(rel.x) < 0.1f && rel.y > 0.2f, $"Eşya boyu {F(size)} birim, gövde ortasına göre yeri {F(rel.x)} / {F(rel.y)}");
            bool r1 = held.flipX;
            Go(v, A + new Vector2(-6f, 0f));
            yield return Wait(0.8f);
            Check("ENV-016", v.Movement.Body.flipX && held.flipX == v.Movement.Body.flipX && held.flipX != r1, "Köylü dönünce eşya da döndü");
            // empty again
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            Go(v, A + new Vector2(6f, 0f));
            yield return Wait(0.15f);
            seen.Clear();
            yield return Watch(v.Movement.Body, 0.8f, seen);
            bool runBack = OnlyFrom(seen, set.run);
            string rb = Names(seen);
            v.Movement.Stop();
            yield return Wait(0.3f);
            seen.Clear();
            yield return Watch(v.Movement.Body, 1f, seen);
            Check("ENV-021", runBack && OnlyFrom(seen, set.idle) && !HeldShown(v), $"Envanter boşalınca eşya kayboldu; yürürken {rb}; dururken {Names(seen)}");
            _ = headY;
            // the others
            var ok = new List<string>();
            var bad = new List<string>();
            foreach (var d in new[] { C.rawMeat, C.cookedMeat, C.rawFish, C.cookedFish, C.smallBone, C.skull, C.seed, C.berry, C.vegetable, C.grain, C.stone })
            {
                if (d == null) continue;
                v.AddStack(d.name, 1);
                yield return null;
                yield return null;
                yield return null;
                var h = Held(v);
                bool good = h != null && h.enabled && h.sprite != null && FramesOf(v, set.holdIdle, set.holdRun);
                (good ? ok : bad).Add($"{d.DisplayName} ({(h != null && h.sprite != null ? h.sprite.name : "yok")})");
                if (d == C.berry) Check("BTK-020", good && h.sprite.name.Contains("Berry"), $"Yaban Yemişi iki el yukarıda, başın üstünde: {(h != null && h.sprite != null ? h.sprite.name : "yok")}");
                yield return WorldShot("carry_" + d.name, v.GroundPoint + Vector2.up * 0.5f, 3f, 320, 240);
                foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            }
            Check("ENV-015", bad.Count == 0, "Başın üstünde: " + string.Join(", ", ok) + (bad.Count > 0 ? "; sorunlu: " + string.Join(", ", bad) : ""));
        }

        static SpriteRenderer Held(Villager v)
        {
            var t = v.Movement.Body.transform.Find("Held Item");
            return t != null ? t.GetComponent<SpriteRenderer>() : null;
        }

        static bool HeldShown(Villager v)
        {
            var h = Held(v);
            return h != null && h.enabled && h.sprite != null;
        }

        static bool OnlyFrom(HashSet<string> seen, Sprite[] frames)
        {
            if (seen.Count == 0 || frames == null || frames.Length == 0) return false;
            var names = new HashSet<string>();
            foreach (var f in frames) if (f != null) names.Add(f.name);
            foreach (var s in seen) if (!names.Contains(s)) return false;
            return true;
        }

        static bool FramesOf(Villager v, Sprite[] a, Sprite[] b)
        {
            var s = v.Movement.Body.sprite;
            return Array.IndexOf(a, s) >= 0 || Array.IndexOf(b, s) >= 0;
        }

        IEnumerator S_CarryColors()
        {
            // five colours, feet line, soldiers
            var g = Map.Gameplay;
            var old = GameSession.PlayerColor;
            var v = V(new Vector2(0f, 0f));
            var plain = V(new Vector2(1.5f, 0f));
            v.AddStack(C.bread.name, 1);
            var text = new List<string>();
            bool all = true;
            var used = new HashSet<string>();
            foreach (PlayerColor c in PlayerColors.All)
            {
                GameSession.SetColor(c);
                v.ApplyRoleLook();
                plain.ApplyRoleLook();
                yield return Wait(0.25f);
                var set = g.AnimationsFor(VillagerRole.Villager, c);
                string idle = set.holdIdle.Length > 0 && set.holdIdle[0] != null ? UnityEditor.AssetDatabase.GetAssetPath(set.holdIdle[0]) : "-";
                bool right = FramesOf(v, set.holdIdle, set.holdRun);
                if (!right || !used.Add(idle) || set.holdIdle.Length != 8 || set.holdRun.Length != 6) all = false;
                text.Add($"{PlayerColors.Name(c)}: {System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(idle))}/{System.IO.Path.GetFileName(idle)}");
                yield return WorldShot("color_" + c, A + new Vector2(0.75f, 0.5f), 2.4f, 360, 240);
                if (c == old)
                {
                    float fa = FeetY(v.Movement.Body), fb = FeetY(plain.Movement.Body);
                    Check("ENV-018", Mathf.Abs(fa - fb) < 0.06f, $"Ayak çizgisi: tutma çiziminde {F(fa, "0.000")}, normal piyonda {F(fb, "0.000")} (gövdenin alt pikseli, birim)");
                }
            }
            GameSession.SetColor(old);
            v.ApplyRoleLook();
            Check("ENV-017", all, "Her rengin kendi tutma çizimi (8 + 6 kare): " + string.Join("; ", text));
            // soldiers keep their looks
            var res = new List<string>();
            bool keep = true;
            foreach (var role in new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer })
            {
                var s = V(new Vector2(-4f + (int)role, 3f), role);
                s.AddStack(C.bread.name, 2);
                yield return Wait(0.4f);
                var set = g.AnimationsFor(role, GameSession.PlayerColor);
                bool own = FramesOf(s, set.idle, set.run);
                keep &= own;
                res.Add($"{VillagerRoles.Name(role)}: {s.Movement.Body.sprite.name}");
            }
            yield return WorldShot("carry_soldiers", A + new Vector2(-2f, 3.4f), 3f);
            Check("ENV-020", keep, "Ekmek taşıyan askerler kendi çiziminde: " + string.Join(", ", res));
        }

        static float FeetY(SpriteRenderer r)
        {
            // the lowest drawn pixel of the body, from its mesh
            float min = float.MaxValue;
            foreach (var p in r.sprite.vertices) min = Mathf.Min(min, p.y);
            return min * r.transform.lossyScale.y + r.transform.position.y - r.transform.root.position.y;
        }

        IEnumerator S_Piles()
        {
            var v = V(new Vector2(-4f, 0f));
            var pile = Put(C.wood, new Vector2(2f, 0f), 8);
            yield return Wait(0.3f);
            // nobody chosen
            Selection().ClearSelection();
            OpenMenu(pile);
            string t0 = MenuText();
            Check("SEC-022", HasEntry("Envantere al (köylü seç)") && t0.IndexOf("heybe", StringComparison.OrdinalIgnoreCase) < 0, "Köylü seçili değilken menü: " + t0);
            Select(v);
            OpenMenu(pile);
            string t1 = MenuText();
            Check("SEC-022", HasEntry("Envantere al") && !HasEntry("köylü seç") && t1.IndexOf("heybe", StringComparison.OrdinalIgnoreCase) < 0, "Köylü seçiliyken menü: " + t1);
            bool ok = Choose("Envantere al");
            yield return Wait(0.2f);
            string label = v.Movement.Worker.Current != null ? v.Movement.Worker.Current.Activity : "-";
            Check("SEC-023", ok && label.Contains("Envanterine alıyor"), $"İşlem yazısı: {label}");
            yield return Until(() => Item(v, C.wood) != null, 12f);
            Check("SEC-023", Item(v, C.wood) != null && Item(v, C.wood).Count == 8, "Köylü yığına yürüyüp 8 odunu aldı");
            // full
            v.AddStack(C.stone.name, 10);
            v.AddStack(C.wood.name, 2);
            var other = Put(C.bread, new Vector2(2f, 1f), 3);
            yield return Wait(0.2f);
            Select(v);
            OpenMenu(other);
            string t2 = MenuText();
            Note("SEC-023", "Envanter doluyken yığın menüsü: " + t2);
            Choose("Envantere al");
            yield return Wait(4f);
            Check("SEC-023", other != null && other.Amount == 3 && Item(v, C.bread) == null, "Envanteri dolu köylü ekmeği almadı, yığın yerinde kaldı");
            foreach (var i in new List<InventoryItem>(v.Inventory)) v.RemoveItem(i);
            other.Remove();
            // carry and stock
            var store = B(BuildingType.Storage, new Vector2(6f, 3f));
            var p2 = Put(C.stone, new Vector2(0f, -3f), 6);
            yield return Wait(0.2f);
            Select(v);
            OpenMenu(p2);
            Note("ENV-023", "Yığın menüsü: " + MenuText());
            bool c1 = Choose("Ganimeti eline al");
            yield return Until(() => v.Movement.Carrier != null && v.Movement.Carrier.IsHolding, 12f);
            bool holding = v.Movement.Carrier != null && v.Movement.Carrier.IsHolding;
            yield return WorldShot("carry_pile", v.GroundPoint + Vector2.up * 0.5f, 3f);
            int before = Building.TreasuryCount(C.stone);
            OpenMenu(store);
            Note("ENV-023", "Depo menüsü: " + MenuText());
            bool c2 = Choose("Ganimeti depola");
            yield return Until(() => v.Movement.Carrier == null || !v.Movement.Carrier.IsHolding, 20f);
            int after = Building.TreasuryCount(C.stone);
            Check("ENV-023", c1 && c2 && holding && after - before == 6, $"Yığın taşındı ({(holding ? "elde" : "elde değil")}), depolayınca taş {before} -> {after}");
            store.Remove();
        }

        IEnumerator S_Freshness()
        {
            var store = B(BuildingType.Storage, new Vector2(3f, 1f));
            yield return Wait(0.2f);
            store.Stock(C.bread, 5);
            store.Stock(C.rawMeat, 4);
            store.Stock(C.wood, 7);
            var pile = Put(C.berry, new Vector2(-3f, 0f), 3);
            var pile2 = Put(C.rawFish, new Vector2(-4f, 0f), 3);
            yield return Wait(0.2f);
            float b0 = Spoilage.DaysOf(pile), f0 = Spoilage.DaysOf(pile2);
            BuildingWindows.Instance.ShowInventory(store);
            yield return Wait(0.3f);
            yield return Shot("store_window_day0");
            var days = new List<string> { $"yemiş {F(b0)} · çiğ balık {F(f0)} · depodaki ekmek {FreshText(store, C.bread)} · çiğ et {FreshText(store, C.rawMeat)}" };
            for (int d = 0; d < 3; d++)
            {
                Clock(GameClock.Today, 23.95f);
                yield return Until(() => GameCalendar.Hour < 1f, 6f);
                yield return Wait(0.2f);
                days.Add($"{d + 1}. gece: yemiş {F(Spoilage.DaysOf(pile))} · çiğ balık {F(Spoilage.DaysOf(pile2))} · ekmek {FreshText(store, C.bread)} · çiğ et {FreshText(store, C.rawMeat)}");
            }
            bool rotten = pile.GetComponent<ItemFreshness>().Rotten;
            Check("ENV-025", Mathf.Approximately(Spoilage.DaysOf(pile), Mathf.Max(0f, b0 - 3f)), string.Join(" | ", days));
            Check("BTK-019", Mathf.Approximately(b0, 3f) && rotten, $"Yerdeki Yaban Yemişi {F(b0)} gün taze başladı, 3 gece sonra bozuk: {rotten}");
            yield return Wait(0.3f);
            yield return Shot("store_window_day3");
            yield return WorldShot("rotten_berry", pile.GroundPoint, 3f);
            int out0 = CountOnGround(C.wood, store.GroundPoint, 6f);
            Check("ENV-024", store.Inventory != null && store.Withdraw(C.wood, 3) == 3, "Depodan 3 odun çekildi (Çıkar)");
            Note("ENV-024", "Yazılar store_window_day0 / day3 resimlerinden okunur; yerde önce " + out0);
            store.Remove();
        }

        static string FreshText(Building b, SpawnableDefinition d)
        {
            var slot = b.Inventory.Slot(d);
            if (slot == null) return "yok";
            return slot.RottenCount > 0 ? $"bozuk ({slot.RottenCount})" : $"{F(slot.SoonestDays)} gün";
        }

        IEnumerator S_Torch()
        {
            var v = V(new Vector2(-3f, 0f));
            v.AddStack(C.torch.name, 1);
            yield return Wait(0.3f);
            var flame = v.transform.Find("Held Torch")?.GetComponent<SpriteRenderer>();
            var glow = v.transform.Find("Torch Glow")?.GetComponent<SpriteRenderer>();
            Go(v, A + new Vector2(3f, 0f));
            yield return Wait(0.8f);
            float right = flame.transform.localPosition.x;
            Go(v, A + new Vector2(-3f, 0f));
            yield return Wait(0.8f);
            float left = flame.transform.localPosition.x;
            Check("MSL-004", right > 0f && left < 0f, $"Sağa yürürken meşalenin yeri +{F(right)}, sola yürürken {F(left)}");
            yield return WorldShot("torch_left", v.GroundPoint + Vector2.up * 0.5f, 5f);
            var c0 = glow.color;
            var f0 = flame.color;
            Select(v);
            yield return Wait(0.3f);
            Selection().ClearSelection();
            yield return Wait(0.3f);
            Check("MSL-012", flame.color == f0 && flame.color == Color.white && Same(glow.color, c0), $"Seçim öncesi/sonrası meşale rengi {f0} / {flame.color}; ışık rengi aynı tonda");
            // light radius
            float s0 = glow.bounds.size.x;
            var torch = C.torch;
            float r0 = torch.LightRadius;
            torch.EditorSetLight(5f, torch.LightColor, torch.BurnsOutHours, torch.BurntInto);
            v.RefreshInventoryCarry();
            yield return Wait(0.3f);
            float s1 = v.transform.Find("Torch Glow").GetComponent<SpriteRenderer>().bounds.size.x;
            yield return WorldShot("torch_radius5", v.GroundPoint + Vector2.up * 0.5f, 12f);
            torch.EditorSetLight(r0, torch.LightColor, torch.BurnsOutHours, torch.BurntInto);
            v.RefreshInventoryCarry();
            yield return Wait(0.3f);
            float s2 = v.transform.Find("Torch Glow").GetComponent<SpriteRenderer>().bounds.size.x;
            Check("MSL-011", s1 > s0 * 1.2f && Mathf.Abs(s2 - s0) < s0 * 0.15f, $"Işık çapı: {F(r0)} yarıçapta {F(s0)}, 5 yapınca {F(s1)}, geri alınca {F(s2)}");
            // inside a building
            var house = B(BuildingType.House, new Vector2(4f, 2f));
            yield return Wait(0.2f);
            bool inside = house.Enter(v.Movement);
            yield return Wait(0.3f);
            flame = v.transform.Find("Held Torch")?.GetComponent<SpriteRenderer>();
            glow = v.transform.Find("Torch Glow")?.GetComponent<SpriteRenderer>();
            Check("MSL-005", inside && !v.Movement.Body.enabled && !flame.enabled && !glow.enabled, $"Köylü evdeyken gövde {v.Movement.Body.enabled}, meşale {flame.enabled}, ışık {glow.enabled}");
            house.Release(v.Movement);
            yield return Wait(0.3f);
            Check("MSL-005", flame.enabled && glow.enabled, "Dışarı çıkınca meşale ve ışık yeniden göründü");
            // eight hours
            Go(v, A);
            var it = Item(v, C.torch);
            it.takenAt = GameClock.Now;
            float t0 = GameClock.Now;
            yield return Hours(7.5f);
            v.Needs.Satiety.Set(90f);
            bool lit = Item(v, C.torch) != null;
            yield return Hours(0.8f);
            yield return Wait(0.4f);
            Check("MSL-010", lit && Item(v, C.torch) == null && Item(v, C.torchBurned) != null && v.GetComponent<HeldTorch>() == null, $"7,5 saatte yanıyordu; {F(GameClock.Now - t0)} saatte envanterde: {(v.Inventory.Count > 0 ? ItemNames.Of(v.Inventory[0]) : "boş")}, elde meşale {(v.GetComponent<HeldTorch>() == null ? "yok" : "var")}");
            // on fogged ground
            var fogged = FoggedCell();
            if (fogged.x >= 0)
            {
                var o = WorldObjectFactory.Create(C.torch, fogged, Vector2.zero, null, Map);
                yield return Wait(0.4f);
                var g = o.transform.Find("Torch Glow").GetComponent<SpriteRenderer>();
                bool hidden = !g.enabled;
                FogOfWar.Reveal(o.GroundPoint, 4f);
                yield return Wait(0.6f);
                Check("MSL-008", hidden && g.enabled, $"Sisli hücredeki ({fogged.x}, {fogged.y}) meşalenin ışığı görünmedi; sis kalkınca göründü");
                o.Remove();
            }
            house.Remove();
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

        static Vector2Int FoggedCell()
        {
            var c = MapData.WorldToCell(Settlement.Center);
            for (int r = 40; r < 160; r += 5)
                for (int a = 0; a < 24; a++)
                {
                    var p = new Vector2Int(c.x + Mathf.RoundToInt(Mathf.Cos(a * 0.2618f) * r), c.y + Mathf.RoundToInt(Mathf.Sin(a * 0.2618f) * r));
                    if (!Map.InBounds(p) || !Map.IsLand(p) || !Map.IsWalkable(p) || Map.GetObjectAt(p) != null) continue;
                    if (FogOfWar.IsHidden(MapData.CellCenter(p))) return p;
                }
            return new Vector2Int(-1, -1);
        }

        // ------------------------------------------------------------------ plants

        static List<SpawnableDefinition> PaletteOf(Predicate<SpawnableDefinition> match)
        {
            var l = StartingPartySpawner.Instance.Generator.FullDeveloperPalette();
            l.RemoveAll(d => d == null || !match(d));
            return l;
        }

        static SpriteRenderer BodyOf(WorldObject o) => o.GetComponent<SpriteRenderer>();

        IEnumerator S_Bushes()
        {
            // the wild bushes of the map
            var colors = new Dictionary<string, int>();
            var small = new Dictionary<string, int>();
            var fruitBy = new Dictionary<string, int>();
            var mush = new Dictionary<string, int>();
            var mushStage = new int[3];
            var stage = new int[3];
            int berries = 0, bushes = 0, smallBerries = 0, smallCount = 0, smallStages = 0;
            var names = new HashSet<string>();
            foreach (var o in Map.AllObjects)
            {
                if (!(o is Gatherable g) || !g.Grows) continue;
                names.Add(o.DisplayName);
                string look = LookName(g);
                if (o.Definition.Kind == WorldObjectKind.Mushroom)
                {
                    Add(mush, look);
                    mushStage[Mathf.Min(2, g.Stage)]++;
                }
                else if (o.Definition.BearsFruit)
                {
                    bushes++;
                    Add(colors, look);
                    stage[Mathf.Min(2, g.Stage)]++;
                    if (g.HasFruit) { berries++; Add(fruitBy, look); }
                }
                else
                {
                    smallCount++;
                    Add(small, look);
                    if (g.Stage > 0) smallStages++;
                    if (g.HasFruit) smallBerries++;
                }
            }
            Check("BTK-002", colors.Count == 6, $"Haritadaki {bushes} çalıda renkler: {Dict(colors)}");
            Check("BTK-004", stage[2] > stage[0] + stage[1] && stage[0] > 0 && stage[1] > 0 && berries > 0, $"Aşamalar: 1. {stage[0]}, 2. {stage[1]}, 3. {stage[2]}; yemişli {berries}");
            Check("BTK-008", fruitBy.Count == 6, $"Yemişli çalıların renkleri: {Dict(fruitBy)}");
            Check("BTK-011", smallCount > 0 && smallBerries == 0, $"{smallCount} küçük çalının hiçbirinde yemiş yok");
            Check("BTK-021", small.Count == 7 && smallStages > 0 && smallStages < smallCount, $"Küçük çalı renkleri: {Dict(small)}; 2. aşamada {smallStages}, 1. aşamada {smallCount - smallStages}");
            Check("BTK-023", mush.Count >= 4 && mushStage[0] > 0 && mushStage[1] > 0 && mushStage[2] > 0, $"Mantar renkleri: {Dict(mush)}; aşamalar {mushStage[0]} / {mushStage[1]} / {mushStage[2]}");
            Check("BTK-028", names.Contains("Çalı") && names.Contains("Küçük Çalı") && names.Contains("Mantar"), "Adlar: " + Names(names));

            // growth of one bush, stage by stage
            var bushDef = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0];
            var b = Put(bushDef, new Vector2(-4f, 0f)) as Gatherable;
            b.Replant();
            yield return Wait(1.5f);
            Vector3 p0 = b.transform.position;
            var body = BodyOf(b);
            Rect canvas = body.sprite.rect;
            Vector2 pivot = body.sprite.pivot;
            var log = new List<string> { $"0 s: {body.sprite.name}" };
            bool early = false;
            bool still = true;
            var stages = new List<int> { b.Stage };
            foreach (float h in new[] { 23f, 25f, 47f, 49f })
            {
                Jump(h - (log.Count == 1 ? 0f : new[] { 0f, 23f, 25f, 47f }[log.Count - 1]));
                yield return Wait(1.6f);
                stages.Add(b.Stage);
                if (b.HasFruit) early = true;
                if ((b.transform.position - p0).sqrMagnitude > 0.0001f || body.sprite.rect.size != canvas.size || (body.sprite.pivot - pivot).sqrMagnitude > 0.01f) still = false;
                log.Add($"{F(h)} s: {body.sprite.name}");
            }
            Check("BTK-005", stages[1] == 0 && stages[2] == 1 && stages[3] == 1 && stages[4] == 2, string.Join(", ", log));
            Check("BTK-006", still, $"Yer {P(p0)} -> {P(b.transform.position)}; tuval {canvas.size} her aşamada aynı");
            Check("BTK-010", !early, "1. ve 2. aşamada ve 3. aşamaya yeni gelince yemiş yok");
            // berries of every colour (one bush of each colour, same age)
            var six = new Dictionary<string, Gatherable>();
            for (int y = -7; y <= 7 && six.Count < 6; y += 2)
            for (int x = 0; x <= 12 && six.Count < 6; x += 2)
            {
                var q = Put(bushDef, new Vector2(x, y)) as Gatherable;
                if (q == null) continue;
                string l = LookName(q);
                if (six.ContainsKey(l)) { q.Remove(); continue; }
                q.Replant();
                six[l] = q;
            }
            Jump(48f + bushDef.FruitHours - 1f);
            yield return Wait(1.6f);
            int before = 0;
            foreach (var q in six.Values) if (q.HasFruit) before++;
            Jump(1.5f);
            yield return Wait(1.6f);
            int after = 0;
            var withFruit = new List<string>();
            foreach (var kv in six) if (kv.Value.HasFruit && kv.Value.transform.Find("Berries") != null) { after++; withFruit.Add(kv.Key); }
            Check("BTK-008", six.Count == 6 && before == 0 && after == 6, $"Aynı anda dikilen altı renk: 3. aşamadan {F(bushDef.FruitHours)} saat sonra yemişli {after} / 6 ({string.Join(", ", withFruit)}), 1 saat önce {before}");
            yield return WorldShot("bush_colors", A + new Vector2(6f, 0f), 17f, 900, 700);
            // picking and the next berries
            var v = V(new Vector2(-2f, -1f));
            Stat(v, StatType.Farming, 5);
            var pick = b;
            yield return Until(() => pick.HasFruit, 2f);
            if (!pick.HasFruit) { Jump(pick.Definition.FruitHours); yield return Wait(1.5f); }
            float hp0 = pick.Health;
            Select(v);
            OpenMenu(pick);
            Note("BTK-014", "Yemişli çalının menüsü: " + MenuText());
            Choose("Yemiş topla");
            yield return Until(() => !pick.HasFruit, 15f);
            float t = GameClock.Now;
            yield return Wait(1f);
            int got = CountOnGround(C.berry, pick.GroundPoint, 4f);
            Jump(35f);
            yield return Wait(1.6f);
            bool at35 = pick.HasFruit;
            Jump(1.5f);
            yield return Wait(1.6f);
            Check("BTK-014", !at35 && pick.HasFruit && got > 0, $"Toplanınca {got} yemiş düştü; 35. saatte yemiş {(at35 ? "var" : "yok")}, {F(GameClock.Now - t)}. saatte {(pick.HasFruit ? "var" : "yok")}");
            // struck without berries: keeps its stage picture
            pick.ApplyHit(0, v.gameObject);
            yield return Until(() => pick.HasFruit, 1f);
            pick.ApplyHit(10, v.gameObject);
            yield return Wait(1.8f);
            string s0 = body.sprite.name;
            pick.ApplyHit(Mathf.Max(1, pick.MaxHealth / 3), v.gameObject);
            yield return Wait(0.5f);
            Check("BTK-029", body.sprite.name == s0 && pick.Health < pick.MaxHealth, $"Vurulan çalının canı {F(hp0)} -> {pick.Health}; resmi hep {s0}");
            // small bush and mushroom
            var smallDef = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.Grows && !d.BearsFruit)[0];
            var sb = Put(smallDef, new Vector2(-8f, 3f)) as Gatherable;
            var mushDef = PaletteOf(d => d.Kind == WorldObjectKind.Mushroom && d.Grows)[0];
            var mu = Put(mushDef, new Vector2(-8f, -3f)) as Gatherable;
            sb.Replant();
            mu.Replant();
            yield return Wait(1.4f);
            var ml = new List<string>();
            int s_0 = sb.Stage, m0 = mu.Stage;
            Select(v);
            OpenMenu(mu);
            string young = MenuText();
            bool canYoung = mu.CanBeHit;
            Jump(12.5f);
            yield return Wait(1.4f);
            int m1 = mu.Stage;
            Jump(11f);
            yield return Wait(1.4f);
            int s23 = sb.Stage;
            Jump(1.5f);
            yield return Wait(1.4f);
            Check("BTK-022", s_0 == 0 && s23 == 0 && sb.Stage == 1, $"Küçük çalı aşaması: 0. saat {s_0 + 1}, 23,5. saat {s23 + 1}, 25. saat {sb.Stage + 1}");
            Check("BTK-024", m0 == 0 && m1 == 1 && mu.Stage == 2, $"Mantar aşaması: 0. saat {m0 + 1}, 12,5. saat {m1 + 1}, 25. saat {mu.Stage + 1}");
            Check("BTK-025", !canYoung && young.IndexOf("Topla", StringComparison.CurrentCulture) < 0, "Büyümemiş mantarın menüsü: " + young);
            // picking a grown mushroom many times (items, seeds)
            int seeds = 0, picks = 40, items = 0, vegs = 0;
            string dropped = "";
            for (int i = 0; i < picks; i++)
            {
                SetField(Get(mu, "st"), "bornAt", GameClock.Now - 40f);
                int hp = mu.MaxHealth;
                mu.ApplyHit(hp, v.gameObject);
                yield return null;
                foreach (var o in Things(mu.GroundPoint, 4f, x => x != mu && (x.Definition.Kind == WorldObjectKind.Item || x.Definition.name == "Mushroom1")))
                {
                    if (o.Definition == C.seed) seeds += Mathf.Max(1, o.Amount);
                    else if (o.Definition == C.vegetable) vegs += Mathf.Max(1, o.Amount);
                    else if (o.Definition != C.berry && o.Definition != Def("BushBranch"))
                    {
                        items += Mathf.Max(1, o.Amount);
                        dropped = $"{o.DisplayName} ({(BodyOf(o) != null && BodyOf(o).sprite != null ? BodyOf(o).sprite.name : "kare")})";
                        if (i < picks - 1) { }
                    }
                    o.Remove();
                }
            }
            Check("BTK-026", items >= picks && seeds >= 2 && seeds <= 18 && mu != null && mu.Stage == 0, $"{picks} toplamada {items} mantar, {vegs} sebze, {seeds} tohum (beklenen ~8); mantar yerinde kaldı ve {mu.Stage + 1}. aşamadan başladı");
            Check("BTK-027", dropped.StartsWith("Mantar"), "Düşen eşya: " + dropped);
        }

        static void Add(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;

        static string Dict(Dictionary<string, int> d)
        {
            var l = new List<string>();
            foreach (var kv in d) l.Add($"{kv.Key} {kv.Value}");
            l.Sort(StringComparer.Ordinal);
            return string.Join(", ", l);
        }

        static string LookName(Gatherable g) => (Get(g, "Look") as GrowthLook)?.name ?? "?";

        IEnumerator S_MarkedBush()
        {
            // marked bush: only the berries, then again
            Clock(GameClock.Today, 8f);
            var bushDef = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0];
            var b = Put(bushDef, new Vector2(2f, 0f)) as Gatherable;
            var v = V(new Vector2(-2f, 0f), VillagerRole.Villager, null, false);
            Stat(v, StatType.Farming, 5);
            foreach (var s in WorkTypes.All) v.SetPriority(s, s == StatType.Farming ? 1 : 0);
            Note("BTK-016", $"Öncelikler: yalnız Çiftçilik; işaret türü {Designations.For(b)}");
            b.Replant();
            SetField(Get(b, "st"), "bornAt", GameClock.Now - 48f - bushDef.FruitHours - 1f);
            yield return Wait(1.5f);
            Designations.Mark(b);
            bool had = b.HasFruit;
            yield return Until(() => !b.HasFruit, 40f);
            Check("BTK-016", had && !b.HasFruit, $"İşaretli çalının yemişini köylü kendiliğinden topladı ({(v.Brain != null ? v.Brain.Activity.ToString() : "")})");
            float hp = b.Health;
            yield return Wait(8f);
            Check("BTK-016", b != null && Mathf.Approximately(b.Health, hp) && Designations.IsMarked(b), "Yemiş yokken işaretli çalıya vurulmadı, işareti duruyor");
            SetField(Get(b, "st"), "pickedAt", GameClock.Now - 40f);
            yield return Until(() => b.HasFruit, 3f);
            bool again = b.HasFruit;
            yield return Until(() => !b.HasFruit, 40f);
            Check("BTK-016", again && !b.HasFruit && b != null, "Yemiş yeniden gelince yine topladı; çalı yerinde");
            // pumpkin
            var pd = PaletteOf(d => d.Kind == WorldObjectKind.Pumpkin);
            if (pd.Count > 0)
            {
                var p = Put(pd[0], new Vector2(-6f, -4f)) as Gatherable;
                yield return Wait(0.5f);
                int seeds = 0, veg = 0;
                bool look = true;
                for (int i = 0; i < 40; i++)
                {
                    p.ApplyHit(p.MaxHealth, v.gameObject);
                    yield return null;
                    yield return null;
                    if (!p.Picked || p.Renderers[0].color.a > 0.5f) look = false;
                    foreach (var o in Things(p.GroundPoint, 4f, x => x.Definition.Kind == WorldObjectKind.Item))
                    {
                        if (o.Definition == C.seed) seeds += Mathf.Max(1, o.Amount); else veg += Mathf.Max(1, o.Amount);
                        o.Remove();
                    }
                    float left = (float)Get(Get(p, "st"), "regrowHours");
                    if (i == 0) Note("BTK-033", $"{p.DisplayName}: yeniden büyüme {F(left)} oyun saati");
                    SetField(Get(p, "st"), "regrowHours", 0f);
                    yield return null;
                    yield return null;
                }
                Check("BTK-033", look && veg >= 40 && seeds >= 2 && seeds <= 18 && !p.Picked, $"40 toplamada {veg} ürün, {seeds} tohum; toplanınca yarı saydam bekledi, süre dolunca geri geldi");
            }
        }
    }
}
#endif
