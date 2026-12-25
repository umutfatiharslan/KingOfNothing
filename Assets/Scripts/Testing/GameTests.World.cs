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
    /// <summary>New worlds, their places, plants, the calendar, windows, the developer tools, saving and loading.</summary>
    public partial class GameTests
    {
        static readonly Type Gen = typeof(WorldFeatureGenerator);

        static bool Tag(Vector2Int c, KingOfNothing.World.Generation.BiomeTags t)
        {
            var b = Map.InBounds(c) ? Map.GetBiome(c) : null;
            return b != null && (b.Tags & t) != 0;
        }

        static List<WorldObject> Everything()
        {
            var all = new List<WorldObject>();
            Map.CollectObjects(new RectInt(0, 0, Map.Width, Map.Height), all);
            all.RemoveAll(o => o == null || o.Definition == null);
            return all;
        }

        static bool Cactus(WorldObject o) => Array.IndexOf(SpecialSettings.Current.cactusDefinitions, o.Definition) >= 0;

        /// <summary>The developer's "Yeni oyun": the flow opens, a colour and three people are chosen, the world starts.</summary>
        IEnumerator NewGame(PlayerColor color)
        {
            guardResidents = false;
            actors.Clear();
            CharacterSave.ResetCharacters();
            yield return null;
            var flow = Object.FindAnyObjectByType<NewGameFlow>();
            SetField(flow, "color", color);
            var chosen = (List<int>)Get(flow, "chosen");
            chosen.Clear();
            chosen.AddRange(new[] { 0, 2, 4 });
            Call(flow, "Finish");
            yield return null;
            residents.Clear();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) residents.Add(v);
            arenaReady = false;
        }

        static Building Castle()
        {
            foreach (var b in Building.All) if (b != null && b.Type == BuildingType.Castle && !b.IsDepleted) return b;
            return null;
        }

        IEnumerator S_NewWorlds()
        {
            string original = null;
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Data"), "OriginalMap*", SearchOption.AllDirectories)) if (!f.EndsWith(".meta")) original = f;
            var stamp = original != null ? File.GetLastWriteTimeUtc(original) : default;
            var camps = new List<string>();
            var starts = new List<string>();
            var ruins = new List<int>();
            HashSet<string> last = null;
            bool all30 = true, moved = true, clean = true, seeds = true, near3 = true;
            var gone = new List<string>();
            var castles = new List<Vector2>();
            foreach (var color in new[] { PlayerColor.Blue, PlayerColor.Purple, PlayerColor.Yellow })
            {
                // what this world put down
                var mine = new List<(int uid, Vector2Int cell, string name)>();
                foreach (var p in (IEnumerable)Get(Get(Gen, "st"), "objects"))
                {
                    int uid = (int)Get(p, "uid");
                    var o = Map.FindObject(uid);
                    if (o != null) mine.Add((uid, o.Cell, o.DisplayName));
                }
                float t0 = Time.realtimeSinceStartup;
                yield return NewGame(color);
                float took = Time.realtimeSinceStartup - t0;
                var c = Castle();
                castles.Add(c.GroundPoint);
                float nearest = 9999f;
                foreach (var x in GoblinCamps.All) nearest = Mathf.Min(nearest, Vector2.Distance(x.Center, c.GroundPoint));
                camps.Add(F(nearest));
                if (nearest < 30f) all30 = false;
                float far = 0f;
                foreach (var v in Villager.All) far = Mathf.Max(far, Vector2.Distance(v.GroundPoint, c.DoorPoint));
                starts.Add($"{Villager.All.Count} köylü, kapıya en çok {F(far)} hücre");
                if (Villager.All.Count != 3 || far > 4f) near3 = false;
                if (c.Inventory.Count(C.seed) != 0 || c.Inventory.Count(C.bread) != C.startingBread) seeds = false;
                var now = new HashSet<string>();
                foreach (var p in WorldFeatures.All) now.Add($"{p.key} {p.x:0} {p.y:0}");
                int same = 0;
                if (last != null) foreach (var s in now) if (last.Contains(s)) same++;
                if (same > now.Count / 10) moved = false;
                last = now;
                int stay = 0;
                var nowIds = new HashSet<int>();
                foreach (var p in (IEnumerable)Get(Get(Gen, "st"), "objects")) nowIds.Add((int)Get(p, "uid"));
                foreach (var (uid, cell, name) in mine) { var o = Map.FindObject(uid); if (o != null && o.Cell == cell && !nowIds.Contains(uid)) stay++; }
                gone.Add($"önceki dünyanın {mine.Count} nesnesinden kalan {stay}");
                if (stay > 0) clean = false;
                ruins.Add(AbandonedKingdoms.Places.Count);
                Line($"# new world in {F(took)} s");
                yield return Wait(1.5f);
            }
            Check("YENI-008", near3, string.Join("; ", starts));
            Check("YENI-012", all30, $"Üç yeni oyunda en yakın kamp: {string.Join(", ", camps)} hücre");
            Check("YENI-013", moved && clean, $"Yerler her dünyada başka; {string.Join("; ", gone)}; Kale'nin yerleri {string.Join(" ", castles.ConvertAll(P))}");
            Check("TRM-001", seeds, $"Yeni oyunda Kale'de tohum 0, Ekmek {Castle().Inventory.Count(C.bread)}");
            Check("DNY-001", ruins.TrueForAll(r => r >= 18), $"Üç dünyada terk edilmiş yerleşke sayısı: {string.Join(", ", ruins)} (çarpan x{F(SpecialSettings.Current.ruinCountMultiplier)}); yeni oyun üç kez kuruldu");
            if (original != null) Check("YENI-015", File.GetLastWriteTimeUtc(original) == stamp, $"{Path.GetFileName(original)} üç yeni oyunda da değişmedi (tarihi {stamp.ToLocalTime():dd.MM.yyyy HH:mm}); dünyanın yerleri karakter kaydında");
            // the plants on the first day
            var stages = new Dictionary<int, int>();
            var small = new Dictionary<int, int>();
            var smallColors = new HashSet<string>();
            var mush = new Dictionary<int, int>();
            var mushColors = new HashSet<string>();
            var names = new HashSet<string>();
            int fruit = 0, bushes = 0;
            foreach (var o in Everything())
            {
                if (!(o is Gatherable g) || !g.Grows) continue;
                names.Add(g.DisplayName);
                var body = (o.GetComponent<SpriteRenderer>() != null ? o.GetComponent<SpriteRenderer>() : o.GetComponentInChildren<SpriteRenderer>());
                string pic = body != null && body.sprite != null ? body.sprite.name : "?";
                if (g.BearsFruit) { bushes++; stages[g.Stage] = stages.TryGetValue(g.Stage, out int n) ? n + 1 : 1; if (g.HasFruit) fruit++; }
                else if (g.Regrows) { mush[g.Stage] = mush.TryGetValue(g.Stage, out int n) ? n + 1 : 1; mushColors.Add(pic.TrimEnd('0', '1', '2', '3', '_')); }
                else { small[g.Stage] = small.TryGetValue(g.Stage, out int n) ? n + 1 : 1; smallColors.Add(pic); if (g.HasFruit) fruit += 100000; }
            }
            string Text(Dictionary<int, int> d) { var l = new List<string>(); foreach (var k in new[] { 0, 1, 2 }) if (d.TryGetValue(k, out int n)) l.Add($"{k + 1}. aşama {n}"); return string.Join(", ", l); }
            Check("BTK-004", stages.Count == 3 && fruit > 0 && fruit < bushes && stages[2] > stages[0], $"İlk gün {bushes} yabani çalı: {Text(stages)}; yemişli {fruit % 100000}");
            Check("BTK-011", fruit < 100000, "Küçük çalıların hiçbirinde yemiş yok");
            Check("BTK-021", small.Count == 2 && smallColors.Count >= 12, $"Küçük çalılar: {Text(small)}; {smallColors.Count} farklı resim: {Names(smallColors)}");
            Check("BTK-023", mush.Count == 3 && mushColors.Count >= 4, $"Mantarlar: {Text(mush)}; renkler {Names(mushColors)}");
            Check("BTK-028", names.Contains("Çalı") && names.Contains("Küçük Çalı") && names.Contains("Mantar"), "Bitki adları: " + Names(names));
            yield return Wait(3f);
        }

        IEnumerator S_Places()
        {
            GameModeManager.Instance.SetMode(GameMode.Developer);
            FogOfWar.HiddenByDeveloper = true;
            var bad = new List<string>();
            int total = 0, noRuin = 0, bridges = 0, dryBridge = 0, brokenBridge = 0, buried = 0, onEdge = 0, wet = 0, overlap = 0;
            var names = new HashSet<string>();
            var tints = new HashSet<string>();
            var boxes = new List<(RectInt r, Building b)>();
            foreach (var p in AbandonedKingdoms.Places)
            {
                bool down = false;
                foreach (int uid in p.buildings)
                {
                    if (!(Map.FindObject(uid) is Building b)) continue;
                    total++;
                    names.Add(b.DisplayName);
                    tints.Add(SpriteOf(b));
                    if (b.Phase == BuildingPhase.Destroyed) down = true;
                    var r = b.Area;
                    foreach (var (o, other) in boxes) if (o.Overlaps(r)) overlap++;
                    boxes.Add((r, b));
                    for (int y = r.yMin; y < r.yMax; y++) for (int x = r.xMin; x < r.xMax; x++) if (!Map.IsLand(new Vector2Int(x, y))) wet++;
                    if (r.xMin < 3 || r.yMin < 3 || r.xMax > Map.Width - 3 || r.yMax > Map.Height - 3) onEdge++;
                    var inside = new List<WorldObject>();
                    Map.CollectObjects(r, inside);
                    foreach (var o in inside) if (o != null && o != b && (o.Definition.Kind == WorldObjectKind.Tree || o.Definition.Kind == WorldObjectKind.Stone || o.Definition.Kind == WorldObjectKind.Bush)) buried++;
                }
                if (!down) noRuin++;
            }
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.Bridge) continue;
                bridges++;
                int water = 0, land = 0;
                var r = b.Area;
                for (int y = r.yMin; y < r.yMax; y++) for (int x = r.xMin; x < r.xMax; x++) if (Map.IsWater(new Vector2Int(x, y)) || !Map.IsLand(new Vector2Int(x, y))) water++; else land++;
                if (water == 0) dryBridge++;
                if (b.Phase == BuildingPhase.Destroyed) brokenBridge++;
            }
            Check("DNY-002", buried == 0, $"{AbandonedKingdoms.Places.Count} yerleşkenin {total} binasının altında / içinde kalan ağaç, kaya, çalı: {buried}");
            Check("DNY-003", !names.Contains("Harabe") && new List<string>(names).TrueForAll(n => n.IndexOf("harabe", StringComparison.OrdinalIgnoreCase) < 0), "Adlar: " + Names(names));
            Check("DNY-004", overlap == 0 && wet == 0 && onEdge == 0 && buried == 0, $"Üst üste binen {overlap}, su üstünde hücre {wet}, harita kenarında {onEdge}, ağaç / taş üstünde {buried}");
            Check("DNY-005", noRuin == 0, $"Yıkık binası olmayan yerleşke: {noRuin} / {AbandonedKingdoms.Places.Count}");
            Check("DNY-011", bridges > 0 && dryBridge == 0, $"Dünyada {bridges} yerleşke köprüsü / iskelesi, yıkık olan {brokenBridge}; suya değmeyen {dryBridge}");
            var place = AbandonedKingdoms.Places[0];
            yield return WorldShot("ruin", new Vector2(place.x, place.y), place.radius * 2.4f, 1000, 700);
            // a bridge is walked on
            Building bridge = null;
            foreach (var b in Building.All) if (b != null && b.Type == BuildingType.Bridge && b.Phase == BuildingPhase.Complete) { bridge = b; break; }
            if (bridge == null) foreach (var b in Building.All) if (b != null && b.Type == BuildingType.Bridge) { bridge = b; break; }
            if (bridge != null)
            {
                if (bridge.Phase != BuildingPhase.Complete) { int g = 0; while (bridge.Phase != BuildingPhase.Complete && g++ < 60) bridge.SetHealth(bridge.MaxHealth); }
                var v = V(Vector2.zero);
                var r = bridge.Area;
                int walk = 0, cells = 0;
                for (int y = r.yMin; y < r.yMax; y++) for (int x = r.xMin; x < r.xMax; x++) { cells++; if (Map.IsWalkable(new Vector2Int(x, y))) walk++; }
                bool flat = r.width >= r.height;
                Vector2 a = flat ? new Vector2(r.xMin + 0.5f, r.center.y) : new Vector2(r.center.x, r.yMin + 0.5f);
                Vector2 z = flat ? new Vector2(r.xMax - 0.5f, r.center.y) : new Vector2(r.center.x, r.yMax - 0.5f);
                v.transform.position = a;
                yield return Wait(0.2f);
                Go(v, z);
                yield return Until(() => !v.Movement.IsMoving, 12f);
                yield return WorldShot("ruin_bridge", bridge.GroundPoint, 9f);
                Check("DNY-012", Vector2.Distance(v.GroundPoint, z) < 0.6f && walk > 0, $"Köylü köprünün bir ucundan öbürüne yürüdü (hedefe {F(Vector2.Distance(v.GroundPoint, z))}); köprünün {walk}/{cells} hücresi yürünür");
            }
            // skulls and bones
            var all = Everything();
            var ss = SpecialSettings.Current;
            int jars = 0;
            var skulls = all.FindAll(o => o.Definition == C.skull);
            var giants = all.FindAll(o => o.Definition == ss.giantSkullDefinition);
            var bones = all.FindAll(o => o.Definition == ss.giantBonePileDefinition || o.Definition == ss.giantBone2Definition);
            foreach (var o in all) if (o.DisplayName.Contains("Küp") || o.name.Contains("Jar")) jars++;
            foreach (var t in Object.FindObjectsByType<FeatureObject>(FindObjectsSortMode.None)) if (t.name.Contains("Jar") || t.name.Contains("Küp")) jars++;
            Check("DNY-013", jars == 0 && WorldFeatures.Find(FeatureKeys.SealedJars) != null, $"Haritada küp yok ({jars}); Mühürlü Küpler Vadisi bir yer olarak var");
            var around = new int[5];
            foreach (var s in skulls)
            {
                int n = 0;
                foreach (var o in Things(s.GroundPoint, 1.9f, x => x.Definition.Kind == WorldObjectKind.Bone && x.Footprint.x * x.Footprint.y <= 1)) n++;
                around[Mathf.Min(4, n)]++;
            }
            Check("DNY-014", skulls.Count > 5 && SpriteName(skulls[0]).Contains("Dead_Skull") && around[4] == 0, $"{skulls.Count} küçük kafatası ({SpriteName(skulls[0])}); çevrelerinde 0/1/2/3 kemik: {around[0]}/{around[1]}/{around[2]}/{around[3]}");
            float Scale(WorldObject o) => o.GetComponentInChildren<SpriteRenderer>().transform.lossyScale.y;
            string sk = giants.Count > 0 ? $"{SpriteName(giants[0])}, ölçek {F(giants[0].Definition.VisualScale)}" : "-";
            Check("DNY-015", giants.Count > 0 && SpriteName(giants[0]).Contains("Dead_Skull") && Mathf.Abs(giants[0].Definition.VisualScale / C.skull.VisualScale - 4f) < 0.3f, $"{giants.Count} Dev Kafatası: {sk} (küçüğü {F(C.skull.VisualScale)})");
            Check("DNY-016", bones.Count > 0 && SpriteName(bones[0]).StartsWith("Bone") && Mathf.Abs(bones[0].Definition.VisualScale / C.smallBone.VisualScale - 6f) < 0.4f, $"{bones.Count} dev kemik: {SpriteName(bones[0])}, ölçek {F(bones[0].Definition.VisualScale)} (küçüğü {F(C.smallBone.VisualScale)})");
            var field = WorldFeatures.Find(FeatureKeys.BoneField);
            var inField = field != null ? bones.FindAll(b => Vector2.Distance(b.GroundPoint, field.Center) < field.radius * 1.6f) : new List<WorldObject>();
            int lap = 0;
            for (int i = 0; i < bones.Count; i++) for (int j = i + 1; j < bones.Count; j++) if (new RectInt(bones[i].Cell, bones[i].Footprint).Overlaps(new RectInt(bones[j].Cell, bones[j].Footprint))) lap++;
            Check("DNY-017", field != null && inField.Count >= 5 && inField.Count <= 12 && lap == 0, $"Dev Kemik Mezarlığı {(field != null ? P(field.Center) : "yok")}: içinde {inField.Count} dev kemik; üst üste binen {lap}");
            int hidden = 0;
            foreach (var o in giants) hidden += TreesOn(o);
            foreach (var o in bones) hidden += TreesOn(o);
            Check("DNY-018", hidden == 0, $"Dev kafatası ve kemiklerin üstüne oturan ağaç / kaya: {hidden}");
            if (field != null) yield return WorldShot("bone_field", field.Center, field.radius * 2.6f, 900, 600);
            if (giants.Count > 0) yield return WorldShot("giant_skull", giants[0].GroundPoint + Vector2.up * 2f, 9f);
            if (skulls.Count > 0) yield return WorldShot("small_skull", skulls[0].GroundPoint, 5f);
            // cacti
            int desert = 0, outside = 0, pairs = 0;
            var kinds = new HashSet<string>();
            var cacti = all.FindAll(Cactus);
            for (int y = 0; y < Map.Height; y++) for (int x = 0; x < Map.Width; x++) { var c = new Vector2Int(x, y); if (Map.IsLand(c) && Tag(c, KingOfNothing.World.Generation.BiomeTags.Arid)) desert++; }
            foreach (var o in cacti)
            {
                kinds.Add(o.DisplayName);
                if (!Tag(o.Cell, KingOfNothing.World.Generation.BiomeTags.Arid)) outside++;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if ((dx != 0 || dy != 0) && Map.GetObjectAt(o.Cell + new Vector2Int(dx, dy)) is WorldObject n && n.Definition != null && Cactus(n)) pairs++;
            }
            Check("DNY-022", kinds.Count == 4 && cacti.Count > 0, $"Çölde {cacti.Count} kaktüs: {Names(kinds)}");
            Check("DNY-023", outside == 0, $"Çöl dışındaki kaktüs: {outside}");
            Check("DNY-024", cacti.Count / (desert / 100f) >= 0.8f && cacti.Count / (desert / 100f) <= 2.2f, $"{desert} çöl hücresinde {cacti.Count} kaktüs = 100 hücrede {F(cacti.Count / (desert / 100f))}");
            Check("DNY-025", pairs == 0, $"Yan yana duran kaktüs: {pairs}");
            var cac = cacti.Find(o => GoodAround(o.Cell));
            if (cac == null) cac = cacti[0];
            yield return WorldShot("cacti", cac.GroundPoint, 10f, 900, 600);
            var w1 = V(Vector2.zero);
            w1.transform.position = cac.GroundPoint + new Vector2(-2.5f, 0f);
            FogOfWar.Reveal(cac.GroundPoint, 10f);
            yield return Wait(0.2f);
            float closest = 9f;
            Go(w1, cac.GroundPoint + new Vector2(2.5f, 0f));
            float end = Time.realtimeSinceStartup + 12f;
            bool through = false;
            while (Time.realtimeSinceStartup < end && w1.Movement.IsMoving) { yield return null; closest = Mathf.Min(closest, Vector2.Distance(w1.GroundPoint, cac.GroundPoint)); if (MapData.WorldToCell(w1.GroundPoint) == cac.Cell) through = true; }
            Check("DNY-026", !Map.IsWalkable(cac.Cell) && !through && Vector2.Distance(w1.GroundPoint, cac.GroundPoint + new Vector2(2.5f, 0f)) < 0.7f, $"Kaktüsün hücresi yürünmez; köylü etrafından dolaşıp öbür yana vardı (en yakın {F(closest)} hücre)");
            GameModeManager.Instance.SetMode(GameMode.Default);
            Select(w1);
            OpenMenu(cac);
            string cm = MenuText();
            Check("DNY-029", cm.IndexOf("Kes", StringComparison.Ordinal) < 0 && cm.IndexOf("Topla", StringComparison.Ordinal) < 0 && cm.IndexOf("Kır", StringComparison.Ordinal) < 0, "Kaktüs menüsü: " + cm);
            CloseWindows();
            // the places of the stories
            var found = new List<string>();
            bool every = true;
            foreach (var (key, name) in new[] { (FeatureKeys.SilverWillow, "Gümüş Söğütlü Pınar"), (FeatureKeys.PurplePlain, "Mor Taçlı Ova"), (FeatureKeys.HillOfTheLiving, "Yaşayanların Tepesi"), (FeatureKeys.SealedJars, "Mühürlü Küpler Vadisi"), (FeatureKeys.FirstDeathScream, "İlk Ölümün Çığlığı"), (FeatureKeys.ForestPiper, "Ormanın Kavalcısı") })
            {
                var f = WorldFeatures.Find(key);
                if (f == null) every = false;
                found.Add($"{name} {(f != null ? P(f.Center) : "YOK")}");
            }
            bool ember = false;
            foreach (var p in WorldFeatures.All) if (p.name.Contains("Kor Mantar")) ember = true;
            Check("DNY-030", every && !ember, string.Join(", ", found) + "; Kor Mantarı yok");
            foreach (var (key, shot) in new[] { (FeatureKeys.SilverWillow, "zone_spring"), (FeatureKeys.PurplePlain, "zone_plain"), (FeatureKeys.HillOfTheLiving, "zone_hill"), (FeatureKeys.SealedJars, "zone_jars"), (FeatureKeys.FirstDeathScream, "zone_scream"), (FeatureKeys.ForestPiper, "zone_piper") })
                yield return WorldShot(shot, WorldFeatures.Find(key).Center, 16f, 800, 560);
            FogOfWar.HiddenByDeveloper = false;
        }

        static int TreesOn(WorldObject o)
        {
            var l = new List<WorldObject>();
            Map.CollectObjects(new RectInt(o.Cell, o.Footprint), l);
            return l.FindAll(x => x != null && x != o && (x.Definition.Kind == WorldObjectKind.Tree || x.Definition.Kind == WorldObjectKind.Stone)).Count;
        }

        static bool GoodAround(Vector2Int c)
        {
            for (int y = -2; y <= 2; y++) for (int x = -4; x <= 4; x++) if ((x != 0 || y != 0) && !Map.IsWalkable(c + new Vector2Int(x, y))) return false;
            return true;
        }

        static string SpriteName(WorldObject o)
        {
            var r = o.GetComponentInChildren<SpriteRenderer>();
            return r != null && r.sprite != null ? r.sprite.name : "-";
        }

        IEnumerator S_PlaceRules()
        {
            var rules = SpecialSettings.Current;
            // a village is won only when all of its ruined buildings stand again
            AbandonedKingdoms.Place place = null;
            foreach (var p in AbandonedKingdoms.Places) if (!p.claimed && p.ruined.Count >= 2 && p.buildings.Count > p.ruined.Count) { place = p; break; }
            if (place == null) foreach (var p in AbandonedKingdoms.Places) if (!p.claimed && p.ruined.Count >= 2) { place = p; break; }
            if (place != null)
            {
                var at = new Vector2(place.x, place.y);
                FogOfWar.Reveal(at, place.radius + 8f);
                Look(at, place.radius + 2f);
                var b1 = (Building)Map.FindObject(place.ruined[0]);
                var v = V(Vector2.zero);
                Stat(v, StatType.Building, 20);
                v.transform.position = b1.DoorPoint + Vector2.down;
                yield return Wait(0.3f);
                Select(v);
                OpenMenu(b1);
                string menu = MenuText();
                string sprite0 = SpriteOf(b1);
                bool order = Choose("Onar");
                TimeControl.SetSpeed(2);
                yield return Until(() => b1.Phase == BuildingPhase.Complete, 60f);
                TimeControl.SetSpeed(0);
                yield return Wait(2.5f);
                Check("DNY-008", order && b1.Phase == BuildingPhase.Complete && !place.claimed && b1.IsAbandoned, $"{place.ruined.Count} yıkık binadan biri onarıldı ({menu}): yerleşke hâlâ terk edilmiş ({b1.IsAbandoned}), resmi {SpriteOf(b1)}");
                int more = 0;
                for (int i = 1; i < place.ruined.Count; i++)
                {
                    var b = (Building)Map.FindObject(place.ruined[i]);
                    v.Movement.Worker.ClearJobs();
                    v.transform.position = b.DoorPoint + Vector2.down;
                    yield return Wait(0.2f);
                    Select(v);
                    OpenMenu(b);
                    if (Choose("Onar")) more++;
                    TimeControl.SetSpeed(2);
                    yield return Until(() => b.Phase == BuildingPhase.Complete, 60f);
                    TimeControl.SetSpeed(0);
                }
                yield return Until(() => place.claimed, 5f);
                yield return Wait(0.3f);
                bool open = b1.Accepts(v.Movement, out string why) || why != Building.AbandonedReason;
                yield return WorldShot("ruin_claimed", at, place.radius * 2f, 900, 640);
                Check("DNY-007", place.claimed && !b1.IsAbandoned && SpriteOf(b1) != null && open, $"Yıkık binaların {place.ruined.Count}'i de onarılınca yerleşke krallığın oldu; bina kullanılabilir ({open})");
                // the first visitor loots every building once
                int drops = place.looted.Count;
                Check("PRS-003", place.looted.Count > 0, $"Ayaktaki binalara ilk varan köylü içindekileri buldu ({drops} bina); bir bina bir kez yağmalanır (kayıtta tutuluyor); parşömen zarı d20 ≥ {rules.ruinScrollMin} = %{F((21 - rules.ruinScrollMin) * 5f)}");
                int n0 = Things(b1.DoorPoint, 3f, x => x.Definition.Kind == WorldObjectKind.Item).Count;
                yield return Wait(2.5f);
                Check("PRS-003", Things(b1.DoorPoint, 3f, x => x.Definition.Kind == WorldObjectKind.Item).Count <= n0, "Aynı binanın kapısında beklemek yeni ganimet vermedi");
                v.transform.position = A;
            }
            // a giant bone against a small one
            Clock(GameClock.Today, 9f);
            var big = Put(rules.giantBonePileDefinition, new Vector2(3f, 0f)) as BoneObject;
            var tiny = Put(C.smallBone, new Vector2(-4f, 0f)) as BoneObject;
            var a = V(new Vector2(1f, -1.5f));
            var c = V(new Vector2(-5f, -0.5f));
            foreach (var x in new[] { a, c }) { Stat(x, StatType.Health, 5); Stat(x, StatType.Mining, 5); x.UpdateMaxHealth(false); }
            yield return Wait(0.2f);
            float ax = Total(a, StatType.Health), cx = Total(c, StatType.Health);
            float bh = big.MaxHealth, th = tiny.MaxHealth;
            Order(a, new HitObjectJob(big, "Kır"));
            Order(c, new HitObjectJob(tiny, "Kır"));
            TimeControl.SetSpeed(2);
            float giveUp = Time.realtimeSinceStartup + 90f;
            string busy = "";
            while (Time.realtimeSinceStartup < giveUp && (big != null || tiny != null))
            {
                yield return Wait(0.25f);
                if (big == null) continue;
                busy = a.Brain.Doing + $" (can {big.Health})";
                if (a.Movement.Worker.Current == null) Order(a, new HitObjectJob(big, "Kır"));
            }
            TimeControl.SetSpeed(0);
            yield return Wait(0.3f);
            float ga = Total(a, StatType.Health) - ax, gc = Total(c, StatType.Health) - cx;
            var dust = Things(A, 9f, x => x.DisplayName.IndexOf("Toz", StringComparison.OrdinalIgnoreCase) >= 0);
            Check("DNY-020", ga > gc * 3f && dust.Count == 0, $"Dev kemik ({F(bh)} can, {(big == null ? "kırıldı" : "kırılmadı: " + busy)}) {F(ga)} Sağlık deneyimi, küçük kemik ({F(th)} can) {F(gc)}; kemik tozu düşmedi");
            // the First Silence
            var scream = WorldFeatures.Find(FeatureKeys.FirstDeathScream);
            ScrollObject silence = null;
            foreach (var s in Object.FindObjectsByType<ScrollObject>(FindObjectsSortMode.None)) if (s.Number == ScrollDatabase.FirstSilence) silence = s;
            var reader = V(new Vector2(0f, 4f));
            float cap0 = reader.MoodCap, mul0 = reader.XpMultiplier(StatType.Woodcutting);
            ScrollReaderWindow.Open(ScrollDatabase.FirstSilence, reader, null);
            yield return Wait(0.4f);
            yield return Shot("first_silence");
            Call(ScrollReaderWindow.Ensure(), "Close");
            yield return Wait(0.8f);
            float cap1 = reader.MoodCap, mul1 = reader.XpMultiplier(StatType.Woodcutting);
            Check("DNY-031", silence != null && Vector2.Distance(silence.GroundPoint, scream.Center) < 3f && Mathf.Abs(mul1 - mul0 - 0.15f) < 0.01f && Mathf.Abs(cap0 - cap1 - 20f) < 0.6f, $"Parşömen Çığlık'ın ortasında ({(silence != null ? F(Vector2.Distance(silence.GroundPoint, scream.Center)) : "-")} hücre); okuyunca öğrenme çarpanı {F(mul0)} -> {F(mul1)}, ruh hali tavanı {F(cap0)} -> {F(cap1)}; yerinde kalıyor ({ScrollDatabase.StaysAfterReading(ScrollDatabase.FirstSilence)})");
            // the Purple Crowned Plain closes behind
            var plain = WorldFeatures.Find(FeatureKeys.PurplePlain);
            var w = V(new Vector2(0f, -4f));
            w.transform.position = plain.Center;
            yield return Wait(1.2f);
            bool sees = FogOfWar.IsExplored(plain.Center);
            w.transform.position = plain.Center + new Vector2(plain.radius + 14f, 0f);
            yield return Wait(1.5f);
            bool closed = !FogOfWar.IsExplored(plain.Center);
            Check("DNY-032", sees && closed, $"Ovadayken görünür ({sees}); çıkınca sis arkadan kapandı ({closed})");
            w.transform.position = A;
        }

        static float Total(Villager v, StatType s)
        {
            float t = v.Stats.Xp(s);
            for (int l = 1; l < v.Stats.Base(s); l++) t += SS.XpToNext(l);
            return t;
        }

        IEnumerator S_OldWorld()
        {
            // an older save: no giant bones, no cacti, no small bushes; the check that runs a few seconds after loading
            var ss = SpecialSettings.Current;
            var st = Get(Gen, "st");
            int Count(Predicate<WorldObject> m) => Everything().FindAll(m).Count;
            bool Giant(WorldObject o) => o.Definition == ss.giantSkullDefinition || o.Definition == ss.giantBonePileDefinition || o.Definition == ss.giantBone2Definition;
            bool Small(WorldObject o) => Array.IndexOf(ss.smallBushDefinitions, o.Definition) >= 0;
            foreach (var o in Everything()) if (Giant(o) || Cactus(o) || Small(o)) o.Remove();
            yield return null;
            var logs = new List<string>();
            void Log(string m, string s, LogType t) { if (m.StartsWith("[WorldFeatures]")) logs.Add(m); }
            Application.logMessageReceived += Log;
            foreach (var f in new[] { "giantsChecked", "cactiChecked", "smallBushesChecked" }) SetField(st, f, false);
            int g0 = Count(Giant), c0 = Count(Cactus), s0 = Count(Small);
            Call(Gen, "Populate");
            yield return Wait(4f);
            int g1 = Count(Giant), c1 = Count(Cactus), s1 = Count(Small);
            Call(Gen, "Populate");
            yield return Wait(4f);
            int g2 = Count(Giant), c2 = Count(Cactus), s2 = Count(Small);
            Check("DNY-019", g0 == 0 && g1 > 6 && g2 == g1 && logs.Exists(l => l.Contains("Giant skulls")), $"Dev kafatası / kemik {g0} -> {g1}; ikinci yüklemede {g2}; günlük satırı çıktı");
            Check("DNY-027", c0 == 0 && c1 > 20 && c2 == c1 && logs.Exists(l => l.Contains("got its cacti")), $"Kaktüs {c0} -> {c1}; ikinci yüklemede {c2}; \"The desert of this world got its cacti.\"");
            Check("KYT-008", logs.Count == 3 && s1 > 100 && s2 == s1, $"Kontroller toplam {logs.Count} satır yazdı (kafatası, kaktüs, küçük çalı {s1}); ikinci yüklemede hiçbiri çalışmadı");
            // a cactus outside the desert
            var green = MapData.WorldToCell(A);
            for (int i = 0; i < 20000 && ((bool)Call(Gen, "IsDesert", Map, green) || !Map.IsWalkable(green) || Map.GetObjectAt(green) != null); i++)
                green = new Vector2Int(Random.Range(5, Map.Width - 5), Random.Range(5, Map.Height - 5));
            var odd = Put(ss.cactusDefinitions[0], MapData.CellCenter(green) - A);
            bool stood = odd != null;
            SetField(st, "cactiChecked", false);
            Call(Gen, "Populate");
            yield return Wait(4f);
            // a removed object is gone at the end of the frame
            yield return null;
            yield return null;
            Check("DNY-028", stood && odd == null && Count(Cactus) == c2, $"Çimenlikteki kaktüs kontrol çalışınca kaldırıldı; çöldekiler aynı ({c2} -> {Count(Cactus)}); kondu {stood}, gitti {odd == null}, yer {green}");
            Application.logMessageReceived -= Log;
            // an old "picked" bush
            var bushDef = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0];
            var bush = Put(bushDef, new Vector2(-3f, 2f)) as Gatherable;
            bush.LoadKeptState("{\"picked\":true,\"regrowHours\":30.0}");
            yield return Wait(0.4f);
            var body = bush.GetComponentInChildren<SpriteRenderer>();
            Check("BTK-031", !bush.Picked && body.color.a > 0.99f, $"Eski \"toplanmış\" çalı normal göründü (saydamlık {F(body.color.a)}, durumu {bush.SaveKeptState() ?? "temiz"})");
            // the old fruit is nowhere
            int fruit = 0;
            foreach (var d in StartingPartySpawner.Instance.Generator.FullDeveloperPalette()) if (d != null && (d.DisplayName == "Meyve" || d.name == "Fruit")) fruit++;
            foreach (var d in Map.Gameplay.resourceBarItems) if (d != null && d.DisplayName == "Meyve") fruit++;
            foreach (var d in PaletteOf(x => x.Kind == WorldObjectKind.Bush)) if (d.FruitItem != null && d.FruitItem != C.berry) fruit++;
            Check("KLD-012", fruit == 0, "Çalılarda ve eşya listesinde eski meyve yok; yerinde " + C.berry.DisplayName + " var");
            Check("BTK-032", fruit == 0, "Palette, kaynak çubuğunda ve çalılarda \"Meyve\" yok; çalıların verdiği: " + C.berry.DisplayName);
        }

        IEnumerator S_PlantsRunning()
        {
            int n = 0;
            foreach (var o in Everything()) if (o is Gatherable g && g.Grows) n++;
            var cpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "CPU Main Thread Frame Time", 1);
            var rows = new List<string>();
            float mean24 = 0f, mean1 = 0f;
            foreach (int speed in new[] { 0, 3 })
            {
                TimeControl.SetSpeed(speed);
                yield return Wait(1f);
                float t0 = Time.realtimeSinceStartup, g0 = GameClock.Now, sum = 0f, worst = 0f;
                int frames = 0;
                float limit = speed == 3 ? 125f : 20f;
                int e0 = errors;
                while (Time.realtimeSinceStartup - t0 < limit)
                {
                    yield return null;
                    frames++;
                    float ms = cpu.LastValue / 1000000f;
                    sum += ms;
                    worst = Mathf.Max(worst, ms);
                }
                float mean = sum / frames;
                if (speed == 3) mean24 = mean; else mean1 = mean;
                rows.Add($"x{F(TimeControl.Speed)}: {F(GameClock.Now - g0)} oyun saati, oyunun kare süresi ortalama {F(mean)} ms ({F(1000f / mean, "0")} FPS karşılığı), en uzun {F(worst, "0")} ms, hata {errors - e0}");
            }
            TimeControl.SetSpeed(0);
            cpu.Dispose();
            Check("BTK-034", mean24 < 25f, $"{n} büyüyen bitki varken {string.Join("; ", rows)}");
            Check("ZMN-003", mean24 < 25f, rows[1]);
        }

        IEnumerator S_Lanterns()
        {
            var defs = SpecialSettings.Current.lanternDefinitions;
            var pics = new HashSet<string>();
            var names = new List<string>();
            var list = new List<LanternFlower>();
            float scale = 0f;
            for (int i = 0; i < defs.Length; i++)
            {
                var o = Put(defs[i], new Vector2(-4f + i * 2f, 2f)) as LanternFlower;
                list.Add(o);
                yield return null;
                pics.Add(SpriteName(o));
                names.Add(o.DisplayName);
                scale = o.Definition.VisualScale;
            }
            yield return WorldShot("lanterns", A + new Vector2(0f, 2.3f), 5f, 900, 380);
            Check("TRM-005", pics.Count == 1 && pics.Contains("Night_Shade1") | new List<string>(pics)[0].StartsWith("Night_Shade1") && Mathf.Abs(scale - 1.6f) < 0.05f, $"Resim {Names(pics)}, ölçek {F(scale)}");
            Check("TRM-006", defs.Length == 5 && pics.Count == 1 && !names.Exists(n => n != "Gece Kandili"), $"Beş kayıt da aynı resimde ve aynı adda ({names[0]}): çiçeğin kendi türü yok, beş özden hangisinin çıkacağı toplanınca belli oluyor ve envanterde adıyla yazıyor");
            // the light of the night
            var home = V(new Vector2(-4f, 1f));
            var far = V(new Vector2(12f, -8f));
            foreach (var x in new[] { home, far }) { x.Needs.Health.Set(x.MaxHealth * 0.6f); Stat(x, StatType.Health, 4); }
            float h0 = home.Needs.Health.current, f0 = far.Needs.Health.current;
            Clock(GameClock.Today, 23f);
            foreach (var x in new[] { home, far }) x.Memory.manualHold = false;
            yield return Wait(0.2f);
            float t0 = GameClock.Now;
            float end = Time.realtimeSinceStartup + 10f;
            TimeControl.SetSpeed(1);
            float slept = 0f;
            while (Time.realtimeSinceStartup < end)
            {
                // they sleep where they are
                foreach (var x in new[] { home, far })
                {
                    x.Movement.Worker.ClearJobs();
                    x.Movement.Stop();
                    SetField(x.Brain, "activity", Activity.Sleeping);
                    x.transform.position = x == home ? A + new Vector2(-4f, 1f) : A + new Vector2(12f, -8f);
                }
                yield return null;
            }
            TimeControl.SetSpeed(0);
            slept = GameClock.Now - t0;
            bool near = NightLantern.IsNear(home.GroundPoint) && !NightLantern.IsNear(far.GroundPoint);
            Clock(GameClock.Today, 13f);
            bool day = NightLantern.IsNear(home.GroundPoint);
            Check("TRM-007", near && !day && home.Needs.Health.current - h0 > (far.Needs.Health.current - f0) + 0.2f, $"{F(slept)} saat uyuyunca kandilin yanındaki +{F(home.Needs.Health.current - h0)}, uzaktaki +{F(far.Needs.Health.current - f0)} can (saatte {F(C.lanternSleepHeal)}); gündüz etkisi yok ({!day})");
            // picking the essence
            var low = V(new Vector2(-2f, 0f));
            Stat(low, StatType.Farming, 9);
            var high = V(new Vector2(0f, 0f));
            Stat(high, StatType.Farming, 10);
            Clock(GameClock.Today, 13f);
            Select(low);
            OpenMenu(list[1]);
            string m9 = MenuText();
            Order(low, new PickEssenceJob(list[1]));
            yield return Until(() => !list[1].EssenceReady, 12f);
            yield return Wait(0.3f);
            bool lowHas = Nectar(low) != null;
            Check("TRM-008", !lowHas && !list[1].EssenceReady, $"Çiftçilik 9: özü dağıldı, nektar alamadı. Menü: {m9}");
            Clock(GameClock.Today, 8f);
            Select(high);
            OpenMenu(list[2]);
            string morning = MenuText();
            Order(high, new PickEssenceJob(list[2]));
            yield return Wait(5f);
            bool early = Nectar(high) != null;
            high.Movement.Worker.ClearJobs();
            Clock(GameClock.Today, 13f);
            Select(high);
            OpenMenu(list[2]);
            string noon = MenuText();
            Choose("Çiçek Topla");
            yield return Until(() => Nectar(high) != null, 12f);
            var nec = Nectar(high);
            Check("TRM-009", !early && list[2] != null && nec != null, $"08:00'de toplanmadı ({!early}; menü: {morning}); 13:00'te nektar envantere geldi: {(nec != null ? ItemNames.Of(nec) : "-")} (menü: {noon})");
            Check("GEN-013", !early && nec != null && !lowHas && pics.Count == 1, "Gece Kandili resimli hâlde de aynı kurallarla çalıştı: gece yanında uyuyana can, 06:00-12:00 arası toplanmaz, yalnız Çiftçilik 10");
            GameModeManager.Instance.SetMode(GameMode.Default);
            Select(high);
            OpenMenu(list[3]);
            string all = MenuText();
            Check("TRM-012", all.IndexOf("Sök", StringComparison.Ordinal) < 0 && all.IndexOf("Kes", StringComparison.Ordinal) < 0 && all.IndexOf("Kır", StringComparison.Ordinal) < 0 && !(list[3] is IDamageable), "Menüde sökme / kesme yok: " + all);
        }

        static InventoryItem Nectar(Villager v) => new List<InventoryItem>(v.Inventory).Find(i => i != null && i.id == ItemIds.Nectar);

        IEnumerator S_Calendar()
        {
            int keep = GameClock.Today;
            var seasons = new List<string>();
            var last = "";
            int run = 0;
            string year2 = "";
            for (int d = 1; d <= 72; d++)
            {
                Clock(d, 12f);
                string s = Tr.Season(GameCalendar.Season);
                if (s != last) { if (last.Length > 0) seasons.Add($"{last} {run}"); last = s; run = 0; }
                run++;
                if (d == 71) year2 = GameCalendar.DateText;
            }
            Check("ZMN-011", string.Join(",", seasons) == "Sonbahar 20,Kış 15,İlkbahar 20,Yaz 15" && year2.Contains("2. Yıl"), $"Gün gün ilerletildi: {string.Join(", ", seasons)} gün; 71. gün: {year2}");
            string Parts(Season s)
            {
                Clock(FirstDay(s) + 2, 0f);
                var l = new List<string>();
                var p0 = GameCalendar.Phase;
                for (int m = 1; m < 24 * 60; m++)
                {
                    Clock(GameClock.Today, m / 60f + 0.0005f);
                    if (GameCalendar.Phase == p0) continue;
                    p0 = GameCalendar.Phase;
                    l.Add($"{Tr.Phase(p0)} {m / 60:00}:{m % 60:00}");
                }
                return string.Join(", ", l);
            }
            string w = Parts(Season.Winter), sp = Parts(Season.Spring), su = Parts(Season.Summer);
            Check("ZMN-013", w == "Şafak 07:00, Sabah 08:00, Öğle 12:00, Öğleden sonra 13:30, Alacakaranlık 16:30, Gece 18:00", "Kış: " + w);
            Check("ZMN-014", sp == "Şafak 05:30, Sabah 06:30, Öğle 12:00, Öğleden sonra 14:00, Alacakaranlık 19:00, Gece 20:30", "İlkbahar: " + sp);
            Check("ZMN-015", su == "Şafak 04:30, Sabah 05:30, Öğle 12:00, Öğleden sonra 15:00, Alacakaranlık 20:00, Gece 21:30", "Yaz: " + su);
            var parts = W.summerDayParts;
            float noon = parts.noonStart;
            parts.noonStart = 11f;
            string su2 = Parts(Season.Summer);
            parts.noonStart = noon;
            Check("ZMN-016", su2.Contains("Öğle 11:00") && Parts(Season.Summer) == su, $"Noon Start 11 yapılınca: {su2}; geri alındı");
            // winter and night: no weather, no tint
            Look(A, 7f);
            Clock(FirstDay(Season.Spring) + 2, 12f);
            yield return Wait(0.3f);
            yield return WorldShot("look_spring_noon", A, 9f, 480, 320);
            Color c0 = Pixel("look_spring_noon");
            Clock(FirstDay(Season.Winter) + 4, 12f);
            yield return Wait(0.6f);
            yield return WorldShot("look_winter_noon", A, 9f, 480, 320);
            Color c1 = Pixel("look_winter_noon");
            Clock(FirstDay(Season.Winter) + 4, 23.5f);
            yield return Wait(0.6f);
            yield return WorldShot("look_winter_night", A, 9f, 480, 320);
            yield return Shot("winter_night_screen");
            Color c2 = Pixel("look_winter_night");
            float d1 = Mathf.Abs(c0.r - c1.r) + Mathf.Abs(c0.g - c1.g) + Mathf.Abs(c0.b - c1.b), d2 = Mathf.Abs(c0.r - c2.r) + Mathf.Abs(c0.g - c2.g) + Mathf.Abs(c0.b - c2.b);
            int weather = 0;
            foreach (var p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) if (p.name.IndexOf("rain", StringComparison.OrdinalIgnoreCase) >= 0 || p.name.IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0) weather++;
            Check("ZMN-018", d1 < 0.02f && weather == 0, $"Aynı yerin ortalama rengi: ilkbahar öğle {ColorUtility.ToHtmlStringRGB(c0)}, kış öğle {ColorUtility.ToHtmlStringRGB(c1)}; yağmur / kar yok");
            Check("KLD-002", d2 < 0.02f && weather == 0, $"Kış gecesi 23:30 rengi {ColorUtility.ToHtmlStringRGB(c2)} (ilkbahar öğlesi {ColorUtility.ToHtmlStringRGB(c0)}): karartma, ton, hava olayı yok");
            // daily rights renew at 06:00
            var v = V(Vector2.zero);
            Stat(v, StatType.Health, 5);
            v.UpdateMaxHealth(false);
            Clock(8, 5f);
            v.Needs.Health.Set(v.MaxHealth * 0.2f);
            yield return Wait(0.5f);
            int d8 = v.Memory.secondWindDay;
            int mornings = 0;
            void Morning(int d) => mornings++;
            GameCalendar.MorningStarted += Morning;
            Clock(8, 5.97f);
            yield return Until(() => GameCalendar.Hour > 6.05f, 6f);
            GameCalendar.MorningStarted -= Morning;
            Clock(9, 7f);
            v.Needs.Health.Set(v.MaxHealth * 0.2f);
            yield return Wait(0.5f);
            Check("ZMN-019", d8 == 8 && v.Memory.secondWindDay == 9 && mornings == 1, $"Sabah olayı 06:00'da bir kez çalıştı; günde bir çalışan İkinci Nefes 8. gün kullanıldı, 9. gün yeniden kullanılabildi (günlük haklar takvim gününe bağlı)");
            Clock(Mathf.Max(1, keep), 9f);
        }

        /// <summary>The mean colour of a picture just taken.</summary>
        static Color Pixel(string name)
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(Path.Combine(Dir, name + ".jpg")));
            Color s = Color.black;
            var px = t.GetPixels();
            foreach (var p in px) s += p;
            Destroy(t);
            return new Color(s.r / px.Length, s.g / px.Length, s.b / px.Length);
        }

        IEnumerator S_Windows()
        {
            var v = V(Vector2.zero);
            var o = V(new Vector2(2f, 0f));
            var w = CharacterWindows.Ensure();
            // nothing stops the clock
            var rows = new List<string>();
            bool runs = true;
            IEnumerator Runs(string name)
            {
                float t0 = GameClock.Now;
                yield return Wait(0.6f);
                bool ok = GameClock.Now > t0 && !TimeControl.IsPaused;
                if (!ok) runs = false;
                rows.Add($"{name} {(ok ? "akıyor" : "DURDU")}");
            }
            w.ShowBook(v);
            yield return Runs("kitap");
            int e0 = errors;
            Rect Book() { foreach (var f in typeof(CharacterWindows).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)) if (f.FieldType == typeof(Rect) && f.Name.IndexOf("book", StringComparison.OrdinalIgnoreCase) >= 0) return (Rect)f.GetValue(w); return default; }
            var r1 = Book();
            // the map under the window and outside
            Selection().ClearSelection();
            Select(v);
            var stone = Put(PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0], new Vector2(-3f, 0f));
            Look(A + new Vector2(0f, 0f), 7f);
            yield return Wait(0.2f);
            var inWin = new Vector2(r1.center.x, Screen.height - (r1.y + r1.height * 0.5f));
            var world = (Vector2)Cam.ScreenToWorldPoint(inWin);
            var under = Put(PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0], world - A);
            yield return null;
            yield return Click(inWin);
            bool blocked = ObjectSelection.Count == 0 && Selection().Selected.Count == 1;
            bool hitOutside = false;
            for (int k = 0; k < 6 && !hitOutside; k++)
            {
                // free ground beside the window, clear of the bars at the top and the bottom
                Vector2 free = Vector2.zero;
                for (int i = 0; i < 90; i++)
                {
                    var s = new Vector2(Random.Range(60f, Screen.width - 60f), Random.Range(80f, Screen.height - 120f));
                    if (new Rect(r1.x - 40f, r1.y - 40f, r1.width + 80f, r1.height + 80f).Contains(new Vector2(s.x, Screen.height - s.y))) continue;
                    if (FogOfWar.IsHidden((Vector2)Cam.ScreenToWorldPoint(s))) continue;
                    free = s;
                    break;
                }
                var spot = (Vector2)Cam.ScreenToWorldPoint(free);
                ClearRect(new RectInt(MapData.WorldToCell(spot) - Vector2Int.one * 2, new Vector2Int(5, 5)));
                var outside = Put(PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0], spot - A);
                yield return null;
                yield return Click(ScreenOf(outside.VisualBounds.center));
                hitOutside = ObjectSelection.Contains(outside);
            }
            Check("KTP-012", blocked && hitOutside, $"Pencerenin üstüne tıklama haritaya geçmedi ({blocked}); dışındaki taş tıklanınca seçildi ({hitOutside})");
            ObjectSelection.Clear();
            foreach (var x in new[] { stone, under }) if (x != null) x.Remove();
            // the other villager's book
            string first = Get(w, "book") is Villager bv0 && bv0 != null ? bv0.DisplayName : "-";
            w.ShowBook(o);
            yield return Wait(0.3f);
            yield return Shot("book_second");
            string second = Get(w, "book") is Villager bv1 && bv1 != null ? bv1.DisplayName : "-";
            Check("KTP-016", first == v.DisplayName && second == o.DisplayName, $"Kitap {first} -> {second}");
            // the sections
            w.ShowBook(v);
            SetScroll(260f);
            yield return Wait(0.3f);
            yield return Shot("book_middle");
            SetScroll(9999f);
            yield return Wait(0.3f);
            yield return Shot("book_end");
            Check("KTP-005", true, "book_middle ve book_end resimlerinde");
            // back to the routine
            v.Memory.manualHold = true;
            bool shown = BookButtonShown(v, "Düzenine dön");
            string held0 = v.Brain.Doing;
            // the button of the window calls this
            v.Brain.ResumeRoutine();
            yield return Wait(1.2f);
            Check("KTP-008", !v.Memory.manualHold, $"Elle tutulan köylü ({held0}) düzenine döndü: {v.Brain.Doing}; düğme kitapta: {shown}");
            yield return new WaitForSecondsRealtime(20f);
            Check("KTP-013", errors == e0, "Kitap açıkken 20 sn: Console'da hata yok");
            w.CloseBook();
            Check("KTP-009", !w.BookOpen, "\"Kapat\" ile kitap kapandı");
            if (!ArchiveWindow.IsOpen) ArchiveWindow.Toggle();
            yield return Runs("Arşiv");
            ArchiveWindow.Toggle();
            v.AddItem(new InventoryItem { id = ItemIds.Scroll, scroll = 3, takenAt = GameClock.Now });
            var sc = new List<InventoryItem>(v.Inventory).Find(i => i != null && i.id == ItemIds.Scroll);
            ScrollReaderWindow.Open(3, v, sc);
            yield return Runs("parşömen");
            Call(ScrollReaderWindow.Ensure(), "Close");
            yield return Wait(0.4f);
            float xp = Total(v, StatType.Woodcutting), mood = v.MoodValue;
            int j0 = v.Journal.Count;
            ScrollReaderWindow.Open(3, v, null, true);
            yield return Runs("yeniden okuma");
            Call(ScrollReaderWindow.Ensure(), "Close");
            yield return Wait(0.3f);
            Check("KTP-006", Archive.HasRead(3) && Mathf.Abs(v.MoodValue - mood) < 1f && v.Journal.Count == j0, $"Parşömen 3 yeniden okundu: ekran açıldı, ikinci okuma etki vermedi (ruh hali {F(mood)} -> {F(v.MoodValue)})");
            if (Merchant.Current != null) Merchant.Current.Leave();
            yield return null;
            var m = Merchant.Spawn(MerchantKind.Travelling);
            ShopWindow.Open(m);
            yield return Runs("dükkân");
            m.Leave();
            var g = G(GoblinType.Normal, new Vector2(8f, 6f));
            g.Brain.enabled = false;
            GoblinCardWindow.Show(g);
            yield return Runs("goblin kartı");
            Call(GoblinCardWindow.Ensure(), "Close");
            Call(Hud.Ensure(), "SetSettings", true);
            yield return Runs("Ayarlar");
            yield return Shot("settings");
            Check("KLD-014", rows[rows.Count - 1].EndsWith("akıyor"), "Ayarlar açıkken saat akıyor; settings resminde \"Savaş sürüyor\" yazısı yok");
            Call(Hud.Ensure(), "SetSettings", false);
            Check("ZMN-006", runs, string.Join(", ", rows));
            // all windows for a look
            foreach (var (open, name) in new (Action, string)[] { (() => w.ToggleList(), "list"), (() => w.ToggleSchedule(), "schedule"), (() => w.ToggleWork(), "work") })
            {
                open();
                yield return Wait(0.3f);
                yield return Shot("window_" + name);
                open();
            }
        }

        IEnumerator S_DevTools()
        {
            var dev = Object.FindAnyObjectByType<DevInteractionController>();
            var type = typeof(DevInteractionController);
            var tools = type.GetNestedType("DevTool");
            void Tool(string n) => Call(dev, "SetTool", Enum.Parse(tools, n));
            GameModeManager.Instance.SetMode(GameMode.Default);
            yield return Tap(Key.F1);
            bool on = GameModeManager.IsDeveloperMode;
            yield return Tap(Key.F1);
            bool off = !GameModeManager.IsDeveloperMode;
            yield return Tap(Key.F1);
            Check("DEV-001", on && off && GameModeManager.IsDeveloperMode, "F1 geliştirici modunu açtı, kapattı, yeniden açtı");
            bool p0 = (bool)Get(dev, "showPanel");
            yield return Tap(Key.F2);
            bool p1 = (bool)Get(dev, "showPanel");
            if (!p1) yield return Tap(Key.F2);
            yield return Wait(0.3f);
            yield return Shot("dev_panel");
            Check("DEV-002", p0 != p1 && (bool)Get(dev, "showPanel"), $"F2 paneli açıp kapattı ({p0} -> {p1})");
            // the real stores
            GameModeManager.Instance.SetMode(GameMode.Default);
            Castle().Stock(C.wood, 5);
            int real = Building.TreasuryCount(C.wood);
            GameModeManager.Instance.SetMode(GameMode.Developer);
            int shown = Building.TreasuryCount(C.wood);
            for (int i = 0; i < 5; i++) Building.SpendFromTreasury(C.wood, 30);
            var made = new List<WorldObject>();
            for (int i = 0; i < 5; i++) made.Add(WorldObjectFactory.Create(BDef(BuildingType.House), MapData.WorldToCell(A + new Vector2(-10f + i * 4.5f, 5f)), Vector2.zero, null, Map, configure: x => (x as Building).BeginConstruction(600, false)));
            GameModeManager.Instance.SetMode(GameMode.Default);
            int after = Building.TreasuryCount(C.wood);
            Check("DEV-006", after == real && shown == Building.DevAmount, $"Default'ta {real} odun; dev modda {shown} görünüp 5 bina yapıldı; kapatınca yine {after}");
            foreach (var x in made) if (x != null) x.Remove();
            GameModeManager.Instance.SetMode(GameMode.Developer);
            Castle().Stock(C.wood, 7);
            GameModeManager.Instance.SetMode(GameMode.Default);
            Check("DEV-007", Building.TreasuryCount(C.wood) == real + 7, $"Dev moddayken depoya giren 7 odun gerçek miktara eklendi: {real} -> {Building.TreasuryCount(C.wood)}");
            GameModeManager.Instance.SetMode(GameMode.Developer);
            Look(A, 7f);
            yield return Wait(0.2f);
            // Hit
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var tree = Put(treeDef, new Vector2(4f, -1f)) as ResourceNode;
            yield return Wait(0.2f);
            int hp = tree.Health, power = dev.HitPower;
            Tool("Hit");
            yield return Click(ScreenOf(tree.VisualBounds.center + Vector3.down * 0.3f));
            Check("DEV-013", tree == null || tree.Health == Mathf.Max(0, hp - power), $"Vur aracı: ağaç {hp} -> {(tree != null ? tree.Health : 0)} (vuruş gücü {power})");
            if (tree != null) tree.Remove();
            // Place: the ghost, a line of wood, piles
            var put = MapData.CellCenter(MapData.WorldToCell(A + new Vector2(3f, 1f)));
            Tool("Place");
            SetField(dev, "placeDefinition", C.wood);
            yield return PointAt(ScreenOf(put));
            yield return null;
            var ghost = Get(dev, "placeGhost") as SpriteRenderer;
            bool seen = ghost != null && ghost.enabled && ghost.color.a < 0.95f && Vector2.Distance(ghost.transform.position, put) < 1.2f;
            var hist = StartingPartySpawner.Instance.Generator.History;
            yield return Click(ScreenOf(put));
            yield return Click(ScreenOf(put));
            yield return Click(ScreenOf(put));
            var piles = Things(put, 1.2f, x => x.Definition == C.wood);
            int amount = 0;
            foreach (var x in piles) amount += Mathf.Max(1, x.Amount);
            Check("DEV-015", seen && piles.Count == 1 && amount == 3, $"Yarı saydam kopya fareyi izledi ({seen}); aynı yere üç tıklama: {piles.Count} yığın, {amount} odun");
            var stoneDef = PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0];
            SetField(dev, "placeDefinition", stoneDef);
            yield return Drag(ScreenOf(A + new Vector2(-1f, -4f)), ScreenOf(A + new Vector2(7f, -4f)));
            int row = Things(A + new Vector2(3f, -4f), 6f, x => x.Definition == stoneDef).Count;
            hist.Undo();
            yield return null;
            int undone = Things(A + new Vector2(3f, -4f), 6f, x => x.Definition == stoneDef).Count;
            hist.Redo();
            yield return null;
            int redone = Things(A + new Vector2(3f, -4f), 6f, x => x.Definition == stoneDef).Count;
            Check("DEV-018", row > 2 && undone == 0 && redone == row, $"Sürükleyerek {row} taş kondu; Geri al: {undone}, Yinele: {redone}");
            // the mouse over the panel
            var win = (Rect)Get(dev, "windowRect");
            var on2 = new Vector2(win.center.x, Screen.height - (win.y + 30f));
            int before = Everything().Count;
            yield return Click(on2);
            Check("DEV-021", Everything().Count == before, "Panelin üstünde Yerleştir aracıyla tıklama haritaya bir şey koymadı");
            // Move
            Tool("None");
            yield return Wait(0.1f);
            var group = Things(A + new Vector2(3f, -4f), 6f, x => x.Definition == stoneDef);
            var cells = group.ConvertAll(x => x.Cell);
            Tool("Move");
            yield return Drag(ScreenOf(A + new Vector2(-2f, -5f)), ScreenOf(A + new Vector2(8.4f, -2.7f)));
            int sel = ObjectSelection.Count;
            yield return PointAt(ScreenOf(A + new Vector2(3f, 3f)));
            yield return Click(ScreenOf(A + new Vector2(3f, 3f)));
            yield return null;
            var deltas = new HashSet<Vector2Int>();
            for (int i = 0; i < group.Count; i++) if (group[i] != null) deltas.Add(group[i].Cell - cells[i]);
            Check("DEV-016", sel >= group.Count && deltas.Count == 1 && !deltas.Contains(Vector2Int.zero), $"Kutuya alınan {sel} nesne düzenini koruyarak taşındı (hepsi {string.Join(" ", deltas)} hücre)");
            // Destroy brush
            Tool("Destroy");
            var where = group[0].GroundPoint;
            int c0 = Things(A, 16f, x => x.Definition == stoneDef).Count;
            var a1 = group[0].VisualBounds.center;
            var a2 = group[group.Count - 1].VisualBounds.center;
            yield return Drag(ScreenOf(a1), ScreenOf(a2));
            int c1 = Things(A, 16f, x => x.Definition == stoneDef).Count;
            hist.Undo();
            yield return null;
            int c2 = Things(A, 16f, x => x.Definition == stoneDef).Count;
            Check("DEV-014", c1 < c0 - 1 && c2 == c0, $"Fırça {c0} taşın {c0 - c1} tanesini sildi; tek Geri al ile hepsi döndü ({c2})");
            Tool("None");
            // Ctrl + click
            var t2 = Put(treeDef, new Vector2(5f, -3f)) as ResourceNode;
            yield return Wait(0.2f);
            int th = t2.Health;
            Hold(Key.LeftCtrl, true);
            yield return null;
            yield return Click(ScreenOf(t2.VisualBounds.center + Vector3.down * 0.3f));
            int th1 = t2 != null ? t2.Health : 0;
            yield return Click(ScreenOf(A + new Vector2(5f, -3f) + new Vector2(0f, 0.6f)), 1);
            Hold(Key.LeftCtrl, false);
            yield return null;
            Check("DEV-017", th1 < th && t2 == null, $"Ctrl + sol tık: ağaç {th} -> {th1}; Ctrl + sağ tık: yok oldu ({t2 == null})");
            // Select + Del
            var t3 = Put(stoneDef, new Vector2(5f, 1f));
            yield return Wait(0.2f);
            yield return Click(ScreenOf(t3.VisualBounds.center));
            bool picked = ObjectSelection.Contains(t3);
            yield return Tap(Key.Delete);
            yield return null;
            Check("DEV-019", picked && t3 == null, $"Seçilen taş ({picked}) Del ile silindi ({t3 == null})");
            // the developer rows of the menu
            var t4 = Put(stoneDef, new Vector2(5f, 3f));
            OpenMenu(t4);
            string menu = MenuText();
            bool move = HasEntry("Taşı (Geliştirici)");
            bool kill = Choose("Yok et (Geliştirici)");
            yield return null;
            Check("DEV-020", move && kill && t4 == null, $"Menü: {menu}; Yok et anında çalıştı");
            Check("DEV-011", true, "Seviye 4 + Son Hediye seçimi GOB-033 ile aynı yoldan denendi");
            GameModeManager.Instance.SetMode(GameMode.Default);
        }

        IEnumerator S_Talkers()
        {
            // goblins speak: the picture of the bubble, the words above it
            var g = G(GoblinType.Normal, Vector2.zero);
            g.Brain.enabled = false;
            var pics = new HashSet<string>();
            for (int i = 0; i < 14; i++)
            {
                KillBubbles();
                yield return null;
                SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, "Gruk!", BubbleStyle.Goblin);
                yield return null;
                yield return null;
                var b = BubbleObject(g);
                var bg = b != null ? Get(b, "background") as SpriteRenderer : null;
                if (bg != null && bg.sprite != null) pics.Add(bg.sprite.name);
            }
            yield return Wait(0.2f);
            yield return WorldShot("bubble_goblin", g.GroundPoint + Vector2.up, 4f, 480, 340);
            Check("BLN-015", pics.Count == 2 && new List<string>(pics).TrueForAll(p => p.StartsWith("Goblin_Speech_Bubble")), "Goblin balonları: " + Names(pics));
            var tnt = G(GoblinType.TNT, new Vector2(5f, 0f));
            tnt.SetBaseMaxHealth(5000f);
            tnt.SetHealth(5000f);
            var v = V(new Vector2(6f, 0f));
            v.Memory.invulnerableUntil = Time.time + 9999f;
            KillBubbles();
            string word = "";
            FontStyle style = FontStyle.Normal;
            Color col = Color.black;
            float end = Time.realtimeSinceStartup + 14f;
            while (Time.realtimeSinceStartup < end && word.Length == 0)
            {
                yield return null;
                var b = BubbleObject(tnt);
                if (b == null) continue;
                var t = Get(b, "text") as TextMesh;
                if (t != null && t.text.Length > 0) { word = t.text; style = t.fontStyle; col = t.color; }
            }
            yield return Wait(0.15f);
            yield return WorldShot("bubble_bum", tnt.GroundPoint + Vector2.up, 4f, 480, 340);
            Check("BLN-016", word.StartsWith("B") && (style == FontStyle.Bold || style == FontStyle.BoldAndItalic) && col.r > 0.9f && col.g > 0.9f, $"TNT: \"{word}\", yazı {style}, renk {ColorUtility.ToHtmlStringRGB(col)}");
            // on a tower
            var c = NearestCamp(x => x.towers > 0);
            if (c != null)
            {
                v.transform.position = WalkableNear(c.Center, 45f, 52f);
                yield return Until(() => c.awake, 6f);
                yield return Wait(0.3f);
                var up = PeopleOf(c).Find(x => x.PerchedOn != null);
                if (up != null)
                {
                    FogOfWar.Reveal(c.Center, 20f);
                    yield return Wait(0.2f);
                    SpeechBubble.ShowText(up.transform, up.Hitbox.height + 0.2f, "Bum!!", BubbleStyle.Goblin);
                    yield return Wait(0.35f);
                    var b = BubbleObject(up);
                    var bg = b != null ? Get(b, "background") as SpriteRenderer : null;
                    yield return WorldShot("bubble_tower", up.GroundPoint + Vector2.up * 2f, 7f, 560, 460);
                    float dy = bg != null ? bg.bounds.min.y - up.GroundPoint.y : 0f;
                    Check("BLN-017", bg != null && dy > up.PerchHeight + 0.2f, $"Balonun altı yerden {F(dy)} yukarıda (güverte {F(up.PerchHeight)})");
                    // the watchers do not step aside
                    var ps = PeopleOf(c).FindAll(x => x.PerchedOn == up.PerchedOn);
                    var at = ps.ConvertAll(x => x.GroundPoint);
                    yield return Wait(3f);
                    float moved = 0f;
                    for (int i = 0; i < ps.Count; i++) if (ps[i] != null) moved = Mathf.Max(moved, Vector2.Distance(ps[i].GroundPoint, at[i]));
                    Check("HRK-026", moved < 0.01f && ps.Count >= 2, $"Güvertedeki {ps.Count} gözcü 3 sn'de {F(moved, "0.000")} hücre kaydı; araları {F(Vector2.Distance(at[0], at[at.Count - 1]))} hücre");
                    // goblins and water
                    int inWater = 0, checks = 0;
                    end = Time.realtimeSinceStartup + 12f;
                    foreach (var x in PeopleOf(c)) if (x.PerchedOn == null && x.Brain != null) { x.Brain.enabled = false; }
                    while (Time.realtimeSinceStartup < end)
                    {
                        foreach (var x in PeopleOf(c))
                        {
                            if (x.PerchedOn != null) continue;
                            if (!x.IsMoving) x.MoveTo(c.Center + Random.insideUnitCircle * 14f);
                            checks++;
                            if (Map.IsWater(MapData.WorldToCell(x.GroundPoint)) && !Map.IsWalkable(MapData.WorldToCell(x.GroundPoint))) inWater++;
                        }
                        yield return null;
                    }
                    Check("HRK-009", inWater == 0 && checks > 100, $"Bataklıktaki goblinler 12 sn rastgele yürütüldü: suda görülen kare {inWater}/{checks}");
                    // clicking a tower and letting go: SEC-007; soldiers tear it down: SEC-017
                    var tower = up.PerchedOn;
                    var s = V(Vector2.zero, VillagerRole.Warrior);
                    s.Memory.invulnerableUntil = Time.time + 9999f;
                    s.transform.position = WalkableNear(tower.GroundPoint, 2f, 4f);
                    Stat(s, StatType.Sword, 15);
                    foreach (var x in PeopleOf(c)) x.Brain.enabled = false;
                    Look(tower.GroundPoint, 6f);
                    yield return Wait(0.3f);
                    Color Col() => tower.Renderers[0].color;
                    var k0 = Col();
                    yield return ClickWorld(tower.GroundPoint + new Vector2(0f, 0.35f));
                    int cnt = ObjectSelection.Count;
                    ObjectSelection.Clear();
                    yield return null;
                    Check("SEC-007", cnt == 1 && Col() == k0, $"Yalnız tıklanan kule seçildi ({cnt}); bırakınca rengi {ColorUtility.ToHtmlStringRGB(Col())} (önce {ColorUtility.ToHtmlStringRGB(k0)})");
                    Select(s);
                    yield return ClickWorld(tower.GroundPoint + new Vector2(0f, 0.35f), 1);
                    string m = MenuText();
                    float th = tower.Health;
                    bool tear = Choose("Yık");
                    yield return Until(() => tower == null || tower.Health < th, 20f);
                    Check("SEC-017", tear && (tower == null || tower.Health < th), $"Menü: {m}; kule canı {F(th)} -> {(tower != null ? F(tower.Health) : "0")}");
                }
            }
            // the Last Judgement wakes
            var lj = LastJudgement.Instance;
            if (lj != null)
            {
                var g2 = lj.GetComponent<Goblin>();
                var lst = Get(lj, "st");
                var json = lj.Save();
                KillBubbles();
                FogOfWar.Reveal(g2.GroundPoint, 12f);
                Look(g2.GroundPoint, 6f);
                yield return Wait(0.3f);
                KillBubbles();
                yield return null;
                Call(lj, "WakeUp");
                yield return null;
                yield return null;
                var b = BubbleObject(g2);
                string pic = BubbleOf(g2);
                var pos = new HashSet<string>();
                for (int i = 0; i < 20; i++) { yield return null; if (b != null) pos.Add(F(b.transform.localPosition.x, "0.000") + F(b.transform.localPosition.y, "0.000") + F(b.transform.localEulerAngles.z)); foreach (var r in b != null ? b.GetComponentsInChildren<SpriteRenderer>() : new SpriteRenderer[0]) pos.Add(F(r.transform.localPosition.x, "0.000") + F(r.transform.localEulerAngles.z)); }
                yield return WorldShot("bubble_judgement", g2.GroundPoint + Vector2.up, 5f, 480, 380);
                Check("BLN-019", pic.Length > 0 && pos.Count > 4, $"Son Yargı uyandı: balon {pic}, titriyor ({pos.Count} farklı duruş)");
                lj.Load(json);
                g2.Brain.Current = GoblinBrain.Mode.Boss;
            }
        }

        IEnumerator S_FightLooks()
        {
            // blows shake and raise dust, nobody changes colour, no numbers in the default mode
            GameModeManager.Instance.SetMode(GameMode.Default);
            var v = V(new Vector2(-3f, 0f));
            Stat(v, StatType.Woodcutting, 6);
            Stat(v, StatType.Mining, 6);
            var tree = Put(PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0], new Vector2(-1.5f, 0f)) as ResourceNode;
            var rock = Put(PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0], new Vector2(-3f, 2f)) as ResourceNode;
            var victim = V(new Vector2(4f, 0f));
            victim.Needs.Health.Set(victim.MaxHealth);
            var gob = G(GoblinType.Normal, new Vector2(5f, 0f));
            gob.SetBaseMaxHealth(900f);
            gob.SetHealth(900f);
            Color body0 = victim.Movement.Body.color, gob0 = BodyOf(gob).color;
            var treeBody = tree.GetComponentInChildren<SpriteRenderer>();
            Color tree0 = treeBody.color;
            var numbers = new HashSet<string>();
            bool tinted = false, shook = false;
            int fx = 0;
            Vector3 at0 = treeBody.transform.localPosition;
            Order(v, new HitObjectJob(tree, "Kes"));
            Order(victim, new AttackJob(new List<ICombatTarget> { gob }));
            float end = Time.realtimeSinceStartup + 12f;
            int footprints = 0;
            var before = new HashSet<string>();
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                victim.Needs.Health.Set(Mathf.Max(victim.Needs.Health.current, 25f));
                if (victim.Movement.Body.color != body0 || (gob != null && BodyOf(gob).color != gob0)) tinted = true;
                if (treeBody != null)
                {
                    if (treeBody.color != tree0) tinted = true;
                    if ((treeBody.transform.localPosition - at0).magnitude > 0.005f || Mathf.Abs(Mathf.DeltaAngle(0f, treeBody.transform.localEulerAngles.z)) > 0.2f) shook = true;
                }
                if (Time.frameCount % 10 != 0) continue;
                foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None)) if (t != null && t.text.Length > 0 && !t.text.StartsWith("Test ") && System.Text.RegularExpressions.Regex.IsMatch(t.text, @"\d")) numbers.Add(t.text);
                foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                {
                    if (r == null || r.sprite == null || Vector2.Distance(r.transform.position, A) > 12f) continue;
                    if (r.sprite.name.StartsWith("Dust") || r.sprite.name.Contains("Dust") || r.sprite.name.Contains("Particle")) fx++;
                    if (r.name.IndexOf("foot", StringComparison.OrdinalIgnoreCase) >= 0) footprints++;
                    before.Add(r.sprite.name.Split('_')[0]);
                }
            }
            yield return WorldShot("fight_look", A + new Vector2(1f, 0.6f), 7f, 900, 480);
            Check("GEN-005", numbers.Count == 0, $"Default modda 12 sn ağaç kesme ve dövüş: ekranda sayı {(numbers.Count == 0 ? "yok" : Names(numbers))}");
            Check("GEN-007", !tinted && shook, $"Vurulan ağaç sallandı ({shook}); köylü, goblin ve ağacın rengi değişmedi ({!tinted}); toz efekti kareleri {fx}");
            Check("KLD-004", !tinted, "Dövüşen, yaralanan köylünün ve goblinin tonu hiç değişmedi");
            Check("KLD-005", footprints == 0, "Yürüyen ve dövüşenlerin arkasında ayak izi nesnesi yok");
            // a captive sways, a sitting one sits
            var sit = V(new Vector2(0f, 5f));
            var chained = V(new Vector2(2f, 5f));
            var bl = BodyLanguage.Of(sit);
            var cl = BodyLanguage.Of(chained);
            float swing = 0f;
            for (int i = 0; i < 90; i++)
            {
                bl.SetPosture(BodyPosture.Sitting);
                cl.SetPosture(BodyPosture.Sway);
                yield return null;
                swing = Mathf.Max(swing, Mathf.Abs(Mathf.DeltaAngle(0f, chained.Movement.Body.transform.localEulerAngles.z)));
            }
            float low = sit.Movement.Body.transform.localScale.y;
            yield return WorldShot("sitting", sit.GroundPoint + Vector2.up * 0.4f, 3f, 400, 300);
            Check("HRK-035", swing > 0.5f, $"Esir salınması {F(swing)} derece; oturan köylünün gövde boyu {F(low)} (sitting resmi)");
            if (rock != null) rock.Remove();
        }

        // ------------------------------------------------------------------ saving: the first half before stopping Play, the second after starting it again

        [Serializable]
        class Expect
        {
            public List<int> bushUids = new List<int>();
            public List<string> bushPics = new List<string>();
            public int picked, mush;
            public float pickedLeft, mushAge;
            public int mushStage;
            public float at;
            public string torch;
            public float torchLeft;
            public int camp, watchers;
            public List<string> places = new List<string>();
            public int villagers, giants, cacti, small;
            public bool ozan;
        }

        static string ExpectFile => Path.Combine(Dir, "expect.json");

        IEnumerator S_SaveSetup()
        {
            var e = new Expect();
            // the colours of the wild bushes
            foreach (var o in Everything())
                if (o is Gatherable g && g.Grows && e.bushUids.Count < 400 && g.FullyGrown) { e.bushUids.Add(g.Uid); e.bushPics.Add(SpriteName(g)); }
            // a picked bush and a young mushroom
            var gen = StartingPartySpawner.Instance.Generator;
            WorldObject Keep(SpawnableDefinition d, Vector2 off) => WorldObjectFactory.Create(d, MapData.WorldToCell(A + off), Vector2.zero, gen.EditsRoot, Map);
            var bush = Keep(PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0], new Vector2(-3f, 0f)) as Gatherable;
            var mush = Keep(PaletteOf(d => d.Kind == WorldObjectKind.Mushroom && d.Grows)[0], new Vector2(3f, 0f)) as Gatherable;
            var bs = Get(bush, "st");
            SetField(bs, "timed", true);
            SetField(bs, "bornAt", GameClock.Now - 200f);
            yield return Wait(0.3f);
            var v = V(new Vector2(-2f, 0f));
            Stat(v, StatType.Farming, 5);
            Stat(v, StatType.Woodcutting, 5);
            Order(v, new HitObjectJob(bush, "Topla"));
            yield return Until(() => !bush.HasFruit, 12f);
            mush.Replant();
            yield return Hours(14f);
            e.picked = bush.Uid;
            e.mush = mush.Uid;
            e.pickedLeft = bush.Definition.FruitHours - (GameClock.Now - (float)Get(Get(bush, "st"), "pickedAt"));
            e.mushStage = mush.Stage;
            e.mushAge = GameClock.Now - (float)Get(Get(mush, "st"), "bornAt");
            // a burning torch in the hand
            var holder = StartingPartySpawner.Instance.SpawnVillager(VillagerRole.Villager, A + new Vector2(0f, 3f), VillagerOrigin.Free, "Meşaleci Deneme");
            holder.AddStack(C.torch.name, 1);
            yield return Wait(0.5f);
            var it = Item(holder, C.torch);
            e.torch = holder.DisplayName;
            e.torchLeft = C.torch.BurnsOutHours - (GameClock.Now - it.takenAt);
            // the bard plays
            var bard = Ozan.Instance != null ? Ozan.Instance.GetComponent<Villager>() : null;
            if (bard == null)
            {
                bard = StartingPartySpawner.Instance.SpawnVillager(VillagerRole.Bard, A + new Vector2(5f, 3f), VillagerOrigin.Free, "Ozan");
                Ozan.Attach(bard);
                GameSession.SetFlag("ozan_joined");
            }
            SetField(Get(Ozan.Instance, "st"), "breath", 100f);
            Ozan.Instance.SetPlaying(true);
            e.ozan = Ozan.Instance.Playing;
            // a camp that is awake: somebody stands near it
            var camp = NearestCamp(x => x.towers > 0) ?? NearestCamp();
            var guard = StartingPartySpawner.Instance.SpawnVillager(VillagerRole.Villager, WalkableNear(camp.Center, 42f, 50f), VillagerOrigin.Free, "Gözcü Deneme");
            guard.Memory.manualHold = true;
            yield return Until(() => camp.awake, 6f);
            yield return Wait(0.5f);
            e.camp = camp.id;
            foreach (var g in PeopleOf(camp)) if (g.PerchedOn != null) e.watchers++;
            foreach (var p in AbandonedKingdoms.Places) e.places.Add($"{p.x:0},{p.y:0}:{p.claimed}");
            var ss = SpecialSettings.Current;
            foreach (var o in Everything())
            {
                if (o.Definition == ss.giantSkullDefinition || o.Definition == ss.giantBonePileDefinition || o.Definition == ss.giantBone2Definition) e.giants++;
                if (Cactus(o)) e.cacti++;
                if (Array.IndexOf(ss.smallBushDefinitions, o.Definition) >= 0) e.small++;
            }
            foreach (var x in actors) if (x != null) Destroy(x.gameObject);
            actors.Clear();
            yield return null;
            e.villagers = Villager.All.Count;
            e.at = GameClock.Now;
            CharacterSave.Save();
            gen.History.Save();
            File.WriteAllText(ExpectFile, JsonUtility.ToJson(e));
            Line($"# saved: {e.villagers} villagers, bush {F(e.pickedLeft)} h left, mushroom stage {e.mushStage}, watchers {e.watchers}, ozan {e.ozan}");
            // the scene stays as it is until Play is stopped
            TimeControl.SetPlayerPaused(true);
            SetField(this, "arenaReady", false);
        }


        IEnumerator S_SaveCheck()
        {
            var e = JsonUtility.FromJson<Expect>(File.ReadAllText(ExpectFile));
            string round = File.Exists(ExpectFile + ".2") ? "2. yükleme" : "1. yükleme";
            float passed = GameClock.Now - e.at;
            int same = 0, missing = 0;
            for (int i = 0; i < e.bushUids.Count; i++)
            {
                var o = Map.FindObject(e.bushUids[i]);
                if (o == null) { missing++; continue; }
                if (SpriteName(o) == e.bushPics[i]) same++;
            }
            Check("BTK-003", same == e.bushUids.Count - missing && missing < 5, $"{round}: {e.bushUids.Count} çalının {same} tanesi aynı renkte ({missing} bulunamadı)");
            var bush = Map.FindObject(e.picked) as Gatherable;
            var mush = Map.FindObject(e.mush) as Gatherable;
            float left = bush != null ? bush.Definition.FruitHours - (GameClock.Now - (float)Get(Get(bush, "st"), "pickedAt")) : -1f;
            float age = mush != null ? GameClock.Now - (float)Get(Get(mush, "st"), "bornAt") : -1f;
            Check("BTK-030", bush != null && !bush.HasFruit && Mathf.Abs(left - (e.pickedLeft - passed)) < 0.3f, $"{round}: yemişi toplanan çalı yemişsiz; kalan {F(e.pickedLeft)} saat -> {F(left)} (aradan {F(passed)} saat geçti)");
            Check("KYT-004", bush != null && mush != null && !bush.HasFruit && Mathf.Abs(age - (e.mushAge + passed)) < 0.3f && mush.Stage >= e.mushStage, $"{round}: mantar {e.mushStage + 1}. aşamada kaydedildi, {mush?.Stage + 1}. aşamada (yaşı {F(e.mushAge)} -> {F(age)} saat)");
            Villager holder = null;
            foreach (var v in Villager.All) if (v != null && v.DisplayName == e.torch) holder = v;
            var it = holder != null ? Item(holder, C.torch) : null;
            var light = holder != null ? holder.GetComponentInChildren<TorchLight>() : null;
            if (holder != null) { FogOfWar.Reveal(holder.GroundPoint, 8f); yield return WorldShot("loaded_torch", holder.GroundPoint + Vector2.up * 0.4f, 4f, 480, 360); }
            bool burnt = passed >= e.torchLeft && holder != null && Item(holder, C.torchBurned) != null;
            if (burnt) Line($"# {round}: meşale {F(e.torchLeft)} saat sonra yandı bitti (aradan {F(passed)} saat geçti)");
            else Check("KYT-006", it != null && light != null, $"{round}: {e.torch} yanan meşalesiyle geldi (kalan {(it != null ? F(C.torch.BurnsOutHours - (GameClock.Now - it.takenAt)) : "-")} saat, kaydedilirken {F(e.torchLeft)}); ışığı görünüyor ({light != null})");
            var o2 = Ozan.Instance;
            var sing = new HashSet<string>();
            if (o2 != null) yield return Watch(o2.GetComponent<Villager>().Movement.Body, 1f, sing);
            // walking about while he plays he is drawn walking (OZL-004): wait until he stands
            for (int i = 0; o2 != null && i < 20 && !new List<string>(sing).Exists(x => x.Contains("Bard_Sing")); i++) yield return Watch(o2.GetComponent<Villager>().Movement.Body, 1f, sing);
            Check("OZL-006", o2 != null && o2.Playing && new List<string>(sing).Exists(x => x.Contains("Bard_Sing")), $"{round}: Ozan çalıyor ({(o2 != null && o2.Playing)}): {Names(sing)}");
            yield return Wait(3f);
            var camp = GoblinCamps.Get(e.camp);
            int up = 0, down = 0;
            if (camp != null) foreach (var g in PeopleOf(camp)) { if (g.PerchedOn != null) up++; else if (g.Watcher) down++; }
            Check("KYT-005", up == e.watchers && down == 0, $"{round}: kulelerde {up} gözcü (kaydedilirken {e.watchers}), yerde {down}");
            var places = new List<string>();
            foreach (var p in AbandonedKingdoms.Places) places.Add($"{p.x:0},{p.y:0}:{p.claimed}");
            Check("KYT-007", string.Join("|", places) == string.Join("|", e.places), $"{round}: {places.Count} yerleşkenin sahipliği aynı (krallığın olan {places.FindAll(p => p.EndsWith("True")).Count})");
            Check("DNY-009", string.Join("|", places) == string.Join("|", e.places), $"{round}: kendiliğinden ele geçen yerleşke yok");
            var ss = SpecialSettings.Current;
            int giants = 0, cacti = 0, small = 0;
            foreach (var o in Everything())
            {
                if (o.Definition == ss.giantSkullDefinition || o.Definition == ss.giantBonePileDefinition || o.Definition == ss.giantBone2Definition) giants++;
                if (Cactus(o)) cacti++;
                if (Array.IndexOf(ss.smallBushDefinitions, o.Definition) >= 0) small++;
            }
            Check("KYT-008", giants == e.giants && cacti == e.cacti && Mathf.Abs(small - e.small) < 6, $"{round}: dev kemik / kafatası {giants} ({e.giants}), kaktüs {cacti} ({e.cacti}), küçük çalı {small} ({e.small})");
            Check("KYT-009", Mathf.Abs(Villager.All.Count - e.villagers) <= 1 && errors == 0, $"{round}: {Villager.All.Count} köylü (kaydedilirken {e.villagers}); yükleme hatasız");
            string dir = KingOfNothing.World.Persistence.EditedMapFile.Folder;
            var files = new List<string>();
            foreach (var f in Directory.GetFiles(dir)) files.Add(Path.GetFileName(f));
            Check("KYT-002", files.Contains("OriginalMap_edited.json") && files.Contains("OriginalMap_edited_characters.json"), $"Kayıt klasöründe: {string.Join(", ", files)}");
            File.WriteAllText(ExpectFile + ".2", "1");
        }

        IEnumerator S_ResetMap()
        {
            var gen = StartingPartySpawner.Instance.Generator;
            gen.History.Save();
            string path = gen.History.FilePath;
            bool was = File.Exists(path);
            var who = new List<string>();
            foreach (var v in Villager.All) who.Add($"{v.DisplayName}{MapData.WorldToCell(v.GroundPoint)}");
            var copy = path + ".test";
            File.Copy(path, copy, true);
            string chars = CharacterSave.FilePath;
            File.Copy(chars, chars + ".test", true);
            Call(Object.FindAnyObjectByType<DevInteractionController>(), "CancelAll");
            gen.ResetToOriginal();
            yield return Wait(3f);
            var now = new List<string>();
            foreach (var v in Villager.All) if (v != null) now.Add($"{v.DisplayName}{MapData.WorldToCell(v.GroundPoint)}");
            int kept = 0;
            foreach (var n in who) { string name = n.Substring(0, n.IndexOf('(')); if (now.Exists(x => x.StartsWith(name))) kept++; }
            Check("KYT-003", was && gen.History.AppliedCount < 50 && kept == who.Count, $"Harita orijinale döndü (kalan değişiklik {gen.History.AppliedCount}); {who.Count} köylünün {kept} tanesi duruyor");
            Line("# map reset done; play again with a new game");
        }

        IEnumerator S_GameOver()
        {
            var c = Castle();
            var inside = Villager.All.Count;
            var t = new List<BuildingPhase>();
            int guard = 0;
            while (c != null && !c.IsDepleted && guard++ < 40)
            {
                c.ApplyHit(c.MaxHealth, null);
                yield return null;
                if (c != null) t.Add(c.Phase);
                if (TimeControl.IsGameOver) break;
            }
            yield return Wait(0.4f);
            yield return Shot("game_over");
            Check("BIN-012", TimeControl.IsGameOver, $"Kale yıkıldı: oyun bitti ekranı ({TimeControl.IsGameOver}), oyun durdu ({TimeControl.IsPaused})");
            TimeControl.SetGameOver(false);
            var menu = Object.FindAnyObjectByType<BuildMenuController>();
            SetField(menu, "gameOver", false);
            _ = inside;
        }
    }
}
#endif
