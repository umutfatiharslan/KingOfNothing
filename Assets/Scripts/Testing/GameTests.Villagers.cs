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
    /// <summary>Villagers: stats, learning, needs, routine, soldiers, priests, sheep, bubbles.</summary>
    public partial class GameTests
    {
        IEnumerator S_NewVillagers()
        {
            // (the general rolls)
            int work = 0, zeros = 0, over = 0, apt = 0, aptZero = 0, minus = 0, aptHigh = 0;
            var levels = new Dictionary<int, int>();
            for (int i = 0; i < 2000; i++)
            {
                var b = new StatBlock { Roller = SS.RollLevel };
                b.Clean();
                var a = StatRoller.Roll(b);
                foreach (var set in new[] { StatInfo.Work, StatInfo.War })
                    foreach (var s in set)
                    {
                        int l = b.Base(s);
                        bool isApt = a.Contains(s);
                        if (isApt)
                        {
                            apt++;
                            if (l == 0) aptZero++;
                            if (l < 2 || l > 9) minus++;
                            aptHigh = Mathf.Max(aptHigh, l);
                            continue;
                        }
                        work++;
                        if (l == 0) zeros++;
                        if (l > 5) over++;
                        levels[l] = levels.TryGetValue(l, out int n) ? n + 1 : 1;
                    }
                if (i % 250 == 0) yield return null;
            }
            var lv = new List<string>();
            foreach (int k in new[] { 0, 1, 2, 3, 4, 5 }) lv.Add($"{k}: %{F(100f * (levels.TryGetValue(k, out int n) ? n : 0) / work, "0.0")}");
            Check("KOY-002", Mathf.Abs(zeros / (float)work - 0.25f) < 0.02f && aptZero == 0, $"2000 köylü zarı: iş/savaş statlarının %{F(100f * zeros / work, "0.0")}'i 0; yatkın statlarda hiç 0 yok (en yüksek {aptHigh})");
            Check("KOY-001", over == 0 && minus == 0, $"Yatkın olmayan stat dağılımı {string.Join(", ", lv)}; yatkın statlar 2-9 aralığında");
            var v = V(Vector2.zero);
            int shown = 0;
            foreach (var s in StatInfo.All) if (!((s == StatType.Healing && !v.IsPriest && v.Stats.Base(s) <= 0) || (s == StatType.MusicMastery && !v.IsBard && v.Stats.Base(s) <= 0))) shown++;
            Check("KOY-001", StatInfo.All.Length == 19, $"Toplam {StatInfo.All.Length} stat tanımlı; köylü kitabında {shown} satır (Şifa yalnız rahipte, Müzik Ustalığı yalnız Ozan'da görünür)");
            for (int i = 0; i < 9; i++) V(new Vector2(-6f + i, -2f));
            var names = new HashSet<string>();
            foreach (var a in actors) names.Add(string.Join("", StatText(a)));
            Check("KOY-002", names.Count == actors.Count, $"Eklenen {actors.Count} köylünün stat dizilişi birbirinden farklı");
            GameModeManager.Instance.SetMode(GameMode.Default);
            CharacterWindows.Ensure().ShowBook(v);
            yield return Wait(0.3f);
            SetScroll(9999f);
            yield return Wait(0.3f);
            yield return Shot("book_bottom");
        }

        static string StatText(Villager v)
        {
            var t = "";
            foreach (var s in StatInfo.All) t += v.Stats.Base(s) + ",";
            return t;
        }

        static void SetScroll(float y)
        {
            var w = CharacterWindows.Ensure();
            foreach (var f in typeof(CharacterWindows).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic))
                if (f.FieldType == typeof(Vector2) && f.Name.IndexOf("book", StringComparison.OrdinalIgnoreCase) >= 0) f.SetValue(w, new Vector2(0f, y));
        }

        IEnumerator S_Learning()
        {
            GameModeManager.Instance.SetMode(GameMode.Developer);
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var lo = V(new Vector2(-4f, 1f));
            var hi = V(new Vector2(3f, 1f));
            Stat(lo, StatType.Woodcutting, 2);
            Stat(hi, StatType.Woodcutting, 15);
            foreach (var x in new[] { lo, hi }) SetField(Get(x.Stats.Progress(StatType.Woodcutting), "xp") != null ? x.Stats.Progress(StatType.Woodcutting) : x.Stats.Progress(StatType.Woodcutting), "xp", 0f);
            var t1 = Put(treeDef, new Vector2(-2f, 1f)) as ResourceNode;
            var t2 = Put(treeDef, new Vector2(5f, 1f)) as ResourceNode;
            yield return Wait(0.3f);
            int h1 = t1.Health, h2 = t2.Health;
            Order(lo, new HitObjectJob(t1, "Kes"));
            Order(hi, new HitObjectJob(t2, "Kes"));
            var hitsLo = new List<float>();
            var hitsHi = new List<float>();
            var dmgLo = new List<int>();
            var dmgHi = new List<int>();
            int l1 = h1, l2 = h2;
            float end = Time.realtimeSinceStartup + 14f;
            float xpAtHits = 0f, dealt = 0f;
            float speedLo = 0f, speedHi = 0f;
            while (Time.realtimeSinceStartup < end && (hitsLo.Count < 6 || hitsHi.Count < 3))
            {
                yield return null;
                if (t1 != null && t1.Health < l1) { hitsLo.Add(Time.time); dmgLo.Add(l1 - t1.Health); dealt += l1 - t1.Health; l1 = t1.Health; xpAtHits = lo.Stats.Xp(StatType.Woodcutting); if (l1 < 12) { t1.SetHealth(t1.MaxHealth); l1 = t1.Health; } }
                if (t2 != null && t2.Health < l2) { hitsHi.Add(Time.time); dmgHi.Add(l2 - t2.Health); l2 = t2.Health; t2.SetHealth(t2.MaxHealth); l2 = t2.Health; }
            }
            float Gap(List<float> h) { float s = 0f; for (int i = 1; i < h.Count; i++) s += h[i] - h[i - 1]; return h.Count > 1 ? s / (h.Count - 1) : 0f; }
            speedLo = Gap(hitsLo);
            speedHi = Gap(hitsHi);
            float mult = lo.XpMultiplier(StatType.Woodcutting);
            Check("KOY-008", Mathf.Abs(speedLo - speedHi) < 0.06f && dmgHi[0] > dmgLo[0], $"Vuruş aralığı: Odunculuk 2 ile {F(speedLo)} sn, 15 ile {F(speedHi)} sn; vuruş gücü {dmgLo[0]} / {dmgHi[0]}");
            Check("KOY-004", Mathf.Abs(xpAtHits - dealt * mult) < 1f, $"{hitsLo.Count} vuruşta {F(dealt)} hasar, {F(xpAtHits)} Odunculuk deneyimi (çarpan {F(mult)})");
            // the pictures always run at their own speed
            float fps = lo.Movement.Animations.framesPerSecond;
            Check("KOY-009", Mathf.Approximately(fps, hi.Movement.Animations.framesPerSecond) && Mathf.Abs(speedLo - speedHi) < 0.06f, $"Kare hızı ikisinde de {F(fps)} / sn, vuruş animasyonu aynı sürede oynadı");
            foreach (var x in new[] { lo, hi }) x.Movement.Worker.ClearJobs();
            // the learning curve
            var bad = new List<string>();
            var some = new List<string>();
            for (int l = 1; l < 20; l++)
            {
                float want = Mathf.Round(500f * (l + 3) * Mathf.Pow(1.15f, l - 1) / 10f) * 10f;
                if (Mathf.Abs(SS.XpToNext(l) - want) > 0.5f) bad.Add($"{l}: {SS.XpToNext(l)} / {want}");
                if (l == 1 || l == 5 || l == 10 || l == 19) some.Add($"{l}→{l + 1}: {F(SS.XpToNext(l), "0")}");
            }
            Check("KOY-004", bad.Count == 0, "Seviye eşikleri formülle aynı (birler basamağı yuvarlı): " + string.Join(", ", some));
            // a level up: bubble, new dice
            int up = 0, tries = 0;
            int before = lo.Stats.Rolled(StatType.Woodcutting);
            string icon = "";
            var dice = new HashSet<int>();
            for (int i = 0; i < 12; i++)
            {
                tries++;
                SetField(lo, "lastBubbleTime", -999f);
                int l = lo.Stats.Base(StatType.Woodcutting);
                lo.Stats.AddXp(StatType.Woodcutting, SS.XpToNext(l) + 1f, SS.XpToNext);
                dice.Add(lo.Stats.Rolled(StatType.Woodcutting) - lo.Stats.Base(StatType.Woodcutting));
                yield return null;
                var pic = BubbleOf(lo);
                if (pic.Length > 0) { up++; icon = pic; }
                if (i == 0) { Check("KOY-005", lo.Stats.Base(StatType.Woodcutting) == l + 1, $"Seviye {l} → {lo.Stats.Base(StatType.Woodcutting)}; vuruş gücü {before} → {lo.Stats.Rolled(StatType.Woodcutting)}"); }
                KillBubbles();
                yield return null;
                yield return null;
                if (lo.Stats.Base(StatType.Woodcutting) >= 14) lo.Stats.Set(StatType.Woodcutting, 6);
            }
            Check("KOY-005", dice.Count > 1, $"Zar kısmı her seviyede yeniden atıldı (görülen zar değerleri: {string.Join(", ", dice)})");
            Note("KOY-005", $"{tries} seviye atlamada {up} balon (ihtimal %30), son simge {icon}");
            // say it for sure
            SetField(lo, "lastBubbleTime", -999f);
            lo.Say(PH.SymUp, 1f, true);
            yield return Wait(0.4f);
            string ic = BubbleOf(lo);
            yield return WorldShot("bubble_levelup", lo.GroundPoint + Vector2.up, 4f, 480, 320);
            Check("BLN-009", ic == Spr(C.bubbleArt.levelUp), $"Seviye atlama simgesi: {ic}");
            // the notches of the book explain the milestones
            int notes = 0, missing = 0;
            foreach (var s in StatInfo.All)
                if (StatInfo.HasMilestones(s))
                    foreach (int m in new[] { 5, 10, 15, 20 })
                    {
                        var info = Milestones.At(s, m);
                        if (info == null || string.IsNullOrEmpty(info.Name) || string.IsNullOrEmpty(info.Description)) missing++; else notes++;
                    }
            Check("KOY-006", missing == 0, $"{notes} kilometre taşının adı ve açıklaması var, eksik {missing}");
            GameModeManager.Instance.SetMode(GameMode.Default);
        }

        static string Spr(Sprite s) => s != null ? s.name : "-";

        /// <summary>The picture inside the bubble of this character ("" = no bubble, word = its text).</summary>
        static string BubbleOf(Component who)
        {
            foreach (var b in Object.FindObjectsByType<SpeechBubble>(FindObjectsSortMode.None))
            {
                if (b == null || (Transform)Get(b, "owner") != who.transform) continue;
                var c = Get(b, "content") as SpriteRenderer;
                if (c != null && c.sprite != null) return c.sprite.name;
                var t = Get(b, "text") as TextMesh;
                return t != null ? "yazı: " + t.text : "?";
            }
            return "";
        }

        static SpeechBubble BubbleObject(Component who)
        {
            foreach (var b in Object.FindObjectsByType<SpeechBubble>(FindObjectsSortMode.None))
                if (b != null && (Transform)Get(b, "owner") == who.transform) return b;
            return null;
        }

        static void KillBubbles()
        {
            foreach (var b in Object.FindObjectsByType<SpeechBubble>(FindObjectsSortMode.None)) if (b != null) Destroy(b.gameObject);
        }

        IEnumerator S_Needs()
        {
            // health does not come back by itself
            var v = V(Vector2.zero);
            v.Needs.Health.Set(v.MaxHealth * 0.5f);
            float h0 = v.Needs.Health.current;
            v.Needs.Satiety.Set(95f);
            yield return Hours(6f);
            Check("KOY-012", Mathf.Approximately(v.Needs.Health.current, h0), $"6 saat boş beklerken can {F(h0)} -> {F(v.Needs.Health.current)}");
            var p = V(new Vector2(3f, 0f), VillagerRole.Priest);
            Stat(p, StatType.Healing, 4);
            Order(p, new PriestHealJob(v));
            yield return Until(() => v.Needs.Health.current > h0, 12f);
            // the ring at the feet, behind the body
            SpriteRenderer ring = null;
            foreach (var r in v.GetComponentsInChildren<SpriteRenderer>(true)) if (r != v.Movement.Body && r.sprite != null && r.name.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0) ring = r;
            if (ring == null)
                foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                    if (r.sprite != null && r.sprite.name.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0 && Vector2.Distance(r.transform.position, v.GroundPoint) < 1.5f) ring = r;
            yield return WorldShot("heal_ring", v.GroundPoint + Vector2.up * 0.5f, 3.5f);
            float dy = ring != null ? ring.bounds.center.y - v.GroundPoint.y : 99f, dx = ring != null ? ring.bounds.center.x - v.GroundPoint.x : 99f;
            Check("KOY-030", ring != null && ring.sortingOrder < v.Movement.Body.sortingOrder && Mathf.Abs(dx) < 0.12f && ring.bounds.Contains(new Vector3(v.GroundPoint.x, v.GroundPoint.y, ring.bounds.center.z)), ring == null ? "halka bulunamadı" : $"{ring.sprite.name}: ayak noktasına göre {F(dx)} / {F(dy)}, çizim sırası {ring.sortingOrder} (gövde {v.Movement.Body.sortingOrder})");
            yield return Until(() => v.Needs.Health.Normalized > 0.95f, 40f);
            Check("KOY-012", v.Needs.Health.current > h0, $"Rahip iyileştirince {F(h0)} -> {F(v.Needs.Health.current)}");
            p.Movement.Worker.ClearJobs();
            // starving
            p.transform.position = A + new Vector2(-13f, -8f);
            p.Memory.manualHold = true;
            v.Needs.Health.Set(v.MaxHealth);
            v.Needs.Satiety.Set(0f);
            yield return Wait(0.3f);
            float a = v.Needs.Health.current, t0 = GameClock.Now;
            yield return Hours(5f);
            float per = (a - v.Needs.Health.current) / (GameClock.Now - t0) / v.MaxHealth;
            Check("KOY-013", Mathf.Abs(per - 0.03f) < 0.005f, $"Tokluk 0'da saatte azami canın %{F(per * 100f)}'i gitti ({F(a)} -> {F(v.Needs.Health.current)}, {F(GameClock.Now - t0)} saat)");
            // every food, eaten
            var list = new List<string>();
            bool ok = true;
            foreach (var (d, want) in new[] { (C.bread, 15f), (C.cookedMeat, 25f), (C.masterMeat, 35f), (C.rawMeat, 10f), (C.rawFish, 8f), (C.cookedFish, 20f), (C.vegetable, 10f), (Def("PumpkinItem") ?? Def("Balkabağı"), 10f), (Def("Mushroom1"), 10f), (C.berry, 8f) })
            {
                if (d == null) { list.Add("? yok"); ok = false; continue; }
                v.Needs.Health.Set(v.MaxHealth - 20f);
                v.Needs.Satiety.Set(20f);
                float h = v.Needs.Health.current;
                v.Eat(d);
                float got = v.Needs.Satiety.current - 20f;
                if (Mathf.Abs(got - want) > 0.05f) ok = false;
                float dh = v.Needs.Health.current - h;
                list.Add($"{d.DisplayName} {F(got)}{(Mathf.Abs(dh) > 0.01f ? $" (can {(dh > 0f ? "+" : "")}{F(dh)})" : "")}");
                if (d == C.berry) Check("BTK-018", Mathf.Abs(got - 8f) < 0.05f, $"Yaban Yemişi yenince tokluk +{F(got)}");
            }
            Check("KOY-015", ok, string.Join(", ", list));
            // the berry in the book
            var kid = V(new Vector2(-3f, 0f));
            kid.AddStack(C.berry.name, 3);
            var it = Item(kid, C.berry);
            Check("BTK-017", ItemNames.Of(it).StartsWith("Yaban Yemişi") && ItemNames.SpriteOf(it) != null && ItemNames.SpriteOf(it).name.Contains("Berry") && ItemButtonShown(kid, it, "Ye"), $"Kitapta \"{ItemNames.Of(it)}\", resmi {Spr(ItemNames.SpriteOf(it))}, \"Ye\" düğmesi var");
            // mood moves with the hours
            var m = V(new Vector2(-5f, 0f), VillagerRole.Villager, null, false);
            m.SetMoodShare(0.6f);
            Clock(GameClock.Today, 8f);
            float m0 = m.Mood.value;
            yield return Hours(3f);
            float work = (m.Mood.value - m0) / 3f;
            Clock(GameClock.Today, 18.2f);
            yield return Wait(1f);
            m0 = m.Mood.value;
            m.Needs.Satiety.Set(95f);
            yield return Hours(3f);
            float free = (m.Mood.value - m0) / 3f;
            m.Memory.manualHold = true;
            m.Movement.Worker.ClearJobs();
            Clock(GameClock.Today, 9f);
            foreach (var x in new List<InventoryItem>(m.Inventory)) m.RemoveItem(x);
            m.Needs.Satiety.Set(0f);
            m.SetMoodShare(0.6f);
            yield return Wait(0.2f);
            m0 = m.Mood.value;
            yield return Hours(2f);
            float hungry = (m.Mood.value - m0) / 2f;
            Check("KOY-011", free > work && hungry < work, $"Saatlik ruh hali akışı: işte {F(work)}, serbest zamanda {F(free)}, aç karnına {F(hungry)}");
            // a collapsed mood refuses
            var sad = V(new Vector2(5f, 0f));
            sad.SetMoodShare(0f);
            int no = 0;
            for (int i = 0; i < 60; i++) if (!sad.Brain.AcceptOrder(false)) no++;
            Check("KOY-011", no > 10 && no < 50, $"Ruh hali çökmüş köylü 60 emirden {no} tanesini reddetti");
        }

        IEnumerator S_Hunger()
        {
            HoldResidents();
            // only the food of the test: no wild food or forgotten piles in the neighbourhood
            foreach (var o in Things(A, 90f, x => x is ResourceNode n && n.IsCollectable && StockLootJob.StoredItemOf(x.Definition) != null && StockLootJob.StoredItemOf(x.Definition).IsFood)) o.Remove();
            // only rotten food: the last thing he touches
            var hut = B(BuildingType.Storage, new Vector2(2f, 1f));
            var a = V(new Vector2(-2f, 0f), VillagerRole.Villager, null, false);
            var iron = V(new Vector2(-3f, -2f), VillagerRole.Villager, null, false);
            Stat(a, StatType.Hunger, 3);
            Stat(iron, StatType.Hunger, 12);
            // the stores of the kingdom are far: they are emptied for this test and filled again
            var kept = new List<(Building b, SpawnableDefinition d, int n)>();
            foreach (var b in Building.All)
                if (b != null && b != hut && b.IsPublicStore)
                    foreach (var s in new List<InventorySlot>(b.Inventory.Slots))
                        if (s.item != null && s.item.IsFood) { kept.Add((b, s.item, s.count)); b.Inventory.Take(s.item, s.count); }
            hut.Stock(C.bread, 6);
            hut.Inventory.Spoil(20f);
            yield return Wait(0.2f);
            bool rotten = hut.Inventory.Slot(C.bread) != null && hut.Inventory.Slot(C.bread).RottenCount == 6;
            Clock(GameClock.Today, 8f);
            a.Needs.Satiety.Set(45f);
            iron.Needs.Satiety.Set(45f);
            float ha = a.Needs.Health.current, hi = iron.Needs.Health.current;
            yield return Hours(1f);
            bool waited = hut.Inventory.Count(C.bread) == 6;
            a.Needs.Satiety.Set(0f);
            iron.Needs.Satiety.Set(0f);
            a.Needs.Health.Set(a.MaxHealth);
            iron.Needs.Health.Set(iron.MaxHealth);
            yield return Until(() => hut.Inventory.Count(C.bread) < 6, 25f);
            TimeControl.SetSpeed(1);
            yield return Wait(6f);
            TimeControl.SetSpeed(0);
            if (hut.Inventory.Count(C.bread) == 6) Line($"# kapı {P(hut.DoorPoint)}; {a.DisplayName} {P(a.GroundPoint)} {a.Brain.Doing}, tokluk {F(a.Needs.Satiety.current)}; {iron.DisplayName} {P(iron.GroundPoint)} {iron.Brain.Doing}, tokluk {F(iron.Needs.Satiety.current)}");
            Check("KOY-017", rotten && waited, $"Tokluk 45'te bozuk ekmeğe dokunulmadı ({hut.Inventory.Count(C.bread)}/6 kaldı); tokluk 0'da tokluk {F(a.Needs.Satiety.current)} / Demir Mide {F(iron.Needs.Satiety.current)}, can {F(a.Needs.Health.Normalized * 100f, "0")}% / {F(iron.Needs.Health.Normalized * 100f, "0")}%");
            // raw meat next to it is preferred
            hut.Stock(C.rawMeat, 4);
            int r0 = hut.Inventory.Count(C.bread);
            a.Needs.Satiety.Set(5f);
            a.Needs.Health.Set(a.MaxHealth);
            yield return Until(() => hut.Inventory.Count(C.rawMeat) < 4 || hut.Inventory.Count(C.bread) < r0, 25f);
            Check("KOY-017", hut.Inventory.Count(C.rawMeat) < 4 && hut.Inventory.Count(C.bread) == r0, "Bozuk ekmek ile çiğ et arasında çiğ eti seçti");
            var t = V(new Vector2(6f, 0f));
            t.Needs.Satiety.Set(10f);
            t.Needs.Health.Set(t.MaxHealth);
            float th = t.Needs.Health.current;
            t.Eat(C.bread, true);
            Check("KOY-017", Mathf.Abs(t.Needs.Satiety.current - 15f) < 0.05f && th - t.Needs.Health.current >= C.rawFoodHealthLoss, $"Bozuk yemek tokluk +5, can -{F(th - t.Needs.Health.current)} (çiğ yemek -{F(C.rawFoodHealthLoss)})");
            hut.Remove();
            foreach (var k in kept) if (k.b != null) k.b.Stock(k.d, k.n);
        }

        IEnumerator S_Sleep()
        {
            var home = B(BuildingType.House, new Vector2(8f, 4f));
            var v = V(new Vector2(6f, 0f), VillagerRole.Villager, null, false);
            yield return Wait(0.3f);
            v.Memory.homeUid = home.Uid;
            Clock(GameClock.Today, 21.98f);
            yield return Until(() => ReferenceEquals(v.Movement.Host, home), 25f);
            bool slept = v.Brain.Activity == Activity.Sleeping;
            Check("KOY-024", ReferenceEquals(v.Movement.Host, home), $"Uyku saatinde evine girdi: {v.Brain.Doing}");
            home.Release(v.Movement);
            // twenty cells away
            float d = 0f;
            Vector2 far = Vector2.zero;
            bool FarPoint(float want, out Vector2 at)
            {
                at = Vector2.zero;
                for (int i = 0; i < 400; i++)
                {
                    var q = home.DoorPoint + Random.insideUnitCircle.normalized * want;
                    var c = MapData.WorldToCell(q);
                    if (!Map.InBounds(c) || !Map.IsLand(c) || !Map.IsWalkable(c)) continue;
                    if (Vector2.Distance(q, Settlement.Center) < want * 0.8f && want > 30f) continue;
                    PathOf(q, home.DoorPoint, out bool way);
                    if (!way) continue;
                    at = q;
                    return true;
                }
                return false;
            }
            if (FarPoint(20f, out far))
            {
                v.transform.position = far;
                FogOfWar.Reveal(far, 12f);
                FogOfWar.Reveal((far + home.DoorPoint) * 0.5f, 14f);
                Clock(GameClock.Today, 21.98f);
                TimeControl.SetSpeed(1);
                yield return Until(() => ReferenceEquals(v.Movement.Host, home), 40f);
                TimeControl.SetSpeed(0);
                d = Vector2.Distance(far, home.DoorPoint);
                Check("KOY-019", ReferenceEquals(v.Movement.Host, home), $"{F(d)} hücre uzaktayken uyku saatinde eve yürüdü: {v.Brain.Doing}");
            }
            home.Release(v.Movement);
            // far from everything: a second house as a decoy is not there, the settlement too must be far
            Vector2 lost = Vector2.zero;
            bool got = false;
            for (int i = 0; i < 2000 && !got; i++)
            {
                var q = Settlement.Center + Random.insideUnitCircle.normalized * Random.Range(45f, 90f);
                var c = MapData.WorldToCell(q);
                if (!Map.InBounds(c) || !Map.IsLand(c) || !Map.IsWalkable(c) || Vector2.Distance(q, home.DoorPoint) < 40f) continue;
                bool near = false;
                foreach (var b in Building.All) if (b != null && b.Type == BuildingType.House && b.IsUsable && Vector2.Distance(b.DoorPoint, q) < 35f) near = true;
                if (near) continue;
                lost = q;
                got = true;
            }
            if (got)
            {
                v.Movement.Worker.ClearJobs();
                v.transform.position = lost;
                FogOfWar.Reveal(lost, 14f);
                Clock(GameClock.Today, 21.98f);
                // while he is farther than the search radius from any bed he never goes to sleep; he works on
                bool slept30 = false;
                var did = new HashSet<string>();
                float farFor = 0f, end30 = Time.realtimeSinceStartup + 25f;
                TimeControl.SetSpeed(1);
                while (Time.realtimeSinceStartup < end30)
                {
                    yield return null;
                    if (Vector2.Distance(v.GroundPoint, home.DoorPoint) < C.sleepSearchRadius + 1f || Vector2.Distance(v.GroundPoint, Settlement.Center) < C.sleepSearchRadius + 1f) break;
                    farFor += Time.deltaTime;
                    did.Add(v.Brain.Doing);
                    if (v.Brain.Activity == Activity.Sleeping) slept30 = true;
                }
                TimeControl.SetSpeed(0);
                Check("KOY-018", !slept30 && farFor > 2f, $"Evden {F(Vector2.Distance(lost, home.DoorPoint))}, köyden {F(Vector2.Distance(lost, Settlement.Center))} hücre uzakta, uyku saatinde {F(farFor / Map.Gameplay.HourSeconds)} oyun saati boyunca uyumaya gitmedi (sınır {F(C.sleepSearchRadius)}); yaptığı: {Names(did)}");
            }
            // soldiers in the barracks, priests in the church, else the castle
            var barracks = B(BuildingType.ArmyHouse, new Vector2(-9f, 4f));
            var church = B(BuildingType.Church, new Vector2(-2f, 4f));
            home.Remove();
            var s = V(new Vector2(-8f, 0f), VillagerRole.Warrior, null, false);
            var p = V(new Vector2(-1f, 0f), VillagerRole.Priest, null, false);
            yield return Wait(0.2f);
            Clock(GameClock.Today, 21.98f);
            TimeControl.SetSpeed(1);
            yield return Until(() => s.Movement.IsHidden && p.Movement.IsHidden, 30f);
            TimeControl.SetSpeed(0);
            Check("KOY-024", ReferenceEquals(s.Movement.Host, barracks) || (s.Movement.Host is Building h1 && h1.Type == BuildingType.House), $"Asker: {s.Brain.Doing}");
            Check("KOY-024", ReferenceEquals(p.Movement.Host, church) || (p.Movement.Host is Building h2 && h2.Type == BuildingType.House), $"Rahip: {p.Brain.Doing}");
            _ = slept;
            barracks.Remove();
            church.Remove();
        }

        IEnumerator S_Routine()
        {
            // one villager, one work after the other by priority
            Clock(GameClock.Today, 8f);
            var store = B(BuildingType.Storage, new Vector2(9f, 5f));
            var res = new List<string>();
            bool all = true;
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var rockDef = PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0];
            var house = BDef(BuildingType.House);
            foreach (var work in WorkTypes.All)
            {
                if (work == StatType.Healing) continue; // only priests
                var made = new List<WorldObject>();
                object goal = null;
                switch (work)
                {
                    case StatType.Building:
                    {
                        var t = WorldObjectFactory.Create(house, MapData.WorldToCell(A + new Vector2(2f, 0f)), Vector2.zero, null, Map, configure: o => (o as Building).BeginConstruction(1, false)) as Building;
                        made.Add(t);
                        goal = t;
                        break;
                    }
                    case StatType.Woodcutting: { var t = Put(treeDef, new Vector2(2f, 0f)); Designations.Mark(t); made.Add(t); goal = t; break; }
                    case StatType.Mining: { var t = Put(rockDef, new Vector2(2f, 0f)); Designations.Mark(t); made.Add(t); goal = t; break; }
                    case StatType.Farming: { var t = B(BuildingType.Field, new Vector2(2f, -1f)); made.Add(t); goal = t; break; }
                    case StatType.Baking: { var t = B(BuildingType.Furnace, new Vector2(2f, 0f)); store.Stock(C.grain, 12); store.Stock(C.wood, 12); made.Add(t); goal = t; break; }
                    case StatType.Hunting:
                    {
                        var sh = SheepHerds.Ensure().Add(A + new Vector2(2f, 0f), -9, A + new Vector2(2f, 0f), SheepColor.DirtyWhite);
                        sh.SetMarked(true);
                        goal = sh;
                        break;
                    }
                }
                var v = V(new Vector2(-2f, 0f), VillagerRole.Villager, null, false);
                foreach (var s in WorkTypes.All) { v.SetPriority(s, s == work ? 1 : 0); }
                Stat(v, work, 4);
                Clock(GameClock.Today, 8f);
                string doing = "";
                bool right = false;
                float end = Time.realtimeSinceStartup + 7f;
                while (Time.realtimeSinceStartup < end && !right)
                {
                    yield return null;
                    var job = v.Movement.Worker.Current;
                    if (job == null) continue;
                    doing = v.Brain.Doing;
                    if (goal != null && ReferenceEquals(job.TargetObject, goal)) right = true;
                    if (work == StatType.Fishing && job is FishJob) right = true;
                    if (work == StatType.Baking && doing.StartsWith("Fırın")) right = true;
                    if (work == StatType.Efficiency && (job is HaulJob || job is SupplyJob || job is DeliverJob)) right = true;
                }
                if (work == StatType.Efficiency && !right)
                {
                    // a template far from done waits for its materials
                    var t = WorldObjectFactory.Create(house, MapData.WorldToCell(A + new Vector2(2f, 0f)), Vector2.zero, null, Map, configure: o => (o as Building).BeginConstruction(1, true)) as Building;
                    made.Add(t);
                    store.Stock(C.wood, 50);
                    store.Stock(C.stone, 50);
                    // (the kingdom's own people would take the job: at most two carry for one site)
                    var others = new List<(Villager who, int was)>();
                    foreach (var r in residents) if (r != null) { others.Add((r, r.PriorityOf(work))); r.SetPriority(work, 0); r.Movement.Worker.ClearJobs(); }
                    yield return Until(() => v.Movement.Worker.Current is SupplyJob, 9f);
                    foreach (var (who, was) in others) if (who != null) who.SetPriority(work, was);
                    right = v.Movement.Worker.Current is SupplyJob;
                    doing = v.Brain.Doing;
                }
                all &= right;
                res.Add($"{StatInfo.Name(work)}: {doing}{(right ? "" : " (!)")}");
                actors.Remove(v);
                Destroy(v.gameObject);
                if (goal is Sheep sheep && sheep != null) Object.Destroy(sheep.gameObject);
                foreach (var o in made) if (o != null) o.Remove();
                foreach (var o in Things(A, 12f, x => !(x is Building))) o.Remove();
                yield return null;
            }
            Check("KOY-022", all, "Yalnız bir iş açıkken yaptığı: " + string.Join("; ", res));
            // the order of priorities
            var w = V(new Vector2(-2f, 0f), VillagerRole.Villager, null, false);
            foreach (var s in WorkTypes.All) { Stat(w, s, 4); w.SetPriority(s, 0); }
            var tree = Put(treeDef, new Vector2(2f, 0f));
            var rock = Put(rockDef, new Vector2(-1f, 2f));
            Designations.Mark(tree);
            Designations.Mark(rock);
            w.SetPriority(StatType.Woodcutting, 1);
            w.SetPriority(StatType.Mining, 2);
            Clock(GameClock.Today, 8f);
            yield return Until(() => w.Movement.Worker.Current != null && w.Movement.Worker.Current.TargetObject != null, 6f);
            bool first = ReferenceEquals(w.Movement.Worker.Current?.TargetObject, tree);
            Check("KOY-022", first, "Taş daha yakınken önceliği 1 olan ağaca gitti");
            // free time
            tree.Remove();
            rock.Remove();
            Clock(GameClock.Today, 18.1f);
            var free = new HashSet<string>();
            float far = 0f;
            int fog = 0;
            float e2 = Time.realtimeSinceStartup + 14f;
            TimeControl.SetSpeed(2);
            var soldier = V(new Vector2(0f, 3f), VillagerRole.Warrior, null, false);
            var dummy = B(BuildingType.Scarecrow, new Vector2(3f, 3f));
            var sold = new HashSet<string>();
            while (Time.realtimeSinceStartup < e2)
            {
                yield return null;
                foreach (var r in residents) if (r != null && !r.Movement.IsHidden) { free.Add(r.Brain.Doing); far = Mathf.Max(far, Vector2.Distance(r.GroundPoint, Settlement.RecreationCenter)); if (FogOfWar.IsHidden(r.GroundPoint)) fog++; }
                sold.Add(soldier.Brain.Doing);
            }
            TimeControl.SetSpeed(0);
            Check("KOY-023", fog == 0 && free.Count > 0, $"Köyün köylüleri serbest zamanda: {Names(free)}; merkezden en çok {F(far)} hücre uzakta; sise girmediler");
            Check("KOY-023", new List<string>(sold).Exists(x => x.Contains("Kukla")), $"Asker: {Names(sold)}");
            dummy.Remove();
            store.Remove();
        }

        IEnumerator S_Soldiers()
        {
            foreach (var g0 in new List<Goblin>(Goblin.All)) if (g0 != null && g0.Camp < 0 && Vector2.Distance(g0.GroundPoint, A) < 25f) g0.Despawn();
            var s = V(new Vector2(-6f, 0f), VillagerRole.Warrior, null, false);
            s.Memory.invulnerableUntil = Time.time + 9999f;
            Stat(s, StatType.Sword, 5);
            Clock(GameClock.Today, 9f);
            yield return Wait(1f);
            Goblin At(float d)
            {
                var g = Goblin.Spawn(GoblinType.Normal, s.GroundPoint + new Vector2(d, 0f), -1, -1, false, 1);
                g.Brain.enabled = false;
                return g;
            }
            IEnumerator Freeze(Villager v, float sec, Goblin g, float min, HashSet<bool> hit)
            {
                float end = Time.realtimeSinceStartup + sec;
                while (Time.realtimeSinceStartup < end)
                {
                    // the patrol must not carry him nearer
                    if (g != null && Vector2.Distance(v.GroundPoint, g.GroundPoint) < min && v.Brain.Activity != Activity.Defending) g.Teleport(v.GroundPoint + new Vector2(min + 0.5f, 0f));
                    if (v.Brain.Activity == Activity.Defending) hit.Add(true);
                    yield return null;
                }
            }
            var far = At(10f);
            var seen = new HashSet<bool>();
            yield return Freeze(s, 5f, far, 9.5f, seen);
            Check("KOY-026", seen.Count == 0, $"10 hücre uzaktaki gobline saldırmadı ({s.Brain.Doing}); yarıçap {F(C.soldierAggroRadius)}");
            far.Teleport(s.GroundPoint + new Vector2(6f, 0f));
            yield return Until(() => s.Brain.Activity == Activity.Defending, 4f);
            bool near = s.Brain.Activity == Activity.Defending;
            Note("KOY-026", $"6 hücreye gelince: {s.Brain.Doing} ({near})");
            far.Despawn();
            s.Movement.Worker.ClearJobs();
            // a mercenary
            var m = Mercenaries.Hire(A + new Vector2(0f, 4f));
            actors.Add(m);
            m.Memory.invulnerableUntil = Time.time + 9999f;
            yield return Wait(0.8f);
            var g2 = Goblin.Spawn(GoblinType.Normal, m.GroundPoint + new Vector2(5.5f, 0f), -1, -1, false, 1);
            g2.Brain.enabled = false;
            yield return Until(() => m.Brain.Activity == Activity.Defending, 5f);
            Check("KOY-027", m.Brain.Activity == Activity.Defending, $"Paralı {VillagerRoles.Name(m.Role)}: {m.Brain.Doing}");
            g2.Despawn();
            m.Movement.Worker.ClearJobs();
            // a goblin in the fog: in the Purple Crowned Plain the sight is short, six cells away is hidden
            var plain = WorldFeatures.Find(FeatureKeys.PurplePlain);
            s.transform.position = plain.Center;
            yield return Wait(0.6f);
            Vector2 f = plain.Center + new Vector2(6f, 0f);
            for (int i = 0; i < 40; i++)
            {
                var q = plain.Center + Random.insideUnitCircle.normalized * 6f;
                if (FogOfWar.IsHidden(q) && Map.IsWalkable(MapData.WorldToCell(q))) { f = q; break; }
            }
            var g3 = Goblin.Spawn(GoblinType.Normal, f, -1, -1, false, 1);
            g3.Brain.enabled = false;
            bool attacked = false;
            int hiddenFrames = 0;
            float e = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < e)
            {
                s.transform.position = plain.Center;
                yield return null;
                if (FogOfWar.IsHidden(g3.GroundPoint)) hiddenFrames++;
                if (s.Brain.Activity == Activity.Defending) attacked = true;
            }
            Check("KOY-028", hiddenFrames > 100 && !attacked, $"Mor Taçlı Ova'da 6 hücredeki sisli gobline 5 sn boyunca saldırmadı ({s.Brain.Doing}; goblinin sisli olduğu kare {hiddenFrames})");
            g3.Despawn();
            s.transform.position = A + new Vector2(-6f, 0f);
            // the dice of an attack
            GameModeManager.Instance.SetMode(GameMode.Developer);
            int hits = 0, crits = 0, n = 4000;
            for (int i = 0; i < n; i++)
            {
                var h = new HitInfo { Damage = 10, DicePart = 5, HitBonus = 3, Attacker = s.Movement, Multiplier = 1f, BuildingMultiplier = 1f };
                if (CombatRules.RollToHit(ref h, 14)) hits++;
                if (h.Crit) crits++;
            }
            float share = hits / (float)n;
            Check("KOY-029", Mathf.Abs(share - 0.5f) < 0.03f, $"İsabet +3, zırh sınıfı 14 iken 4000 atışta isabet %{F(share * 100f, "0.0")} (d20 + 3 ≥ 14 beklenen %50), kritik %{F(100f * crits / n, "0.0")}");
            // missed arrows stick in the ground for three hours
            var ar = V(new Vector2(-5f, -4f), VillagerRole.Archer);
            Stat(ar, StatType.Archery, 1);
            var target = G(GoblinType.Normal, new Vector2(0f, -4f));
            target.Brain.enabled = false;
            target.SetBaseMaxHealth(5000f);
            target.SetHealth(5000f);
            SetField(target.Block, "armorClass", target.Block.armorClass);
            Order(ar, new AttackJob(new List<ICombatTarget> { target }));
            GameObject arrow = null;
            yield return Until(() => (arrow = GameObject.Find("Stuck Arrow")) != null, 25f);
            ar.Movement.Worker.ClearJobs();
            yield return Wait(0.3f);
            yield return WorldShot("stuck_arrow", target.GroundPoint, 5f);
            bool stuck = arrow != null;
            if (stuck)
            {
                float t0 = GameClock.Now;
                yield return Hours(2.6f);
                bool there = arrow != null;
                yield return Hours(0.6f);
                Check("KOY-029", there && arrow == null, $"Iskalanan ok yere saplandı; 2,6 saatte duruyordu, {F(GameClock.Now - t0)} saatte kayboldu");
            }
            else Check("KOY-029", false, "25 saniyede ıskalanan ok görülmedi");
            GameModeManager.Instance.SetMode(GameMode.Default);
        }

        IEnumerator S_Miracle()
        {
            var church = B(BuildingType.Church, new Vector2(2f, 1f));
            var p = V(new Vector2(0f, -2f), VillagerRole.Priest);
            Stat(p, StatType.Healing, 20);
            var dead = V(new Vector2(-3f, 0f), VillagerRole.Villager, "Ölen Deneme");
            yield return Wait(0.2f);
            dead.Die("deneme", null);
            yield return Wait(0.5f);
            church.Enter(p.Movement);
            BuildingWindows.Instance.ShowCharacters(church);
            yield return Wait(0.3f);
            yield return Shot("miracle");
            Graveyard.Grave grave = null;
            foreach (var g in Graveyard.Recent(SS.miracleDays)) if (g.name == "Ölen Deneme") grave = g;
            int before = Villager.All.Count;
            bool found = grave != null;
            if (found) Call(BuildingWindows.Instance, "Miracle", church, p, grave);
            yield return Wait(0.3f);
            Villager back = null;
            foreach (var v in Villager.All) if (v != null && !v.IsDead && v.DisplayName == "Ölen Deneme") back = v;
            if (back != null) actors.Add(back);
            bool used = GameCalendar.Day - p.Memory.miracleDay < 7;
            Check("KOY-031", found && back != null && Vector2.Distance(back.GroundPoint, church.DoorPoint) < 2f && used, $"Mucize: ölen köylü kilisenin kapısında geri geldi (kapıya {(back != null ? F(Vector2.Distance(back.GroundPoint, church.DoorPoint)) : "-")} hücre, canı {(back != null ? F(back.Needs.Health.current, "0") : "-")}); bu hafta kullanıldı sayılıyor ({used})");
            // four days later the grave is too old
            var d2 = V(new Vector2(-4f, 0f), VillagerRole.Villager, "Eski Ölü");
            yield return null;
            d2.Die("deneme", null);
            yield return Wait(0.2f);
            int day = GameClock.Today;
            Clock(day + 4, 9f);
            bool old = false;
            foreach (var g in Graveyard.Recent(SS.miracleDays)) if (g.name == "Eski Ölü") old = true;
            Check("KOY-031", !old, "4 gün önce ölen için Mucize satırı çıkmıyor (sınır 3 gün)");
            Clock(day, 9f);
            church.ReleaseAll();
            church.Remove();
            _ = before;
            // the journal page
            Check("KOY-034", !Villager.JournalsWritten && p.Journal.Count == 0, $"Günlük yazımı kapalı (JournalsWritten = {Villager.JournalsWritten}); köylünün günlüğünde {p.Journal.Count} satır");
        }

        IEnumerator S_SheepHerd()
        {
            var herds = SheepHerds.Ensure();
            var flock = new List<Sheep>();
            Vector2 home = A + new Vector2(2f, 0f);
            for (int i = 0; i < 8; i++) flock.Add(herds.Add(home + Random.insideUnitCircle * 2f, -11, home, SheepColor.DirtyWhite));
            yield return Wait(0.5f);
            var looks = new HashSet<string>();
            float spread = 0f;
            TimeControl.SetSpeed(2);
            float end = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                foreach (var s in flock) if (s != null) { looks.Add(((SpriteRenderer)s.Body).sprite.name.Split('_')[0]); spread = Mathf.Max(spread, Vector2.Distance(s.transform.position, home)); looks.Add(Get(s, "state").ToString()); }
            }
            TimeControl.SetSpeed(0);
            yield return WorldShot("flock", home, 9f);
            var h = V(new Vector2(-6f, 0f));
            Stat(h, StatType.Hunting, 8);
            Select(h);
            Commands.OpenSheepMenu(flock[0], ScreenOf(flock[0].transform.position), Selection().Selected);
            string m4 = MenuText();
            Choose("Av için işaretle");
            bool marked = flock[0].MarkedForHunt;
            Commands.OpenSheepMenu(flock[0], ScreenOf(flock[0].transform.position), Selection().Selected);
            Choose("Avla");
            Vector2 where = Vector2.zero;
            var prey = flock[0];
            bool fled = false;
            end = Time.realtimeSinceStartup + 90f;
            TimeControl.SetSpeed(1);
            while (prey != null && prey.IsAlive && Time.realtimeSinceStartup < end)
            {
                where = prey.transform.position;
                if (Get(prey, "state").ToString() == "Flee") fled = true;
                yield return null;
            }
            TimeControl.SetSpeed(0);
            yield return Wait(0.3f);
            // meat may already be on its way home on his shoulders
            int meat = CountOnGround(C.rawMeat, where, 5f) + (h.Movement.Carrier != null && h.Movement.Carrier.IsHolding && h.Movement.Carrier.Held.Definition == C.rawMeat ? h.Movement.Carrier.Held.Amount : 0);
            var kinds = new HashSet<string>();
            foreach (var o in Things(where, 5f, x => x.Definition.Kind == WorldObjectKind.Item)) kinds.Add(o.DisplayName);
            Check("KOY-035", spread < 12f && looks.Count > 2 && marked && fled && meat > 0, $"Sürü evinin {F(spread)} hücre çevresinde dolaştı ({Names(looks)}). Menü: {m4}; işaretlendi, avlanırken kaçtı ({fled}), {meat} çiğ et düştü");
            Check("KOY-036", !kinds.Contains("Yün") && C.sheepMeat.Max > 0, "Ölen koyundan düşen: " + Names(kinds));
            // the hunter carries the meat above his head
            h.Movement.Worker.ClearJobs();
            var pile = Things(where, 5f, x => x.Definition == C.rawMeat);
            var meatPile = pile.Count > 0 ? pile[0] : Put(C.rawMeat, new Vector2(-5f, -5f), 3);
            h.transform.position = meatPile.GroundPoint + new Vector2(-1.5f, 0f);
            yield return Wait(0.2f);
            Order(h, new CarryLootJob(meatPile));
            float until = Time.realtimeSinceStartup + 12f;
            while (!h.Movement.Carrier.IsHolding && Time.realtimeSinceStartup < until) yield return null;
            yield return Wait(0.1f);
            yield return null;
            var set = h.Movement.Animations;
            var held = Held(h);
            Check("ENV-019", h.Movement.Carrier.IsHolding && FramesOf(h, set.holdIdle, set.holdRun) && held != null && held.enabled && held.sprite.name.Contains("Meat"), $"Et taşıyan avcı: {h.Movement.Body.sprite.name}, başının üstünde {(held != null && held.sprite != null ? held.sprite.name : "-")}");
            yield return WorldShot("meat_carrier", h.GroundPoint + Vector2.up * 0.5f, 3f);
            if (h.Movement.Carrier.IsHolding) h.Movement.Carrier.DropHere();
            // the shepherd
            Stat(h, StatType.Hunting, 10);
            Select(h);
            Sheep leadSheep = null;
            foreach (var s in flock) if (s != null && s.IsAlive) { leadSheep = s; break; }
            foreach (var s in flock) if (s != null) s.transform.position = home + Random.insideUnitCircle * 1.5f;
            yield return Wait(0.3f);
            Commands.OpenSheepMenu(leadSheep, ScreenOf(leadSheep.transform.position), Selection().Selected);
            string m10 = MenuText();
            bool can = Choose("Şuraya sür");
            yield return Wait(0.2f);
            Vector2 to = A + new Vector2(-9f, 4f);
            int alive = 0;
            foreach (var s in flock) if (s != null && s.IsAlive) alive++;
            int could = Mathf.Min(alive, SS.shepherdMax);
            yield return ClickWorld(to);
            int most = 0;
            end = Time.realtimeSinceStartup + 25f;
            TimeControl.SetSpeed(1);
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                int n = 0;
                foreach (var s in flock) if (s != null && s.IsHerded) n++;
                most = Mathf.Max(most, n);
                if (most > 0 && n == 0) break;
            }
            TimeControl.SetSpeed(0);
            int came = 0;
            foreach (var s in flock) if (s != null && Vector2.Distance(s.transform.position, to) < 5f) came++;
            Check("KOY-035", can && most == could && came >= Mathf.CeilToInt(could * 0.6f), $"Menü (Avcılık 10): {m10}; {alive} koyundan aynı anda {most} (en çok {SS.shepherdMax}) koyun sürüldü, {came} tanesi gösterilen yere vardı");
            foreach (var s in flock) if (s != null) Object.Destroy(s.gameObject);
        }

        IEnumerator S_Migration()
        {
            var made = new List<Building>();
            for (int i = 0; i < 8; i++) made.Add(B(BuildingType.House, new Vector2(-9f + (i % 4) * 5f, 3f - 6f * (i / 4))));
            yield return Wait(0.2f);
            foreach (var r in residents) if (r != null) r.SetMoodShare(0.9f);
            foreach (var g in GoblinDirector.Groups) if (g != null) g.raiding = false;
            bool open = Migration.Welcoming(out int beds);
            var st = Get(typeof(Migration), "st");
            var spans = new List<int>();
            for (int i = 0; i < 300; i++) spans.Add(W.migrationEvery.Roll());
            spans.Sort();
            int n0 = Villager.All.Count;
            SetField(st, "nextDay", GameClock.Today + 1);
            var came = new List<int>();
            for (int k = 0; k < 4; k++)
            {
                foreach (var g in GoblinDirector.Groups) if (g != null) g.raiding = false;
                foreach (var v in Villager.All) if (v != null && !v.IsDead) v.SetMoodShare(0.9f);
                SetField(st, "nextDay", GameClock.Today + 1);
                int b0 = Villager.All.Count;
                Clock(GameClock.Today + 1, 5.97f);
                yield return Until(() => GameCalendar.Hour >= 6.05f, 8f);
                yield return Wait(0.3f);
                came.Add(Villager.All.Count - b0);
            }
            int fresh = 0;
            bool rolled = true;
            foreach (var v in Villager.All)
                if (v != null && !residents.Contains(v) && !actors.Contains(v))
                {
                    actors.Add(v);
                    fresh++;
                    foreach (var s in StatInfo.Work) if (v.Stats.Base(s) > 9) rolled = false;
                }
            int ruinBeds = 0;
            foreach (var b in Building.All) if (b != null && b.Type == BuildingType.House && b.IsAbandoned && b.IsUsable) ruinBeds += b.Capacity;
            Check("KOY-037", open && beds < 60 && came.TrueForAll(c => c == 1 || c == 2) && rolled, $"{beds} boş yatak (terk edilmiş evlerdeki {ruinBeds} yatak sayılmıyor), yüksek ruh hali, baskın yok; dört göç gününde gelenler: {string.Join(", ", came)}; aralık zarı 2d6+4 = {spans[0]}-{spans[spans.Count - 1]} gün; {fresh} göçmenin statları başlangıç zarıyla");
            foreach (var v in Villager.All) if (v != null && !v.IsDead) v.SetMoodShare(0.2f);
            bool sad = Migration.Welcoming(out _);
            Check("KOY-037", !sad, "Ruh hali düşükken göç kapalı");
            foreach (var r in residents) if (r != null) r.SetMoodShare(0.8f);
            foreach (var b in made) b.Remove();
            _ = n0;
        }

        // ------------------------------------------------------------------ bubbles

        IEnumerator S_Bubbles()
        {
            var art = C.bubbleArt;
            var v = V(new Vector2(0f, 0f));
            yield return Wait(0.3f);
            Clock(GameClock.Today, 13f);
            // every feeling and symbol: its picture
            var table = new List<(string id, string name, Func<bool> say, Sprite[] want)>
            {
                ("BLN-003", "Mutlu (öğle)", () => v.Say(Feel.Happy, 1f, true), new[] { art.happy }),
                ("BLN-004", "Üzgün", () => v.Say(Feel.Sad, 1f, true), new[] { art.cloud }),
                ("BLN-004", "Yaslı", () => v.Say(Feel.Grief, 1f, true), new[] { art.heartBroken }),
                ("BLN-004", "Sinirli", () => v.Say(Feel.Annoyed, 1f, true), new[] { art.annoyed }),
                ("BLN-004", "Şaşkın", () => v.Say(Feel.Surprised, 1f, true), new[] { art.exclamation }),
                ("BLN-004", "Kafası karışık", () => v.Say(Feel.Confused, 1f, true), new[] { art.question }),
                ("BLN-005", "Acı çeken", () => v.Say(Feel.Pain, 1f, true), new[] { art.angry }),
                ("BLN-006", "Uykulu", () => v.Say(Feel.Sleepy, 1f, true), new[] { art.sleep }),
                ("BLN-006", "Yorgun", () => v.Say(Feel.Tired, 1f, true), new[] { art.waiting }),
                ("BLN-007", "Aç", () => v.Say(Feel.Hungry, 1f, true), new[] { ItemNames.PictureOf(C.cookedMeat), ItemNames.PictureOf(C.bread) }),
                ("BLN-008", "Kararlı", () => v.Say(Feel.Determined, 1f, true), new[] { art.star }),
                ("BLN-008", "Fikir", () => v.Say(Feel.Idea, 1f, true), new[] { art.idea }),
                ("BLN-008", "Para", () => v.Say(Feel.Money, 1f, true), new[] { art.coin }),
                ("BLN-008", "Sevgi", () => v.Say(Feel.Love, 1f, true), new[] { art.heart }),
                ("BLN-011", "Kitap", () => v.Say(PH.SymBook, 1f, true), new[] { art.book }),
                ("BLN-011", "Kalem", () => v.Say(PH.SymPen, 1f, true), new[] { art.pen }),
                ("BLN-012", "Kavga", () => v.Say(PH.SymSwords, 1f, true), new[] { art.swords }),
                ("BLN-013", "Müzik (Ozan olmayan)", () => v.Say(Feel.Music, 1f, true), new[] { art.happy }),
            };
            var shares = new List<string>();
            float worst = 0f;
            bool sizes = true;
            foreach (var t in table)
            {
                KillBubbles();
                yield return null;
                bool said = t.say();
                yield return Wait(0.35f);
                string got = BubbleOf(v);
                bool right = false;
                foreach (var w in t.want) if (w != null && w.name == got) right = true;
                Check(t.id, said && right, $"{t.name}: {got}");
                var b = BubbleObject(v);
                if (b != null)
                {
                    var bg = Get(b, "background") as SpriteRenderer;
                    var inside = Get(b, "content") as SpriteRenderer;
                    if (bg != null && inside != null)
                    {
                        Vector2 off = inside.bounds.center - bg.bounds.center;
                        float share = Mathf.Max(inside.bounds.size.x, inside.bounds.size.y) / bg.bounds.size.y;
                        worst = Mathf.Max(worst, off.magnitude);
                        bool fits = inside.bounds.min.x >= bg.bounds.min.x && inside.bounds.max.x <= bg.bounds.max.x && inside.bounds.min.y >= bg.bounds.min.y && inside.bounds.max.y <= bg.bounds.max.y;
                        if (!fits || Mathf.Abs(share - 0.5f) > 0.05f) sizes = false;
                        shares.Add(F(share));
                    }
                }
                if (t.name == "Üzgün" || t.name == "Aç" || t.name == "Kitap" || t.name == "Mutlu (öğle)") yield return WorldShot("bubble_" + t.id + "_" + table.IndexOf(t), v.GroundPoint + Vector2.up, 3.4f, 400, 300);
            }
            Check("BLN-002", sizes && worst < 0.1f, $"Simge balonun ortasında (en çok {F(worst)} birim kayık), boyu balonun {(shares.Count > 0 ? shares[0] : "-")} katı, hiçbiri taşmıyor");
            // the sun in the morning
            Clock(GameClock.Today, 9f);
            int sun = 0, happy = 0;
            for (int i = 0; i < 60; i++)
            {
                KillBubbles();
                yield return null;
                v.Say(Feel.Happy, 1f, true);
                yield return null;
                string g = BubbleOf(v);
                if (g == Spr(art.sun)) sun++;
                else if (g == Spr(art.happy)) happy++;
            }
            Check("BLN-003", sun > 5 && happy > sun, $"Sabah evresinde 60 mutlu balonun {sun} tanesi güneş, {happy} tanesi gülen yüz");
            // a job he cannot do
            KillBubbles();
            Stat(v, StatType.Woodcutting, 0);
            var tree = Put(PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0], new Vector2(2f, 0f)) as ResourceNode;
            string ask = "";
            for (int i = 0; i < 12 && ask.Length == 0; i++)
            {
                SetField(v, "lastBubbleTime", -999f);
                Order(v, new HitObjectJob(tree, "Kes"));
                yield return Wait(0.3f);
                ask = BubbleOf(v);
            }
            Check("BLN-010", ask == Spr(art.question), $"Odunculuk 0 olan köylüye Kes: {ask}");
            // cool down and the limit
            KillBubbles();
            yield return null;
            var many = new List<Villager>();
            for (int i = 0; i < 9; i++) many.Add(V(new Vector2(-7f + i * 1.7f, 3f)));
            yield return Wait(0.2f);
            int spoke = 0;
            foreach (var m in many) if (m.Say(Feel.Happy, 1f)) spoke++;
            Check("BLN-020", spoke == SpeechBubble.MaxOnScreen && SpeechBubble.ActiveCount <= SpeechBubble.MaxOnScreen, $"9 köylü aynı anda konuşmak istedi: {spoke} balon çıktı (üst sınır {SpeechBubble.MaxOnScreen})");
            yield return WorldShot("bubble_limit", A + new Vector2(0f, 3.5f), 7f, 800, 420);
            yield return Wait(3f);
            KillBubbles();
            yield return null;
            var talker = many[0];
            bool soon = talker.Say(Feel.Happy, 1f);
            SetField(talker, "lastBubbleTime", Time.time - C.bubbleCooldown - 1f);
            bool later = talker.Say(Feel.Happy, 1f);
            Check("BLN-020", !soon && later, $"Aynı köylü hemen yeniden konuşamadı; {F(C.bubbleCooldown)} sn sonra konuştu");
            // in a fight nobody speaks
            KillBubbles();
            yield return null;
            talker.Memory.inFight = true;
            talker.Memory.lastCombatTime = Time.time;
            bool fight = talker.Say(Feel.Pain, 1f, true);
            talker.Memory.inFight = false;
            Check("BLN-022", !fight && !SpeechBubble.HasBubble(talker.transform), "Savaştaki köylü (zorla istense de) balon göstermedi");
            // without pictures
            var human = art.human;
            art.human = null;
            int e0 = errors;
            KillBubbles();
            yield return null;
            v.Movement.Worker.ClearJobs();
            v.Say(Feel.Sad, 1f, true);
            yield return Wait(0.4f);
            string face = BubbleOf(v);
            yield return WorldShot("bubble_old", v.GroundPoint + Vector2.up, 3.4f, 400, 300);
            art.human = human;
            Check("BLN-021", face.StartsWith("yazı: ") && errors == e0, $"Balon resmi boşken eski balon ve kısa yüz: {face}; hata yok");
            KillBubbles();
            // body signs
            var signs = new List<string>();
            bool body = true;
            foreach (var cue in new[] { BodyCue.Celebrate, BodyCue.Shrug, BodyCue.HeadShake, BodyCue.LookAround })
            {
                var who = many[1];
                BodyLanguage.Of(who).Stop();
                yield return null;
                Vector3 s0 = who.Movement.Body.transform.localScale;
                bool flip = who.Movement.Body.flipX;
                BodyLanguage.Play(who, cue, 1f, true);
                float move = 0f;
                float end = Time.realtimeSinceStartup + 1.3f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return new WaitForEndOfFrame();
                    move = Mathf.Max(move, (who.Movement.Body.transform.localScale - s0).magnitude + (who.Movement.Body.flipX != flip ? 1f : 0f));
                }
                bool back = (who.Movement.Body.transform.localScale - s0).magnitude < 0.002f;
                if (move < 0.01f || !back) body = false;
                signs.Add($"{cue} {(move >= 1f ? "döndü" : "gövde " + F(move))}{(back ? "" : " (geri dönmedi)")}");
            }
            Check("BLN-023", body, "Kısa beden dili oynadı ve boy eski hâline döndü: " + string.Join(", ", signs));
            tree.Remove();
        }
    }
}
#endif
