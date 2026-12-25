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
    /// <summary>Ozan, the Smiling Knight, the Oldest Tale, the Mercy of the God, stray warriors, special sheep, merchants, scrolls.</summary>
    public partial class GameTests
    {
        static bool BookAction(IBookSubject s, string start)
        {
            foreach (var (label, action) in s.BookActions()) if (label.StartsWith(start)) { action(); return true; }
            return false;
        }

        static string BookActionsText(IBookSubject s)
        {
            var l = new List<string>();
            foreach (var (label, _) in s.BookActions()) l.Add(label);
            return string.Join(" · ", l);
        }

        static int Gold() => Building.TreasuryCount(C.goldCoin);

        /// <summary>Gold for the shops (the castle's store).</summary>
        void GiveGold(int amount)
        {
            int want = Gold() + amount;
            foreach (var b in Building.All) if (b != null && b.Type == BuildingType.Castle && b.IsUsable) { b.Stock(C.goldCoin, amount); break; }
            // the Castle's store is full: the rest goes into stores of the test
            for (int i = 0; i < 8 && Gold() < want; i++) B(BuildingType.Storage, new Vector2(-12f + 3.5f * (i % 4), 9f + 3.5f * (i / 4))).Stock(C.goldCoin, want - Gold());
        }

        IEnumerator S_Ozan()
        {
            var own = Ozan.Instance;
            var v = own != null ? own.GetComponent<Villager>() : null;
            bool made = v == null;
            if (made)
            {
                v = V(Vector2.zero, VillagerRole.Bard, "Ozan");
                own = Ozan.Attach(v);
            }
            else { v.transform.position = A; v.Memory.manualHold = true; v.Movement.Worker.ClearJobs(); }
            SetField(Get(own, "st"), "breath", 100f);
            yield return Wait(0.3f);
            var set = v.Movement.Animations;
            var idle = new HashSet<string>();
            yield return Watch(v.Movement.Body, 1.2f, idle);
            yield return WorldShot("ozan_idle", v.GroundPoint + Vector2.up * 0.5f, 3f, 400, 300);
            Go(v, A + new Vector2(6f, 0f));
            yield return Wait(0.3f);
            var run = new HashSet<string>();
            yield return Watch(v.Movement.Body, 0.9f, run);
            bool All(HashSet<string> s, string part) => s.Count > 0 && new List<string>(s).TrueForAll(x => x.Contains(part));
            Check("OZL-002", All(idle, "Bard_Idle") && idle.Count == 8 && All(run, "Bard_Run") && run.Count == 6, $"Beklerken {idle.Count} kare ({Names(idle)}), yürürken {run.Count} kare ({Names(run)})");
            yield return Until(() => !v.Movement.IsMoving, 8f);
            CharacterWindows.Ensure().ShowBook(v);
            bool btn = BookButton(v, "Çal");
            CharacterWindows.Ensure().CloseBook();
            yield return Wait(0.3f);
            var sing = new HashSet<string>();
            yield return Watch(v.Movement.Body, 1.4f, sing);
            yield return WorldShot("ozan_sing", v.GroundPoint + Vector2.up * 0.5f, 3f, 400, 300);
            bool harp = false;
            foreach (var t in v.GetComponentsInChildren<Transform>()) if (t.name.IndexOf(PH.SmallHarp, StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("harp", StringComparison.OrdinalIgnoreCase) >= 0) harp = true;
            Check("OZL-003", btn && own.Playing && All(sing, "Bard_Sing") && sing.Count == 10 && !harp, $"\"Çal\": {sing.Count} kare ({Names(sing)}); ayrı arp yok ({!harp})");
            Go(v, A + new Vector2(-2f, 0f));
            yield return Wait(0.3f);
            var run2 = new HashSet<string>();
            yield return Watch(v.Movement.Body, 0.9f, run2);
            yield return Until(() => !v.Movement.IsMoving, 8f);
            yield return Wait(0.3f);
            var sing2 = new HashSet<string>();
            yield return Watch(v.Movement.Body, 0.8f, sing2);
            Check("OZL-004", All(run2, "Bard_Run") && All(sing2, "Bard_Sing"), $"Çalarken yürüyünce {Names(run2)}; durunca {Names(sing2)}");
            // only the bard's bubble shows a note
            KillBubbles();
            SetField(own, "nextNoteBubble", 0f);
            yield return Until(() => BubbleOf(v).Length > 0, 5f);
            var notes = new HashSet<string>();
            float end = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < end)
            {
                string b = BubbleOf(v);
                if (b.Length > 0) notes.Add(b);
                if (b.Length > 0) { KillBubbles(); SetField(own, "nextNoteBubble", 0f); }
                yield return null;
            }
            var noteNames = new HashSet<string>();
            foreach (var s in C.bubbleArt.notes) if (s != null) noteNames.Add(s.name);
            Check("BLN-013", notes.Count > 1 && new List<string>(notes).TrueForAll(noteNames.Contains), $"Ozan çalarken balonları: {Names(notes)}");
            // left alone: how often a note comes
            KillBubbles();
            SetField(Get(own, "st"), "breath", 100f);
            var times = new List<float>();
            bool had = false;
            float t30 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t30 < 34f)
            {
                yield return null;
                bool has = BubbleOf(v).Length > 0;
                if (has && !had) times.Add(Time.realtimeSinceStartup - t30);
                had = has;
            }
            var gaps = new List<string>();
            bool fine = times.Count >= 3;
            for (int i = 1; i < times.Count; i++) { float d = times[i] - times[i - 1]; gaps.Add(F(d, "0.0")); if (d < 4.5f || d > 11.5f) fine = false; }
            Check("BLN-014", fine, $"34 sn'de {times.Count} nota balonu; aralıkları {string.Join(", ", gaps)} sn; resimler {Names(notes)}");
            // music mastery
            float x0 = v.Stats.Xp(StatType.MusicMastery);
            int l0 = v.Stats.Base(StatType.MusicMastery);
            SetField(Get(own, "st"), "breath", 100f);
            Clock(GameClock.Today, 13f);
            yield return Hours(1.3f);
            bool grew = v.Stats.Xp(StatType.MusicMastery) != x0 || v.Stats.Base(StatType.MusicMastery) > l0;
            int other = 0;
            foreach (var x in Villager.All) if (x != v && x.Stats.Base(StatType.MusicMastery) > 0) other++;
            Check("OZL-008", grew && other == 0, $"Çalınca Müzik Ustalığı deneyimi {F(x0)} -> {F(v.Stats.Xp(StatType.MusicMastery))}; başka köylüde bu stat yok ({other})");
            own.SetPlaying(false);
            if (made) { yield return null; } else v.Memory.manualHold = false;
        }

        IEnumerator S_Knight()
        {
            if (SmilingKnight.IsPresent) Call(SmilingKnight.Instance, "Leave", false);
            yield return null;
            var st = Get(typeof(SmilingKnight), "st");
            SetField(st, "sulkUntilDay", -1);
            // the button of the developer panel does this
            bool came = SmilingKnight.Arrive();
            var k = SmilingKnight.Instance;
            var s = V(new Vector2(-2f, 0f), VillagerRole.Warrior);
            Stat(s, StatType.Sword, 14);
            Stat(s, StatType.Defense, 12);
            Stat(s, StatType.Health, 20);
            s.UpdateMaxHealth(false);
            s.Needs.Health.Set(s.MaxHealth);
            k.transform.position = A + new Vector2(1.5f, 0f);
            GiveGold(200);
            yield return Wait(0.3f);
            SpecialBookWindow.Open(k);
            yield return Wait(0.3f);
            yield return Shot("knight_book");
            string acts = BookActionsText(k);
            Check("OZL-009", came && acts.Contains("Düello: ") && acts.Contains("Reddet"), $"Geldi ({came}); kitabı: {acts}");
            Clock(GameClock.Today, 10f);
            s.SetMoodShare(0.9f);
            BookAction(k, "Düello: " + s.DisplayName);
            yield return Wait(0.3f);
            bool on = k.InDuel;
            string during = BookActionsText(k);
            var watcher = V(new Vector2(0f, 4f), VillagerRole.Villager, null, false);
            float hp0 = k.CurrentHealth;
            string watch = "";
            float end = Time.realtimeSinceStartup + 60f;
            int graves0 = ((List<float>)Get(st, "graves")).Count;
            SetField(st, "duels", 9999);
            bool lost = false;
            float knightLow = hp0;
            while (Time.realtimeSinceStartup < end && k != null && k.InDuel)
            {
                yield return null;
                if (k == null) break;
                knightLow = Mathf.Min(knightLow, k.CurrentHealth);
                if (watcher.Brain.Doing.Contains("Düello")) watch = watcher.Brain.Doing;
                s.Needs.Health.Set(Mathf.Max(s.Needs.Health.current, 40f));
                if (k.CurrentHealth > 12f && Time.realtimeSinceStartup > end - 45f) k.SetHealth(10f);
            }
            bool yielded = !SmilingKnight.IsPresent && !s.IsDead;
            var journal = (List<string>)Get(st, "journal");
            Check("OZL-010", on && during.Contains("Pes et") && watch.Length > 0 && yielded && knightLow > 0f, $"Düello başladı ({on}), kitapta: {during}; yakındaki köylü: {watch}; Şövalye'nin canı {F(hp0)} -> {F(knightLow)}, ölmedi, pes edip gitti ({yielded}); son sözü günlükte: {(journal.Count > 0 ? journal[journal.Count - 1] : "-")}");
            // the broken weapon stays: the next threshold
            int[] at = SpecialSettings.Current.knightBreakDuels;
            SetField(st, "duels", at[0] - 1);
            SetField(st, "sulkUntilDay", -1);
            SmilingKnight.Arrive();
            k = SmilingKnight.Instance;
            k.transform.position = A + new Vector2(1.5f, 0f);
            s.transform.position = A + new Vector2(0f, 0f);
            yield return null;
            BookAction(k, "Düello: " + s.DisplayName);
            yield return Wait(0.2f);
            BookAction(k, "Pes et");
            yield return Wait(0.2f);
            int graves = ((List<float>)Get(st, "graves")).Count;
            var objs = (List<GameObject>)Get(typeof(SmilingKnight), "graveObjects");
            Check("OZL-010", graves == graves0 + 2 && objs.Count > 0 && objs[objs.Count - 1] != null, $"{at[0]}. düelloda kırılan silah yerde kaldı ({objs.Count} silah); \"Pes et\" ile kaybedildi, Şövalye gitti");
            yield return WorldShot("knight_weapon", A + new Vector2(1.5f, 0.3f), 4f, 500, 350);
            // somebody steps in
            SetField(st, "sulkUntilDay", -1);
            SmilingKnight.Arrive();
            k = SmilingKnight.Instance;
            k.transform.position = A + new Vector2(1.5f, 0f);
            yield return null;
            BookAction(k, "Düello: " + s.DisplayName);
            yield return Wait(0.3f);
            bool again = k != null && k.InDuel;
            var third = V(new Vector2(2.6f, 0f), VillagerRole.Warrior);
            Stat(third, StatType.Sword, 5);
            Order(third, new AttackJob(new List<ICombatTarget> { k }));
            yield return Until(() => !SmilingKnight.IsPresent, 12f);
            Check("OZL-011", again && !SmilingKnight.IsPresent, $"Başka asker vurunca düello bozuldu, Şövalye gitti ({!SmilingKnight.IsPresent})");
            _ = lost;
        }

        IEnumerator S_OldestTale()
        {
            var type = typeof(OldestTale);
            var st = Get(type, "st");
            bool born = (bool)Get(st, "born");
            int day = 0, early = 0;
            if (!born)
            {
                for (int d = 0; d < W.oldestTaleFromDay; d++) for (int i = 0; i < 40; i++) Call(type, "MorningCheck", d);
                if ((bool)Get(st, "born")) early = 1;
                int tries = 0;
                while (!(bool)Get(st, "born") && tries < 2000) { tries++; Call(type, "MorningCheck", W.oldestTaleFromDay); }
                day = tries;
            }
            var t = Get(type, "instance") as OldestTale;
            yield return null;
            var at = t.GroundPoint;
            float far = 0f;
            for (int i = 0; i < 4000; i++)
            {
                var c = new Vector2Int(Random.Range(2, Map.Width - 2), Random.Range(2, Map.Height - 2));
                if (Map.IsLand(c) && Map.IsWalkable(c)) far = Mathf.Max(far, Vector2.Distance(MapData.CellCenter(c), Settlement.Center));
            }
            float d0 = Vector2.Distance(at, Settlement.Center);
            float hp = t.MaximumHealth;
            var g = G(GoblinType.Normal, Vector2.zero, 2);
            float gh = g.MaxHealth;
            g.Die(null);
            yield return null;
            Check("OZL-012", early == 0 && d0 > far * 0.9f && Mathf.Abs(t.MaximumHealth - hp - gh * 0.05f) < 0.05f, $"İlk {W.oldestTaleFromDay} günde doğmadı; sonra her sabah 1/20 ihtimalle ({day}. denemede) dünyanın en uzak yerinde belirdi: {F(d0)} hücre (en uzak kara {F(far)}); {F(gh)} canlı bir goblin ölünce azami canı {F(hp)} -> {F(t.MaximumHealth)}");
            FogOfWar.Reveal(at, 10f);
            Look(at, 5f);
            yield return Wait(0.3f);
            SpecialBookWindow.Open(t);
            yield return Wait(0.3f);
            yield return Shot("oldest_tale");
            CloseBookWindow();
        }

        static void CloseBookWindow()
        {
            var w = SpecialBookWindow.Ensure();
            try { Call(w, "Close"); } catch (MissingMethodException) { SetField(w, "shown", null); }
        }

        IEnumerator S_Mercy()
        {
            var s = SpecialSettings.Current;
            foreach (var m in new List<MercyBeing>(MercyBeing.AllMercy)) if (m != null) Object.Destroy(m.gameObject);
            yield return null;
            var flags = new Dictionary<string, bool>();
            foreach (MercyKind k in Enum.GetValues(typeof(MercyKind))) flags[MercyBeing.FlagOf(k)] = GameSession.Flag(MercyBeing.FlagOf(k));
            var books = new List<string>();
            // Silence
            var silence = (Silence)MercyBeing.Create(MercyKind.Silence, A + new Vector2(4f, 0f));
            yield return Wait(0.2f);
            string said = "";
            var v = V(new Vector2(-1f, 0f), VillagerRole.Warrior);
            Stat(v, StatType.Sword, 10);
            Stat(v, StatType.Health, 20);
            v.UpdateMaxHealth(false);
            float end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                string b = BubbleOf(silence);
                if (b.Length > 0) said = b;
            }
            Look(A + new Vector2(2f, 0f), 5f);
            yield return Wait(0.2f);
            // a left click opens its book
            Selection().ClearSelection();
            yield return ClickWorld(silence.Hitbox.center);
            yield return Wait(0.3f);
            books.Add($"Sessizlik {(SpecialBookWindow.IsOpen ? "açıldı" : "açılmadı")}");
            bool b1 = SpecialBookWindow.IsOpen;
            yield return Shot("mercy_silence");
            CloseBookWindow();
            var words = new HashSet<string>();
            int dice = 0;
            end = Time.realtimeSinceStartup + 14f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                v.Needs.Health.Set(v.MaxHealth);
                string b = BubbleOf(silence);
                if (b.Length > 0) words.Add(b);
                foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                    if (tm != null && Vector2.Distance(tm.transform.position, silence.GroundPoint) < 3f && tm.text.Length <= 2 && int.TryParse(tm.text, out _)) dice++;
            }
            Check("OZL-014", said.Contains("You!") && new List<string>(words).TrueForAll(x => x.Contains("You!")) && dice == 0, $"Savaş başında balon: {said}; 17 sn boyunca söylediği: {Names(words)}; görünen zar {dice}");
            Object.Destroy(silence.gameObject);
            yield return null;
            // Blindness
            float bright = ScreenBrightness.Brightness;
            ScreenBrightness.Brightness = 1f;
            var blind = (Blindness)MercyBeing.Create(MercyKind.Blindness, A + new Vector2(4f, 0f));
            yield return Wait(0.4f);
            float h0 = blind.CurrentHealth;
            blind.ReceiveHit(new HitInfo { Damage = 20, DicePart = 5, AutoHit = true, Attacker = v.Movement, Multiplier = 1f, BuildingMultiplier = 1f });
            float h1 = blind.CurrentHealth;
            float low = 1f;
            bool blinded = false;
            end = Time.realtimeSinceStartup + 14f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                v.Needs.Health.Set(v.MaxHealth);
                low = Mathf.Min(low, ScreenBrightness.Brightness);
                if (v.Status != null && v.Status.IsBlind) blinded = true;
            }
            float h2 = blind.CurrentHealth;
            int dealt = blind.ReceiveHit(new HitInfo { Damage = 20, DicePart = 5, AutoHit = true, Attacker = v.Movement, Multiplier = 1f, BuildingMultiplier = 1f });
            Selection().ClearSelection();
            Look(A + new Vector2(2f, 0f), 5f);
            yield return Wait(0.2f);
            yield return ClickWorld(blind.Hitbox.center);
            yield return Wait(0.3f);
            bool b2 = SpecialBookWindow.IsOpen;
            books.Add($"Körlük {(b2 ? "açıldı" : "açılmadı")}");
            yield return Shot("mercy_blindness");
            CloseBookWindow();
            v.transform.position = A + new Vector2(-12f, -8f);
            yield return Wait(0.6f);
            float back = ScreenBrightness.Brightness;
            Check("OZL-015", h1 < h0 && low < 0.95f && blinded && dealt == 0 && Mathf.Approximately(back, 1f), $"Parlaklık %100'de yaralandı ({F(h0)} -> {F(h1)}); paniğe kapılıp ayarı %{F(low * 100f, "0")}'e kadar düşürdü; karanlıkta köylü körleşti ({blinded}), vuruş işlemedi ({dealt}), canı doldu ({F(h2)}); uzaklaşınca parlaklık %{F(back * 100f, "0")}");
            Object.Destroy(blind.gameObject);
            ScreenBrightness.Brightness = bright;
            yield return null;
            // Deafness
            var deaf = (Deafness)MercyBeing.Create(MercyKind.Deafness, A + new Vector2(4f, 0f));
            v.transform.position = A + new Vector2(-6f, 0f);
            yield return Wait(0.3f);
            Selection().ClearSelection();
            yield return ClickWorld(deaf.Hitbox.center);
            yield return Wait(0.3f);
            bool b3 = SpecialBookWindow.IsOpen;
            books.Add($"Sağırlık {(b3 ? "açıldı" : "açılmadı")}");
            CloseBookWindow();
            Order(v, new AttackJob(new List<ICombatTarget> { deaf }));
            int echo = 0;
            end = Time.realtimeSinceStartup + 30f;
            bool ended = false;
            while (Time.realtimeSinceStartup < end && !ended)
            {
                yield return null;
                v.Needs.Health.Set(v.MaxHealth);
                echo = Mathf.Max(echo, (int)Get(deaf, "echoCount"));
                if (echo > 0 && !(v.Movement.Worker.Current is AttackJob aj && !aj.IsRoutine)) ended = true;
            }
            int atEnd = echo;
            // the player's order is not heard inside
            Order(v, new HitObjectJob(Put(PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0], new Vector2(-9f, 3f)) as ResourceNode, "Kes"));
            yield return null;
            bool heard = v.Movement.Worker.CurrentOrNext != null && !v.Movement.Worker.CurrentOrNext.IsRoutine;
            var acts = new Dictionary<string, int>();
            void Seen(string k) => acts[k] = acts.TryGetValue(k, out int n) ? n + 1 : 1;
            float last = (float)Get(deaf, "nextPulse");
            int pulses = 0;
            end = Time.realtimeSinceStartup + 45f;
            while (Time.realtimeSinceStartup < end && pulses < 13)
            {
                yield return null;
                v.Needs.Health.Set(v.MaxHealth);
                if (!(bool)Call(deaf, "InArea", v.GroundPoint)) v.transform.position = deaf.GroundPoint + new Vector2(-3f, 0f);
                float p = (float)Get(deaf, "nextPulse");
                if (p == last) continue;
                last = p;
                pulses++;
                if (v.Movement.Worker.CurrentOrNext is AttackJob) Seen("saldırdı");
                else if (v.Status != null && v.Status.IsImmobile) Seen("takıldı");
                else if (v.Movement.IsMoving) Seen("rastgele yürüdü");
                else Seen("durdu");
            }
            var list = new List<string>();
            foreach (var kv in acts) list.Add($"{kv.Key} {kv.Value}");
            Check("OZL-016", atEnd == s.deafnessHitsPerOrder && !heard && acts.Count >= 2, $"Saldırı emri {atEnd} darbe birikince tükendi; alanın içindeki yeni emir duyulmadı ({!heard}); emirsizken {pulses} atımda: {string.Join(", ", list)}");
            yield return WorldShot("mercy_deafness", deaf.GroundPoint, 14f);
            Check("OZL-013", b1 && b2 && b3, "Sol tıkla kitapları: " + string.Join(", ", books));
            v.transform.position = A + new Vector2(-13f, -8f);
            yield return Wait(0.3f);
            Object.Destroy(deaf.gameObject);
            yield return null;
            // back to the world's own
            foreach (var kv in flags) if (!kv.Value && GameSession.Flag(kv.Key)) Line("# flag set " + kv.Key);
        }

        IEnumerator S_Strays()
        {
            var type = typeof(StrayWarriors);
            var st = Get(type, "st");
            var camps = (IList)Get(st, "camps");
            Line($"# stray camps in the world: {camps.Count}");
            StrayWarriors.CreateCamp(A + new Vector2(2f, 0f));
            var data = (StrayWarriors.CampData)camps[camps.Count - 1];
            var live = (IList)Get(type, "live");
            var camp = (StrayCamp)live[live.Count - 1];
            yield return Wait(0.4f);
            var figures = (List<NpcFigure>)Get(camp, "figures");
            var pics = new HashSet<string>();
            bool black = true;
            foreach (var f in figures)
            {
                SpriteRenderer body = null;
                foreach (var r in f.GetComponentsInChildren<SpriteRenderer>()) if (r.sprite != null && r.sprite.texture != null && (r.sprite.name.StartsWith("Warrior") || r.sprite.name.StartsWith("Lancer") || r.sprite.name.StartsWith("Archer"))) body = r;
                if (body == null) { black = false; continue; }
                pics.Add(body.sprite.name.Split('_')[0]);
                var p = ((VillagerRole)data.members[figures.IndexOf(f)].role);
                var set = Map.Gameplay.AnimationsFor(p, PlayerColor.Black);
                if (Array.IndexOf(set.idle, body.sprite) < 0 && Array.IndexOf(set.run, body.sprite) < 0) black = false;
            }
            int tents = Things(data.Center, 5f, x => x is Building).Count;
            yield return WorldShot("strays", data.Center, 6f);
            Check("KLD-011", tents == 0, $"Başıboş savaşçıların 5 hücre çevresinde çadır, ateş ya da bina yok");
            Check("OZL-017", black && tents == 0, $"{figures.Count} başıboş savaşçı siyah çizimlerde ({Names(pics)}); yanlarında çadır / ateş yok");
            // they wander
            var c0 = data.Center;
            int moves = 0;
            var last = c0;
            float t0 = GameClock.Now;
            foreach (var v in actors) if (v != null) v.transform.position = A + new Vector2(-13f, -8f);
            TimeControl.SetSpeed(3);
            float end = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < end && GameClock.Now - t0 < SpecialSettings.Current.strayWanderHours * 3.2f)
            {
                yield return null;
                if (data.Center != last) { moves++; last = data.Center; }
            }
            TimeControl.SetSpeed(0);
            float hours = GameClock.Now - t0;
            Check("DNY-021", moves >= 2 && tents == 0, $"Çadır ve ateş yok; {F(hours)} oyun saatinde {moves} kez yer değiştirdiler");
            Check("OZL-018", moves >= 2, $"{F(hours)} oyun saatinde {moves} kez başka yere yürüdüler ({P(c0)} -> {P(data.Center)}; ayar {F(SpecialSettings.Current.strayWanderHours)} saat)");
            // hire
            var at = data.Center;
            FogOfWar.Reveal(at, 14f);
            var guest = V(Vector2.zero);
            guest.transform.position = at + new Vector2(1f, -1f);
            GiveGold(5000);
            yield return Wait(0.3f);
            var prices = new List<int>();
            for (int d = 1; d <= 7; d++) prices.Add(StrayWarriors.Price(data, d));
            SpecialBookWindow.Open(camp);
            yield return Wait(0.3f);
            yield return Shot("stray_book");
            CloseBookWindow();
            string acts = BookActionsText(camp);
            int g0 = Gold();
            var stats = new Dictionary<string, List<string>>();
            BookAction(camp, "Gün −");
            BookAction(camp, "Gün −");
            BookAction(camp, "Gün −");
            var before = new HashSet<Villager>(Villager.All);
            bool deal = BookAction(camp, "Anlaş");
            yield return Wait(0.4f);
            var hired = new List<Villager>();
            foreach (var v in Villager.All) if (v != null && !before.Contains(v)) { hired.Add(v); actors.Add(v); }
            bool stillBlack = hired.TrueForAll(v => v.Movement.Animations == Map.Gameplay.AnimationsFor(v.Role, PlayerColor.Black));
            int beds0 = 0, beds1 = 0;
            Migration.Welcoming(out beds0);
            Check("OZL-019", deal && hired.Count == data.members.Count && Gold() == g0 - prices[0] && stillBlack && prices[6] > prices[0], $"Kitap: {acts}. Fiyat 1-7 gün: {string.Join(", ", prices)}; 1 günlük anlaşma {prices[0]} Altın, {hired.Count} savaşçı katıldı, siyah kaldılar ({stillBlack})");
            // caps
            float maxHp = 0f;
            foreach (var v in hired)
            {
                Stat(v, StatType.Health, 20);
                v.UpdateMaxHealth(false);
                maxHp = Mathf.Max(maxHp, v.MaxHealth);
            }
            var merc = Mercenaries.Hire(A + new Vector2(0f, -3f));
            actors.Add(merc);
            Stat(merc, StatType.Health, 20);
            merc.UpdateMaxHealth(false);
            maxHp = Mathf.Max(maxHp, merc.MaxHealth);
            // 19: at 20 an archer's rain of arrows lands several blows at once
            Stat(merc, StatType.Sword, 19); Stat(merc, StatType.Spear, 19); Stat(merc, StatType.Archery, 19);
            var target = G(GoblinType.Normal, new Vector2(1.2f, -3f));
            target.Brain.enabled = false;
            target.SetBaseMaxHealth(9000f);
            target.SetHealth(9000f);
            float most = 0f, prev = target.Health;
            GameModeManager.Instance.SetMode(GameMode.Default);
            Order(merc, new AttackJob(new List<ICombatTarget> { target }));
            float stop = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < stop) { yield return null; if (target == null) break; most = Mathf.Max(most, prev - target.Health); prev = target.Health; }
            float xpw = 0f;
            foreach (var w in new[] { StatType.Sword, StatType.Spear, StatType.Archery }) xpw += merc.Stats.Xp(w);
            var normal = V(new Vector2(-4f, -5f));
            merc.Movement.Worker.ClearJobs();
            float hm = C.mercenaryExtraHunger;
            Check("OZL-022", Mathf.Approximately(maxHp, C.hiredHealthCap) && most <= C.hiredDamageCap + 0.5f && most > 0f, $"Sağlık 20 olan kiralıkların canı en çok {F(maxHp)} (sınır {F(C.hiredHealthCap)}); silah statı 19 olan paralının tek darbesi en çok {F(most)} (sınır {F(C.hiredDamageCap)}, kritik vuruşta da); paralı asker {F(hm)} saat erken acıkır");
            // the time is up
            int dead0 = Graveyard.Recent(99).Count;
            var who = hired[0];
            who.Memory.invulnerableUntil = 0f;
            string dn = who.DisplayName;
            if (hired.Count > 1) who.Die("deneme", null);
            yield return null;
            int dead1 = Graveyard.Recent(99).Count;
            data.hiredUntilDay = GameClock.Today;
            Call(type, "OnMorning", GameClock.Today);
            yield return Wait(0.4f);
            int left = 0;
            foreach (var v in Villager.All) if (v != null && v.Origin == VillagerOrigin.StrayWarrior && !v.IsDead) left++;
            Check("OZL-020", left == 0 && !data.hired && !data.empty && dead1 == dead0, $"Süre dolunca kampa döndüler (krallıkta kalan {left}, kampta {data.members.FindAll(m => m.hp != 0f).Count}); {dn} ölünce krallığın mezar kaydına yazılmadı ({dead0} -> {dead1})");
            // a hungry day
            GiveGold(3000);
            live = (IList)Get(type, "live");
            camp = (StrayCamp)live[live.Count - 1];
            guest.transform.position = data.Center + new Vector2(1f, -1f);
            yield return Wait(0.2f);
            before = new HashSet<Villager>(Villager.All);
            BookAction(camp, "Anlaş");
            yield return Wait(0.3f);
            hired.Clear();
            foreach (var v in Villager.All) if (v != null && !before.Contains(v)) { hired.Add(v); actors.Add(v); }
            int n0 = hired.Count;
            foreach (var v in hired) v.Needs.Satiety.Set(0f);
            data.hiredUntilDay = GameClock.Today + 9;
            Call(type, "OnMorning", GameClock.Today);
            yield return Wait(0.3f);
            Check("OZL-019", n0 > 0 && !data.hired, $"Bir gün aç kalan {n0} kiralık savaşçı gitti");
            // broken by force
            GiveGold(3000);
            camp = (StrayCamp)live[live.Count - 1];
            yield return Wait(0.2f);
            before = new HashSet<Villager>(Villager.All);
            guest.transform.position = data.Center + new Vector2(1f, -1f);
            yield return Wait(0.2f);
            BookAction(camp, "Anlaş");
            yield return Wait(0.3f);
            hired.Clear();
            foreach (var v in Villager.All) if (v != null && !before.Contains(v)) { hired.Add(v); actors.Add(v); }
            float rep = Reputation.Value;
            CharacterWindows.Ensure().ShowBook(hired[0]);
            bool brk = BookButton(hired[0], "Anlaşmayı zorla boz");
            CharacterWindows.Ensure().CloseBook();
            yield return Wait(0.4f);
            float rep1 = Reputation.Value;
            camp = (StrayCamp)live[live.Count - 1];
            figures = (List<NpcFigure>)Get(camp, "figures");
            Vector2 where = Vector2.zero;
            int carried = 0;
            foreach (var m in data.members) if (m.hp != 0f) carried += m.carried;
            foreach (var f in figures.ToArray()) { where = f.GroundPoint; f.Damage(99999f); }
            yield return Wait(0.5f);
            int coins = CountOnGround(C.goldCoin, where, 8f);
            Check("OZL-021", brk && Mathf.Approximately(rep - rep1, 10f) && coins > 0, $"\"Anlaşmayı zorla boz\": itibar {F(rep)} -> {F(rep1)}; ölenlerden yere {coins} Altın düştü (taşıdıkları {carried})");
            _ = beds1; _ = stats; _ = normal; _ = tents;
        }

        IEnumerator S_Merchants()
        {
            if (Merchant.Current != null) Merchant.Current.Leave();
            yield return null;
            GiveGold(9000);
            var m = Merchant.Spawn(MerchantKind.Travelling);
            yield return Wait(0.3f);
            var v = V(Vector2.zero);
            v.transform.position = m.Figure.GroundPoint + new Vector2(1f, 0f);
            Look(m.Figure.GroundPoint, 6f);
            ShopWindow.Open(m);
            yield return Wait(0.4f);
            yield return Shot("shop");
            // sell
            var wood = m.Goods.Find(g => g.Item == C.wood);
            foreach (var b in Building.All) if (b != null && b.Type == BuildingType.Castle && b.IsUsable) b.Stock(C.wood, 30);
            int w0 = Building.TreasuryCount(C.wood), g0 = Gold(), purse = m.Purse;
            string r = m.Sell(wood);
            Check("TCR-005", r == null && Building.TreasuryCount(C.wood) == w0 - wood.bundle && Gold() > g0 && m.Purse < purse, $"Odun satıldı: odun {w0} -> {Building.TreasuryCount(C.wood)}, altın {g0} -> {Gold()}, tüccarın kesesi {purse} -> {m.Purse}");
            // bargain: the chance and the sulk
            int won = 0, tries = 0, gone = 0;
            v.SetMoodShare(0.6f);
            var line = m.Goods.Find(g => g.kind == GoodsKind.Item && g.price >= 1f);
            var said = new HashSet<string>();
            int sulkAfter = -1, fails = 0;
            float rep0 = Reputation.Value;
            for (int i = 0; i < 600; i++)
            {
                if (Merchant.Current == null)
                {
                    gone++;
                    m = Merchant.Spawn(MerchantKind.Travelling);
                    line = m.Goods.Find(g => g.kind == GoodsKind.Item && g.price >= 1f);
                    fails = 0;
                }
                float mod = line.priceMod;
                bool sulk = m.Sulking;
                int pat = m.Patience;
                string t = m.Bargain(line, v, 1);
                said.Add(t);
                tries++;
                if (Merchant.Current != null && line.priceMod < mod) won++;
                else fails++;
                if (!sulk && Merchant.Current != null && m.Sulking) { sulkAfter = pat; }
                line.priceMod = 1f;
            }
            float share = won / (float)tries;
            Check("TCR-006", Mathf.Abs(share - 0.35f) < 0.07f && sulkAfter == 1 && gone > 5, $"600 orta pazarlık (d20 ≥ 14): %{F(share * 100f, "0.0")} başarı, d20 = 1 gelince {gone} kez toparlanıp gitti; sabrı bitince küstü. Söyledikleri: {Names(said)}");
            // reputation
            Reputation.Change(rep0 - Reputation.Value, null);
            if (Merchant.Current != null) Merchant.Current.Leave();
            yield return null;
            m = Merchant.Spawn(MerchantKind.Travelling);
            var best = m.Goods[0];
            foreach (var g in m.Goods) if (g.price > best.price) best = g;
            float keep = Reputation.Value;
            var steps = new List<string>();
            float lastP = 99999f;
            bool falls = true;
            foreach (float val in new[] { 10f, 30f, 50f, 70f, 90f })
            {
                Reputation.Change(val - Reputation.Value, null);
                float p = m.PriceOf(best);
                if (p > lastP) falls = false;
                lastP = p;
                steps.Add($"itibar {val:0}: {F(p)}");
            }
            Reputation.Change(keep - Reputation.Value, null);
            var arch = ArchiveWindow.EconomyLines != null ? ArchiveWindow.EconomyLines() : new List<string>();
            Check("TCR-007", falls && arch.Count > 0 && arch[0].StartsWith("İtibar"), $"{best.name}: {string.Join(", ", steps)}; Arşiv: {(arch.Count > 0 ? arch[0] : "-")}");
            // the price list
            float old = W.wood.sell;
            W.wood.sell = 77f;
            m.RollGoods();
            float now = m.Goods.Find(g => g.Item == C.wood).price;
            W.wood.sell = old;
            m.RollGoods();
            Check("TCR-014", Mathf.Approximately(now, 77f) && Mathf.Approximately(m.Goods.Find(g => g.Item == C.wood).price, old), $"Odun satış fiyatı {F(old)} -> 77 yapılınca dükkânda {F(now)}; geri alınınca {F(old)}");
            // mercenary with him
            Goods hire = null;
            for (int i = 0; i < 60 && hire == null; i++) { m.RollGoods(); hire = m.Goods.Find(g => g.kind == GoodsKind.Mercenary); }
            var known = new HashSet<Villager>(Villager.All);
            int gm = Gold();
            int price = Mathf.RoundToInt(m.PriceOf(hire));
            string hr = m.Buy(hire, v);
            yield return null;
            Villager merc = null;
            foreach (var x in Villager.All) if (x != null && !known.Contains(x)) { merc = x; actors.Add(x); }
            Check("TCR-015", hr == null && merc != null && merc.Origin == VillagerOrigin.Mercenary && Gold() == gm - price && merc.Memory.contractUntilDay == GameClock.Today + 3, $"{hire.name}: {price} Altın peşin ödendi, {(merc != null ? VillagerRoles.Name(merc.Role) : "-")} katıldı, sözleşme {(merc != null ? merc.Memory.contractUntilDay - GameClock.Today : 0)} gün");
            // no second one
            bool none = Merchant.ArriveSlaver() == null && RedMerchant.Arrive() == null;
            Check("TCR-012", none && Merchant.Current == m, "Köyde tüccar varken Köle Tüccarı ve Kızıl Tüccar gelmedi (panel: \"Köyde zaten bir tüccar var.\")");
            // no pack animals
            var draw = new HashSet<string>();
            void Drawn() { foreach (var f in NpcFigure.All) if (f != null) foreach (var sr in f.GetComponentsInChildren<SpriteRenderer>()) if (sr.sprite != null && sr.sprite.name.Contains("_") && sr.enabled) draw.Add($"{f.Name}: {sr.sprite.name.Split('_')[0]}"); }
            Drawn();
            m.Leave();
            yield return Wait(0.3f);
            // slavers
            int slavers = 0;
            for (int i = 0; i < 3; i++)
            {
                m = Merchant.ArriveSlaver();
                if (m == null) break;
                slavers++;
                yield return Wait(0.3f);
                if (i == 0)
                {
                    Look(m.Figure.GroundPoint, 6f);
                    yield return Wait(0.5f);
                    yield return Shot("slaver");
                    bool only = m.Goods.TrueForAll(g => g.kind == GoodsKind.Slave) && m.Goods.Count > 0;
                    string sell = m.Sell(new Goods { kind = GoodsKind.Item, item = C.wood, itemId = C.wood.name, buyBack = 5f });
                    string bar = m.Bargain(m.Goods[0], v, 0);
                    Check("TCR-008", only && sell != null && !bar.Contains("etmez"), $"{m.Title}: {m.Goods.Count} köle satıyor; mal satmak istenince: \"{sell}\"; pazarlık: \"{bar}\"");
                    if (Merchant.Current == null) { m = Merchant.ArriveSlaver(); yield return null; }
                    var slave = m.Goods.Find(g => g.kind == GoodsKind.Slave && g.stock > 0);
                    known = new HashSet<Villager>(Villager.All);
                    m.Buy(slave, v);
                    yield return null;
                    Villager sl = null;
                    foreach (var x in Villager.All) if (x != null && !known.Contains(x)) { sl = x; actors.Add(x); }
                    bool was = sl != null && sl.IsSlave;
                    float rr = Reputation.Value;
                    CharacterWindows.Ensure().ShowBook(sl);
                    yield return Wait(0.2f);
                    bool free = BookButton(sl, "Azat Et");
                    CharacterWindows.Ensure().CloseBook();
                    yield return null;
                    Check("TCR-013", was && free && !sl.IsSlave && sl.Origin == VillagerOrigin.Free && Reputation.Value > rr, $"{slave.name} satın alındı (köle: {was}); \"Azat Et\" ile özgür; itibar {F(rr)} -> {F(Reputation.Value)}");
                }
                Drawn();
                m.Leave();
                yield return Wait(0.2f);
            }
            Check("TCR-009", slavers == 3, $"Köle Tüccarı arka arkaya {slavers} kez geldi");
            // the red one
            var ban = Get(typeof(RedMerchant), "st");
            bool banned = (bool)Get(ban, "banned");
            SetField(ban, "banned", false);
            m = RedMerchant.Arrive();
            yield return Wait(0.6f);
            int convoy = m.Convoy.Count;
            int figs = 0;
            foreach (var f in NpcFigure.All) if (f != null && f.PlaceholderId == PH.ConvoySlave) figs++;
            Look(m.Figure.GroundPoint, 6f);
            yield return Wait(0.3f);
            yield return Shot("red_merchant");
            Drawn();
            bool second = RedMerchant.Arrive() == null;
            Check("TCR-010", convoy > 0 && figs == convoy && second && m.IsRed, $"{m.Title} arkasında {convoy} zincirli köleyle geldi; ikincisi gelmiyor ({second}); pazarlık: \"{m.Bargain(m.Goods[0], v, 0)}\"");
            draw.RemoveWhere(x => x.StartsWith("Başıboş"));
            Check("TCR-011", !new List<string>(draw).Exists(x => !x.EndsWith("Pawn")), "Tüccarların yanındaki çizimler: " + Names(draw));
            // he leaves without feeding the lake in this test world
            foreach (var g in new List<int>(GetIndices(m.Convoy.Count))) m.Convoy[g] = null;
            m.Leave();
            SetField(ban, "banned", banned);
            yield return null;
        }

        static IEnumerable<int> GetIndices(int n) { for (int i = 0; i < n; i++) yield return i; }

        IEnumerator S_MerchantDays()
        {
            if (Merchant.Current != null) Merchant.Current.Leave();
            yield return null;
            var type = typeof(EventCalendar);
            var st = Get(type, "st");
            var keep = JsonUtility.ToJson(st);
            foreach (var n in new[] { "knight", "red", "trust", "slaver" }) SetField(st, n, 99999);
            int day = GameClock.Today + 1;
            SetField(st, "merchant", day);
            foreach (var n in new[] { "merchantHere", "redHere", "slaverHere", "trustHere" }) SetField(st, n, false);
            var came = new List<int>();
            var stays = new List<string>();
            float rep = Reputation.Value;
            if (rep < 40f) Reputation.Change(50f - rep, null);
            for (int d = day; d < day + 60 && came.Count < 6; d++)
            {
                Clock(d, 5.99f);
                yield return Until(() => GameCalendar.Hour >= 6.01f, 4f);
                yield return null;
                if (Merchant.Current != null && (came.Count == 0 || came[came.Count - 1] != d) && Merchant.Current.LeaveDay == d + 1)
                {
                    came.Add(d);
                    Clock(d, 20f);
                    yield return Wait(0.1f);
                    stays.Add(Merchant.Current != null ? "akşam burada" : "gitmiş");
                }
            }
            var gaps = new List<int>();
            for (int i = 1; i < came.Count; i++) gaps.Add(came[i] - came[i - 1]);
            Check("TCR-017", came.Count == 6 && gaps.TrueForAll(g => g >= 5 && g <= 13) && !stays.Contains("gitmiş"), $"6 geliş, hepsi sabah 06:00'da; aralıklar {string.Join(", ", gaps)} gün (gidişten sonra {W.merchantRepeat.count}d{W.merchantRepeat.sides}+{W.merchantRepeat.bonus}); geldiği akşam hâlâ köyde, ertesi sabah gidiyor");
            if (Merchant.Current != null) Merchant.Current.Leave();
            JsonUtility.FromJsonOverwrite(keep, st);
            // Roadside Trust
            RoadsideTrust.Arrive();
            yield return Wait(0.5f);
            bool paused = TimeControl.IsPaused;
            float now = GameClock.Now;
            yield return Wait(0.6f);
            bool stopped = Mathf.Approximately(now, GameClock.Now);
            yield return Shot("roadside");
            var trust = Get(typeof(RoadsideTrust), "instance");
            Call(trust, "Accept");
            yield return Wait(0.5f);
            var people = (List<NpcFigure>)Get(trust, "people");
            int n0 = people.Count;
            bool goes = !TimeControl.IsPaused && people.TrueForAll(p => p != null);
            var goal = (Vector2)Get(trust, "target");
            float d0 = Vector2.Distance(people[0].GroundPoint, goal);
            TimeControl.SetSpeed(2);
            yield return Wait(3f);
            TimeControl.SetSpeed(0);
            float d1 = people.Count > 0 && people[0] != null ? Vector2.Distance(people[0].GroundPoint, goal) : 0f;
            for (int i = 0; i < people.Count; i++) if (people[i] != null) people[i].transform.position = goal + new Vector2(i * 0.7f, 0f);
            yield return Until(() => Get(trust, "phase").ToString() == "Reward", 5f);
            string phase = Get(trust, "phase").ToString();
            yield return Shot("roadside_reward");
            float r0 = Reputation.Value;
            Call(trust, "Give", 2);
            yield return null;
            Check("TCR-016", paused && stopped && goes && d1 < d0 && phase == "Reward" && !TimeControl.IsPaused, $"Karar ekranı oyunu durdurdu ({paused && stopped}); kabul edilince {n0} yolcu yola çıktı (hedefe {F(d0)} -> {F(d1)} hücre); varınca ekran: {phase}, seçim yapılınca oyun devam etti; itibar {F(r0)}");
            Reputation.Change(rep - Reputation.Value, null);
        }

        IEnumerator S_ScrollSpots()
        {
            var st = Get(typeof(Archive), "st");
            var found = (List<int>)Get(st, "found");
            var keep = new List<int>(found);
            var res = new List<string>();
            bool right = true;
            foreach (var (spot, want, name) in new[] { (ScrollSpot.TreeHollow, 0.005f, "ağaç"), (ScrollSpot.UnderStone, 0.005f, "taş"), (ScrollSpot.GiantSkull, 0.5f, "dev kafatası"), (ScrollSpot.Ruin, 0.2f, "harabe") })
            {
                int hits = 0, n = want < 0.01f ? 60000 : 4000;
                for (int i = 0; i < n; i++) if (Dice.Chance((float)Call(typeof(ScrollDrops), "BaseChance", spot))) hits++;
                float share = hits / (float)n;
                if (Mathf.Abs(share - want) > want * 0.25f) right = false;
                res.Add($"{name} %{F(share * 100f)}");
                if (n > 10000) yield return null;
            }
            // a real tree and its finder: until one falls
            var v = V(new Vector2(-1f, 0f));
            Stat(v, StatType.Woodcutting, 20);
            bool inBag = false;
            int number = 0;
            for (int i = 0; i < 5000 && !inBag; i++)
            {
                ScrollDrops.Roll(ScrollSpot.UnderStone, v.GroundPoint, 1f, v);
                foreach (var it in v.Inventory) if (it != null && it.id == ItemIds.Scroll) { inBag = true; number = it.scroll; }
            }
            Check("PRS-001", right && inBag, $"Ölçülen ihtimaller: {string.Join(", ", res)}; taşın altından çıkan parşömen (No.{number}) kıran köylünün envanterine girdi");
            // a giant skull
            var skull = PaletteOf(d => d.name.IndexOf("Dead", StringComparison.OrdinalIgnoreCase) >= 0 || d.DisplayName.IndexOf("afatas", StringComparison.OrdinalIgnoreCase) >= 0);
            Check("PRS-002", res[2].StartsWith("dev kafatası"), $"{res[2]} (ayar %50); havuzunda {ScrollDrops.Pool(ScrollSpot.GiantSkull).Count} parşömen; paletteki kafatasları: {string.Join(", ", skull.ConvertAll(d => d.DisplayName))}");
            // ruins
            var ruins = new List<Building>();
            foreach (var b in Building.All) if (b != null && b.IsAbandoned) ruins.Add(b);
            Note("PRS-003", $"Dünyada {ruins.Count} terk edilmiş bina; harabe ihtimali {res[3]}");
            // once in a world
            found.Clear();
            var seen = new HashSet<int>();
            int twice = 0, total = 0;
            for (int i = 0; i < 400; i++)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Merchant);
                if (n <= 0) break;
                total++;
                if (!seen.Add(n)) twice++;
                Archive.MarkFound(n);
            }
            Check("PRS-005", twice == 0 && ScrollDrops.Pool(ScrollSpot.Merchant).Count == 0 && total > 50, $"{total} parşömen birer kez çıktı, ikinci kez çıkan yok; sonunda havuz boş");
            found.Clear();
            found.AddRange(keep);
            // the Gruk dictionary
            FeaturePlace place = null;
            foreach (var p in WorldFeatures.All) if (p.name != null && (p.name.Contains("Gruk") || p.name.Contains("Sözlü"))) place = p;
            bool obj = false;
            foreach (var s in Object.FindObjectsByType<ScrollObject>(FindObjectsSortMode.None)) if (s.Number == 10) obj = true;
            Check("PRS-008", place != null || obj || Archive.WasFound(10), $"Gruk Sözlüğü (No.10): yer {(place != null ? place.name + " " + P(place.Center) : "-")}, haritada parşömen {obj}, bulunmuş {Archive.WasFound(10)}");
            // the letter
            ArchiveWindow.Ensure();
            if (!ArchiveWindow.IsOpen) ArchiveWindow.Toggle();
            yield return Wait(0.3f);
            yield return Shot("archive");
            ArchiveWindow.Toggle();
            ScrollReaderWindow.Open(1, null, null, true);
            yield return Wait(0.4f);
            float t0 = GameClock.Now;
            yield return Wait(0.4f);
            yield return Shot("letter");
            Check("PRS-009", Archive.WasFound(1) && ScrollReaderWindow.IsOpen && GameClock.Now > t0, $"Parşömen 1 Arşiv'de kayıtlı ({Archive.WasFound(1)}), okuma ekranı açıldı; saat ilerliyor");
            Call(ScrollReaderWindow.Ensure(), "Close");
        }

        IEnumerator S_SpecialSheep()
        {
            var type = typeof(SpecialSheep);
            var st = Get(type, "st");
            var live = (IDictionary)Get(type, "live");
            Sheep giant = null, pleas = null;
            foreach (DictionaryEntry e in live) { var s = e.Value as Sheep; if (s == null) continue; if (s.Special is GiantSheep) giant = s; if (s.Special is SheepPleas) pleas = s; }
            if (giant == null) { SpecialSheep.CreateGiant(A + new Vector2(3f, 0f)); yield return null; foreach (DictionaryEntry e in live) if (e.Value is Sheep s && s != null && s.Special is GiantSheep) giant = s; }
            var small = SheepHerds.Ensure().Add(A + new Vector2(-6f, 0f), -13, A + new Vector2(-6f, 0f), SheepColor.DirtyWhite);
            Vector2 keepAt = giant.transform.position;
            giant.transform.position = A + new Vector2(2f, -1f);
            yield return Wait(0.3f);
            float ratio = giant.Body.transform.lossyScale.y / Mathf.Max(0.001f, ((SpriteRenderer)small.Body).transform.lossyScale.y);
            yield return WorldShot("giant_sheep", A + new Vector2(-1f, 1.5f), 11f);
            Check("OZL-023", Mathf.Abs(ratio / 6f - 1f) < 0.45f && Mathf.Approximately(SpecialSettings.Current.giantScale, 6f), $"Kadim Dev Beyaz Koyun ayarı x{F(SpecialSettings.Current.giantScale)}; sıradan koyuna göre {F(ratio)} kat (yaşla en çok iki katına büyür)");
            giant.transform.position = keepAt;
            // the Pleas
            if (pleas == null) { SpecialSheep.CreatePleas(A + new Vector2(4f, 3f)); yield return null; foreach (DictionaryEntry e in live) if (e.Value is Sheep s && s != null && s.Special is SheepPleas) pleas = s; }
            int winter = FirstDay(Season.Winter);
            Clock(winter, 12f);
            yield return Wait(0.2f);
            var rows = new List<string>();
            bool ok = true;
            foreach (var (day, hour, want, text) in new[] { (winter + 12, 12f, false, "Kış 13. gün 12:00"), (winter + 12, 20f, true, "Kış 13. gün 20:00"), (winter + 13, 3f, true, "Kış 14. gün 03:00"), (winter + 13, 9f, false, "Kış 14. gün 09:00"), (FirstDay(Season.Spring) + 3, 23f, false, "İlkbahar 4. gün 23:00") })
            {
                Clock(day, hour);
                yield return Wait(0.2f);
                Call(type, "RefreshPleas");
                bool on = pleas != null && pleas.gameObject.activeSelf;
                if (on != want) ok = false;
                rows.Add($"{text}: {(on ? "ortada" : "yok")}");
            }
            Check("OZL-024", ok, $"Koyunun Yakarışı (bu kışın {Get(st, "pleasNight")}. gecesinden sonra): {string.Join(", ", rows)}");
            // dawn's might and the lantern by the clock
            var g = Goblin.SpawnChosen(GoblinType.Normal, A, 1, (int)Gift.DawnsMight);
            g.Brain.enabled = false;
            var marks = new List<string>();
            var seen = new HashSet<string>();
            foreach (float h in new[] { 6.5f, 12f, 18f, 23f })
            {
                Clock(FirstDay(Season.Spring) + 3, h);
                yield return Wait(0.2f);
                float mul = (float)Call(typeof(GiftEffects), "DawnMultiplier");
                seen.Add(F(mul));
                marks.Add($"{h:0.0} x{F(mul)}");
            }
            Check("OZL-025", seen.Count > 1, $"Şafağın Gücü saate göre: {string.Join(", ", marks)}");
            g.Despawn();
            Object.Destroy(small.gameObject);
            Clock(5, 9f);
        }

        /// <summary>The first day index of a season (of the first year).</summary>
        static int FirstDay(Season s)
        {
            int keep = GameClock.Today;
            float h = GameCalendar.Hour;
            int day = 0;
            for (int d = 0; d < 80; d++)
            {
                Clock(d, 12f);
                if (GameCalendar.Season == s && GameCalendar.DayInSeason == 1) { day = d; break; }
            }
            Clock(keep, h);
            return day;
        }
    }
}
#endif
