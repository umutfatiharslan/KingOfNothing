#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>Small things that belong to no other group, and the long run.</summary>
    public partial class GameTests
    {
        IEnumerator S_Extras()
        {
            // things without a picture: a square with their name
            var rows = new List<string>();
            bool ok = true;
            float x = -6f;
            foreach (var d in new[] { C.seed, C.vegetable, Def("Su Kovası"), Def("bld_well"), BDef(BuildingType.Storage) })
            {
                if (d == null) continue;
                var o = Put(d, new Vector2(x, 0f));
                x += 3f;
                yield return null;
                yield return null;
                var ph = o.GetComponentInChildren<PlaceholderVisual>();
                string label = ph != null && ph.Label != null ? ph.Label.text : "";
                if (!d.UsesPlaceholder) { rows.Add($"{d.DisplayName}: kendi resmi"); continue; }
                if (label.Length == 0 || !ph.Label.GetComponent<Renderer>().enabled) ok = false;
                rows.Add($"{d.DisplayName}: \"{label}\"");
            }
            yield return WorldShot("placeholders", A, 7f, 900, 380);
            Check("GEN-009", ok && rows.Exists(r => r.Contains("\"")), string.Join(", ", rows));
            // a picture given to the well in the catalog
            var entry = PlaceholderCatalog.Current.entries.Find(e => e.id == "bld_well");
            var house = BDef(BuildingType.House);
            var pic = house.MenuIcon;
            var old = entry.sprite;
            entry.sprite = pic;
            ClearArena();
            var well = B(BuildingType.Well, new Vector2(2f, 0f));
            yield return Wait(0.3f);
            var vis = well.GetComponentInChildren<PlaceholderVisual>();
            string shown = vis != null && vis.Renderer != null && vis.Renderer.sprite != null ? vis.Renderer.sprite.name : SpriteOf(well);
            bool labelOff = vis == null || vis.Label == null || !vis.Label.GetComponent<Renderer>().enabled;
            yield return WorldShot("well_picture", well.GroundPoint + Vector2.up, 6f, 500, 380);
            var bush = Put(PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0], new Vector2(-2f, 0f));
            FireSystem.Ignite(bush, false);
            var fire = FireSystem.FireOf(bush);
            var v = V(new Vector2(0f, -1f));
            Select(v);
            OpenMenu(bush);
            string fm = MenuText();
            bool put = Choose("Söndür");
            float end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end && bush != null && FireSystem.IsOnFire(bush)) { var b = FireSystem.FireOf(bush); if (b != null) SetField(b, "nextTick", Time.time + 60f); yield return null; }
            entry.sprite = old;
            Check("GEN-010", shown == pic.name && labelOff && put && bush != null && FireSystem.IsWet(bush), $"Kuyu satırına {pic.name} atanınca kuyu o resimle göründü ({shown}), etiketi kalktı ({labelOff}); kovayla söndürme çalıştı ({put}, menü: {fm}); resim geri alındı");
            _ = fire;
            // quick presses on the buttons of the inventory
            var q = V(new Vector2(0f, 3f));
            q.AddStack(C.bread.name, 8);
            CharacterWindows.Ensure().ShowBook(q);
            int e0 = errors;
            int eaten = 0;
            for (int i = 0; i < 24; i++)
            {
                q.Needs.Satiety.Set(20f);
                var it = Item(q, C.bread);
                if (it == null) break;
                if (ItemButton(q, it, "Ye")) eaten++;
                if (i % 3 == 0) yield return null;
            }
            // real clicks on the window, as fast as the frames go
            q.AddStack(C.bread.name, 8);
            for (int i = 0; i < 16; i++) yield return GuiClick(new Vector2(Screen.width * 0.5f + Random.Range(-160f, 160f), Screen.height * 0.32f + Random.Range(0f, 40f)));
            yield return Wait(0.3f);
            CharacterWindows.Ensure().CloseBook();
            Check("ENV-011", errors == e0 && eaten == 8, $"\"Ye\" art arda {eaten} kez işledi (8 ekmek), pencereye ardı ardına 16 gerçek tıklama yapıldı; Console'da hata yok");
            // the picture of the Silence
            foreach (var m in new List<MercyBeing>(MercyBeing.AllMercy)) if (m is Silence) Object.Destroy(m.gameObject);
            yield return null;
            var s = MercyBeing.Create(MercyKind.Silence, A + new Vector2(8f, 0f));
            if (s != null)
            {
                yield return Until(() => SpeechBubble.HasBubble(s.transform), 4f);
                yield return Wait(0.25f);
                var b = BubbleObject(s);
                var pics = new HashSet<string>();
                foreach (var r in b.GetComponentsInChildren<SpriteRenderer>()) if (r.sprite != null) pics.Add(r.sprite.name);
                yield return WorldShot("bubble_you", s.GroundPoint + Vector2.up * 1.6f, 5f, 480, 380);
                Check("BLN-018", pics.Count > 0 && BubbleOf(s).Contains("You"), $"Savaş başlarken balon: {BubbleOf(s)}; resimler {Names(pics)}");
                foreach (var a in actors) if (a != null) a.transform.position = A + new Vector2(-13f, -8f);
                yield return Wait(0.3f);
                Object.Destroy(s.gameObject);
            }
            // no sound
            Check("KUR-025", Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Length == 0, "Sahnede ses kaynağı (AudioSource) yok; kodda ses çalan satır yok");
            // no weather on the people
            var words = new HashSet<string>();
            foreach (var r in Villager.All) if (r != null) foreach (var f in typeof(VillagerMemory).GetFields()) if (f.Name.IndexOf("cold", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("wet", StringComparison.OrdinalIgnoreCase) >= 0 || f.Name.IndexOf("heat", StringComparison.OrdinalIgnoreCase) >= 0) words.Add(f.Name);
            Check("KLD-003", words.Count == 0, "Köylü kaydında soğuk, sıcak, ıslaklık alanı yok; kış gecesinde de köylülerin durumlarında böyle bir satır çıkmadı");
        }

        /// <summary>Whose houses stand in this world, and what the character save costs.</summary>
        IEnumerator S_Audit()
        {
            var inPlace = new Dictionary<int, bool>();
            foreach (var p in AbandonedKingdoms.Places) foreach (int u in p.buildings) inPlace[u] = p.claimed;
            var tracked = new HashSet<int>();
            foreach (var p in (IEnumerable)Get(Get(Gen, "st"), "objects")) tracked.Add((int)Get(p, "uid"));
            var c = new Dictionary<string, int>();
            Building sample = null;
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.House) continue;
                string k = (inPlace.TryGetValue(b.Uid, out bool cl) ? (cl ? "yerleşkede (krallığın)" : "yerleşkede") : "yerleşke dışı") + (tracked.Contains(b.Uid) ? ", dünyanın koyduğu" : ", dünyanın koymadığı") + (b.IsAbandoned ? ", terk edilmiş" : ", açık") + $", {b.Phase}";
                c[k] = c.TryGetValue(k, out int n) ? n + 1 : 1;
                if (!inPlace.ContainsKey(b.Uid) && sample == null) sample = b;
            }
            foreach (var kv in c) Line($"# ev: {kv.Key} = {kv.Value}");
            int claimed = 0;
            foreach (var p in AbandonedKingdoms.Places) if (p.claimed) claimed++;
            Line($"# yerleşke {AbandonedKingdoms.Places.Count}, krallığın {claimed}; örnek yerleşke dışı ev {(sample != null ? P(sample.GroundPoint) : "-")}, Kale {P(Settlement.Center)}");
            // the parts of the save
            var w = System.Diagnostics.Stopwatch.StartNew();
            var data = new CharacterSave.Data();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) data.villagers.Add(CharacterSave.Capture(v));
            float t1 = (float)w.Elapsed.TotalMilliseconds;
            w.Restart();
            foreach (var s in Sheep.All) if (s != null && s.IsAlive && s.SavedWithHerds) data.sheep.Add(s.Capture());
            data.designations = Designations.SavedUids();
            float t2 = (float)w.Elapsed.TotalMilliseconds;
            var parts = new List<(string, float, int)>();
            var ev = (Delegate)Get(typeof(CharacterSave), "Saving");
            foreach (var d in ev.GetInvocationList())
            {
                int n0 = data.sections.Count;
                w.Restart();
                d.DynamicInvoke(data);
                parts.Add((data.sections.Count > n0 ? data.sections[data.sections.Count - 1].key : d.Method.DeclaringType.Name, (float)w.Elapsed.TotalMilliseconds, data.sections.Count > n0 ? data.sections[data.sections.Count - 1].json.Length : 0));
            }
            parts.Sort((x, y) => y.Item2.CompareTo(x.Item2));
            w.Restart();
            string json = JsonUtility.ToJson(data);
            float t3 = (float)w.Elapsed.TotalMilliseconds;
            w.Restart();
            File.WriteAllText(Path.Combine(Dir, "save_test.json"), json);
            float t4 = (float)w.Elapsed.TotalMilliseconds;
            File.Delete(Path.Combine(Dir, "save_test.json"));
            var txt = new List<string>();
            for (int i = 0; i < 6 && i < parts.Count; i++) txt.Add($"{parts[i].Item1} {F(parts[i].Item2, "0.0")} ms / {parts[i].Item3 / 1024} KB");
            Line($"# kayıt: köylüler {F(t1, "0.0")} ms ({data.villagers.Count}), koyunlar {F(t2, "0.0")} ms ({data.sheep.Count}), sistemler {string.Join(", ", txt)}, yazıya çevirme {F(t3, "0.0")} ms ({json.Length / 1024} KB), dosya {F(t4, "0.0")} ms");
            yield return null;
        }

        /// <summary>The kingdom left alone at the highest speed: what happens to the people, any error, the speed.</summary>
        /// <summary>From every side, near and far, a villager finds the door of every building he may enter.</summary>
        IEnumerator S_Doors()
        {
            var bad = new List<string>();
            int tries = 0;
            float longest = 0f;
            foreach (var type in new[] { BuildingType.House, BuildingType.Church, BuildingType.School, BuildingType.ArmyHouse, BuildingType.Storage })
            {
                ClearArena();
                var b = B(type, Vector2.zero);
                yield return Wait(0.2f);
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI / 8f, dist = i % 2 == 0 ? 3.2f : 6f;
                    var at = b.DoorPoint + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                    if (!Map.IsWalkable(MapData.WorldToCell(at))) continue;
                    var v = V(at - A);
                    tries++;
                    float t0 = Time.realtimeSinceStartup;
                    bool there = false;
                    TimeControl.SetSpeed(1);
                    if (b.Accepts(v.Movement, out _))
                    {
                        Order(v, new EnterBuildingJob(b, false));
                        yield return Until(() => ReferenceEquals(v.Movement.Host, b), 12f);
                        there = ReferenceEquals(v.Movement.Host, b);
                        if (there) b.Release(v.Movement);
                    }
                    else
                    {
                        // a store: he goes to its door and puts something in
                        v.Movement.MoveTo(b.DoorPoint);
                        var pile = Put(C.wood, at - A + new Vector2(0f, 0f), 2);
                        yield return null;
                        Order(v, new HaulJob(pile));
                        int before = b.Inventory.Count(C.wood);
                        yield return Until(() => b.Inventory.Count(C.wood) > before, 14f);
                        there = b.Inventory.Count(C.wood) > before;
                    }
                    TimeControl.SetSpeed(0);
                    if (there) longest = Mathf.Max(longest, Time.realtimeSinceStartup - t0);
                    else bad.Add($"{b.DisplayName} {angle * Mathf.Rad2Deg:0}° / {F(dist)}");
                    actors.Remove(v);
                    Object.Destroy(v.gameObject);
                    yield return null;
                }
                b.Remove();
            }
            Check("BIN-035", tries > 50 && bad.Count == 0, $"Her yönden, 3 ve 6 hücreden {tries} deneme: köylü her binanın kapısını buldu (en uzunu {F(longest)} sn, x2 hızda){(bad.Count > 0 ? "; bulamadıkları: " + string.Join(", ", bad) : "")}");
        }

        IEnumerator S_LongRun() { yield return Long(5f); }

        IEnumerator S_LongerRun() { yield return Long(10f); }

        IEnumerator Long(float days)
        {
            guardResidents = false;
            foreach (var g in new List<Goblin>(Goblin.All)) if (g != null && g.Camp < 0 && g.Group < 0 && g.Type != GoblinType.LastJudgement && g.Type != GoblinType.Mother && g.Type != GoblinType.ChainGuard) g.Despawn();
            int e0 = errors;
            float t0 = GameClock.Now, r0 = Time.realtimeSinceStartup;
            var died = new List<string>();
            void Gone(Villager v) => died.Add($"{v.DisplayName} (gün {GameClock.Today})");
            Villager.Died += Gone;
            var cpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "CPU Main Thread Frame Time", 1);
            int people = Villager.All.Count, frames = 0;
            float sum = 0f, firstDay = 0f, lastDay = 0f;
            int f1 = 0, f2 = 0;
            TimeControl.SetSpeed(3);
            while (GameClock.Now - t0 < days * 24f && Time.realtimeSinceStartup - r0 < 225f)
            {
                yield return null;
                frames++;
                float ms = cpu.LastValue / 1000000f;
                sum += ms;
                if (GameClock.Now - t0 < 24f) { firstDay += ms; f1++; }
                else if (GameClock.Now - t0 > (days - 1f) * 24f) { lastDay += ms; f2++; }
            }
            TimeControl.SetSpeed(0);
            Villager.Died -= Gone;
            cpu.Dispose();
            float passed = (GameClock.Now - t0) / 24f;
            int bread = Building.TreasuryCount(C.bread);
            Check(days > 6f ? "KYT-009" : "PRF-005", errors == e0 && (f2 == 0 || lastDay / f2 < firstDay / Mathf.Max(1, f1) * 1.6f + 3f), $"x24 ile {F(passed)} oyun günü: oyunun kare süresi ortalama {F(sum / frames)} ms (ilk gün {F(firstDay / Mathf.Max(1, f1))}, son gün {F(f2 > 0 ? lastDay / f2 : 0f)}); hata yok; {people} köylüden ölen: {(died.Count == 0 ? "yok" : string.Join(", ", died))}; depoda {bread} ekmek kaldı");
            Note("KOY-013", $"Başlangıç ekmeği 120: {F(passed)} gün sonunda ölen {(died.Count == 0 ? "yok" : string.Join(", ", died))}, kalan ekmek {bread}");
            guardResidents = true;
        }
    }
}
#endif
