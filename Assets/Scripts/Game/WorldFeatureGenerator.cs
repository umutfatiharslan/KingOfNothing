using System;
using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Lore;
using KingOfNothing.Special;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Features;
using KingOfNothing.World.Generation;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// What a new world gets besides the map (Harita ve Dünya, Goblinler, Hayvanlar ve Bitkiler, Gifts of the Gods),
    /// rolled once from the world seed when a new game starts and saved with the game: abandoned kingdoms and ruins,
    /// giant skulls and bone piles, Night Lantern beds, the Gruk Dictionary near the start, goblin camps, the Last
    /// Judgement's convoy, the Red Lake and its Mother, the exploration zones, the First Death's Scream, the Forest
    /// Piper's woods, the Stray Warriors, the Mercy of the God, the Ancient Giant White Sheep and the Sheep's Pleas.
    /// Distances are measured from the Castle.
    /// </summary>
    public static class WorldFeatureGenerator
    {
        [Serializable]
        public class RuinSiteData
        {
            public float x, y;
            public string definition;
            public bool looted;
            public int settlement;
        }

        [Serializable]
        class State
        {
            public List<RuinSiteData> sites = new List<RuinSiteData>();
            public List<int> enteredSettlements = new List<int>();
            public List<float> settlementCenters = new List<float>();
            // map objects this world put down (ruins, bones, lanterns, the Gruk scroll): a new game takes them away
            public List<PlacedObject> objects = new List<PlacedObject>();
        }

        [Serializable]
        class PlacedObject
        {
            public int uid;
            public int x, y;
        }

        static State st = new State();
        static bool hooked;
        static readonly List<RuinSite> live = new List<RuinSite>();
        static readonly List<Vector2> used = new List<Vector2>();
        static System.Random rng;

        static SpecialSettings S => SpecialSettings.Current;
        static GoblinSettings G => GoblinSettings.Current;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            WorldFeatures.Loaded += Populate;
            CharacterSave.Saving += data => data.Set("worldGen", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("worldGen");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                RebuildSites();
            };
            CharacterSave.NewGameStarted += () =>
            {
                RemoveWorldObjects();
                st = new State();
                RebuildSites();
                // the beings of the old world go with it
                foreach (var m in MercyBeing.AllMercy.ToArray()) if (m != null) UnityEngine.Object.Destroy(m.gameObject);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            live.Clear();
            used.Clear();
        }

        /// <summary>Recreates what is not saved on the map: the Mercy of the God from their places.</summary>
        static void Populate()
        {
            foreach (var p in WorldFeatures.FindAll(FeatureKeys.Mercy))
                MercyBeing.Create((MercyKind)Mathf.Clamp(p.index, 0, 2), p.Center);
        }

        /// <summary>The map objects of the previous world go with it (the edited map would keep them otherwise).</summary>
        static void RemoveWorldObjects()
        {
            var map = MapData.Instance;
            if (map == null || st == null || st.objects == null) return;
            foreach (var p in st.objects)
            {
                // the same id on the same cell: the very object (ids can be given again after a map reset)
                var o = p != null ? map.FindObject(p.uid) : null;
                if (o != null && o.Cell.x == p.x && o.Cell.y == p.y) o.Remove();
            }
            st.objects.Clear();
        }

        static readonly string[] MercyNames = { "Sessizlik", "Körlük", "Sağırlık" };

        static T Track<T>(T o) where T : WorldObject
        {
            if (o != null) st.objects.Add(new PlacedObject { uid = o.Uid, x = o.Cell.x, y = o.Cell.y });
            return o;
        }

        // ------------------------------------------------------------------ generation

        public static void Generate(int seed)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            Ensure();
            rng = new System.Random(seed);
            used.Clear();
            WorldFeatures.Clear();
            var start = Settlement.Center;
            used.Add(start);
            var s = S;

            PlaceZones(map, start);
            PlaceRuins(map, start);
            PlaceBones(map, start);
            PlaceLanterns(map, start);
            PlaceGruk(map, start);
            PlaceCamps(map, start);
            PlaceBosses(map, start);
            PlaceStrays(map, start);
            PlaceMercy(map, start);
            PlaceSheep(map, start);

            WorldFeatures.MarkGenerated();
            WorldFeatures.NotifyLoaded();
        }

        // ------------------------------------------------------------------ helpers

        static float Next(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static int Roll(DiceSpec d) => d.Roll(rng);

        static float MaxDistance(MapData map) => Mathf.Sqrt(map.Width * map.Width + map.Height * map.Height);

        /// <summary>A free land point at a distance from the start (cells), away from other features.</summary>
        static bool FindPoint(MapData map, Vector2 from, float minDist, float maxDist, float spacing, out Vector2 point,
            Func<Vector2Int, bool> extra = null, int tries = 300, Vector2Int? footprint = null)
        {
            var fp = footprint ?? Vector2Int.one;
            for (int i = 0; i < tries; i++)
            {
                float a = Next(0f, Mathf.PI * 2f);
                float d = Next(minDist, Mathf.Max(minDist + 1f, maxDist));
                var p = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                var c = MapData.WorldToCell(p);
                if (!map.InBounds(c) || !map.InBounds(c + fp) || !map.IsLand(c) || !map.IsWalkable(c)) continue;
                if (map.IsAreaBlocked(new RectInt(c, fp))) continue;
                if (extra != null && !extra(c)) continue;
                bool near = false;
                foreach (var u in used)
                    if ((u - p).sqrMagnitude < spacing * spacing) { near = true; break; }
                if (near) continue;
                point = MapData.CellCenter(c);
                used.Add(point);
                return true;
            }
            point = from;
            return false;
        }

        static bool HasTag(MapData map, Vector2Int c, BiomeTags tag)
        {
            var b = map.GetBiome(c);
            return b != null && (b.Tags & tag) != 0;
        }

        static int TreesAround(MapData map, Vector2Int c, int r)
        {
            var list = new List<WorldObject>();
            map.CollectObjects(new RectInt(c.x - r, c.y - r, r * 2, r * 2), list);
            int n = 0;
            foreach (var o in list) if (o is TreeResource) n++;
            return n;
        }

        // ------------------------------------------------------------------ places

        static void PlaceZones(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map) * 0.6f;
            void Zone(string key, string name, float radius, Func<Vector2Int, bool> extra = null)
            {
                if (FindPoint(map, start, s.zoneMinDistance, far, radius + 12f, out var p, extra) ||
                    FindPoint(map, start, s.zoneMinDistance, far, radius + 12f, out p))
                    WorldFeatures.Add(key, name, p, radius);
            }
            Zone(FeatureKeys.SilverWillow, "Gümüş Söğütlü Pınar", s.zoneRadius);
            Zone(FeatureKeys.PurplePlain, "Mor Taçlı Ova", s.plainRadius, c => HasTag(map, c, BiomeTags.Grassland));
            Zone(FeatureKeys.SealedJars, "Mühürlü Küpler Vadisi", s.zoneRadius);
            Zone(FeatureKeys.HillOfTheLiving, "Yaşayanların Tepesi", s.zoneRadius);
            // the jars of the valley
            var valley = WorldFeatures.Find(FeatureKeys.SealedJars);
            if (valley != null)
            {
                int jars = Mathf.Max(1, Roll(s.jarCount));
                for (int i = 0; i < jars; i++)
                {
                    var p = valley.Center + new Vector2(Next(-1f, 1f), Next(-1f, 1f)) * (valley.radius - 1f);
                    WorldFeatures.Add(FeatureKeys.Jar, "Mühürlü Küp", p, 0.5f);
                }
            }
            // The First Death's Scream: rocky land, far away
            if (FindPoint(map, start, s.screamMinDistance, far, s.screamRadius + 10f, out var scream, c => HasTag(map, c, BiomeTags.Rocky)) ||
                FindPoint(map, start, s.screamMinDistance, far, s.screamRadius + 10f, out scream))
            {
                WorldFeatures.Add(FeatureKeys.FirstDeathScream, "İlk Ölümün Çığlığı", scream, s.screamRadius);
                // the First Silence lies in its middle
                Track(ScrollObject.Spawn(ScrollDatabase.FirstSilence, scream));
            }
            // The Forest Piper's woods: deep forest, never in the Purple Plain
            var plain = WorldFeatures.Find(FeatureKeys.PurplePlain);
            int pipers = Mathf.Max(1, Roll(s.piperZones));
            for (int i = 0; i < pipers; i++)
            {
                if (FindPoint(map, start, s.zoneMinDistance, far, s.piperZoneSize, out var p,
                        c => TreesAround(map, c, 6) >= 8 && (plain == null || !plain.Contains(MapData.CellCenter(c))), 400))
                    WorldFeatures.Add(FeatureKeys.ForestPiper, "Ormanın Kavalcısı", p, s.piperZoneSize * 0.5f);
            }
        }

        static void PlaceRuins(MapData map, Vector2 start)
        {
            var s = S;
            var defs = new List<BuildingDefinition>();
            foreach (var d in map.Gameplay.buildMenu)
                if (d != null && d.destroyedHealth > 0 && d.buildingType != BuildingType.Castle && !d.UsesPlaceholder) defs.Add(d);
            int count = Mathf.Max(0, Roll(s.ruins));
            float far = MaxDistance(map) * 0.55f;
            for (int k = 0; k < count; k++)
            {
                if (!FindPoint(map, start, s.ruinMinDistance, far, 14f, out var center)) continue;
                int level = 1 + rng.Next(3);
                int buildings = Mathf.Max(1, Roll(level == 1 ? s.ruinLevel1 : level == 2 ? s.ruinLevel2 : s.ruinLevel3));
                int settlement = st.settlementCenters.Count / 2;
                st.settlementCenters.Add(center.x);
                st.settlementCenters.Add(center.y);
                WorldFeatures.Add(FeatureKeys.Ruin, "Harabe", center, 6f + level * 2f);
                for (int i = 0; i < buildings && defs.Count > 0; i++)
                {
                    var def = defs[rng.Next(defs.Count)];
                    var fp = def.Footprint;
                    Vector2 p = center;
                    bool found = false;
                    for (int t = 0; t < 30 && !found; t++)
                    {
                        p = center + new Vector2(Next(-1f, 1f), Next(-1f, 1f)) * (4f + level * 2.5f);
                        var c = MapData.WorldToCell(p);
                        found = map.InBounds(c) && map.InBounds(c + fp) && map.CanPlaceStructure(new RectInt(c, fp));
                    }
                    if (!found) continue;
                    var cell = MapData.WorldToCell(p);
                    if (Next(0f, 1f) < s.ruinDestroyedShare)
                    {
                        // destroyed: a real building in ruins (it can be repaired and becomes the kingdom's)
                        var o = Track(WorldObjectFactory.Create(def, cell, Vector2.zero, null, map));
                        if (o is Building b && !b.SetRuined()) b.Remove();
                    }
                    else
                    {
                        var site = new RuinSiteData { x = p.x, y = p.y, definition = def.name, settlement = settlement };
                        st.sites.Add(site);
                        SpawnSite(site);
                        // an intact building blocks the cells like a building
                    }
                }
                // a goblin camp near some abandoned kingdoms
                if (rng.Next(20) + 1 >= s.ruinCampMin && FindPoint(map, center, 12f, 25f, 8f, out var campAt))
                    GoblinCamps.Create(campAt, Mathf.Max(1, Roll(new DiceSpec(1, 4, 1))), rng);
            }
        }

        static void PlaceBones(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map) * 0.6f;
            if (s.giantSkullDefinition != null)
            {
                int n = Roll(s.giantSkulls);
                for (int i = 0; i < n; i++)
                    if (FindPoint(map, start, 30f, far, 10f, out var p, null, 300, s.giantSkullDefinition.Footprint))
                    {
                        Track(WorldObjectFactory.Create(s.giantSkullDefinition, MapData.WorldToCell(p), Vector2.zero, null, map));
                        WorldFeatures.Add(FeatureKeys.GiantSkull, "Dev Kafatası", p, 2f);
                    }
            }
            if (s.giantBonePileDefinition != null)
            {
                int n = Roll(s.giantBonePiles);
                for (int i = 0; i < n; i++)
                    if (FindPoint(map, start, 25f, far, 10f, out var p, null, 300, s.giantBonePileDefinition.Footprint))
                    {
                        Track(WorldObjectFactory.Create(s.giantBonePileDefinition, MapData.WorldToCell(p), Vector2.zero, null, map));
                        WorldFeatures.Add(FeatureKeys.GiantBonePile, "Dev Kemik Yığını", p, 2f);
                    }
            }
        }

        static void PlaceLanterns(MapData map, Vector2 start)
        {
            var s = S;
            if (s.lanternDefinitions == null || s.lanternDefinitions.Length == 0) return;
            var plain = WorldFeatures.Find(FeatureKeys.PurplePlain);
            int beds = Roll(s.lanternBeds);
            for (int i = 0; i < beds; i++)
            {
                if (!FindPoint(map, start, s.lanternMinDistance, 90f, 8f, out var bed, c => plain == null || !plain.Contains(MapData.CellCenter(c)))) continue;
                WorldFeatures.Add(FeatureKeys.LanternBed, "Gece Kandili", bed, 3f);
                int flowers = Mathf.Max(1, Roll(s.lanternFlowers));
                for (int f = 0; f < flowers; f++)
                {
                    var def = s.lanternDefinitions[rng.Next(s.lanternDefinitions.Length)];
                    if (def == null) continue;
                    for (int t = 0; t < 10; t++)
                    {
                        var c = MapData.WorldToCell(bed + new Vector2(Next(-2f, 2f), Next(-2f, 2f)));
                        if (!map.InBounds(c) || !map.IsLand(c) || map.IsAreaBlocked(new RectInt(c, def.Footprint))) continue;
                        Track(WorldObjectFactory.Create(def, c, Vector2.zero, null, map));
                        break;
                    }
                }
            }
        }

        static void PlaceGruk(MapData map, Vector2 start)
        {
            var s = S;
            float d = Mathf.Max(3f, Roll(s.grukDistance));
            if (FindPoint(map, start, d - 1f, d + 1f, 2f, out var p, null, 200) || FindPoint(map, start, d - 3f, d + 4f, 1f, out p))
            {
                Track(ScrollObject.Spawn(s.grukScroll, p));
                WorldFeatures.Add(FeatureKeys.GruksDictionary, "Gruk Sözlüğü", p, 1f);
            }
        }

        static void PlaceCamps(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map) * 0.7f;
            void Camps(DiceSpec count, float minDistance, int housesMin, int housesMax)
            {
                int n = Roll(count);
                for (int i = 0; i < n; i++)
                    if (FindPoint(map, start, minDistance, far, 25f, out var p))
                        GoblinCamps.Create(p, rng.Next(housesMin, housesMax + 1), rng);
            }
            Camps(s.campsSmall, s.campsSmallDistance, 2, 5);
            Camps(s.campsOba, s.campsObaDistance, G.obaAtHouses, G.obaAtHouses + 5);
            Camps(s.campsGreat, s.campsGreatDistance, G.greatObaAtHouses, G.greatObaAtHouses + 7);
        }

        static void PlaceBosses(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map) * 0.7f;
            if (FindPoint(map, start, s.lastJudgementDistance, far, 20f, out var lj, c => HasTag(map, c, BiomeTags.Grassland)) ||
                FindPoint(map, start, s.lastJudgementDistance, far, 20f, out lj))
            {
                LastJudgement.Spawn(lj);
                WorldFeatures.Add(FeatureKeys.LastJudgement, "Son Yargı", lj, 3f);
            }
            if (FindPoint(map, start, s.redLakeDistance, far, 20f, out var lake, c => HasTag(map, c, BiomeTags.Wet)) ||
                FindPoint(map, start, s.redLakeDistance, far, 20f, out lake))
            {
                WorldFeatures.Add(FeatureKeys.RedLake, "Kızıl Göl", lake, 6f);
                MotherOfRedLake.Spawn(lake);
            }
        }

        static void PlaceStrays(MapData map, Vector2 start)
        {
            var s = S;
            int n = Roll(s.strayCamps);
            for (int i = 0; i < n; i++)
                if (FindPoint(map, start, s.strayCampDistance, MaxDistance(map) * 0.5f, 15f, out var p))
                    StrayWarriors.CreateCamp(p);
        }

        /// <summary>The Mercy of the God: 10% each, in the farthest quarter of the map from the kingdom.</summary>
        static void PlaceMercy(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map);
            float farthest = 0f;
            for (int i = 0; i < 400; i++)
            {
                var c = new Vector2Int(rng.Next(2, map.Width - 2), rng.Next(2, map.Height - 2));
                if (!map.IsLand(c)) continue;
                farthest = Mathf.Max(farthest, Vector2.Distance(MapData.CellCenter(c), start));
            }
            for (int k = 0; k < 3; k++)
            {
                if (Next(0f, 1f) >= s.mercyChance) continue;
                if (!FindPoint(map, start, farthest * 0.75f, Mathf.Max(farthest, farthest * 0.75f + 5f), 30f, out var p, null, 500)) continue;
                var place = WorldFeatures.Add(FeatureKeys.Mercy, MercyNames[k], p, s.mercyFightRadius);
                place.index = k;
            }
        }

        static void PlaceSheep(MapData map, Vector2 start)
        {
            var s = S;
            float far = MaxDistance(map) * 0.6f;
            if (FindPoint(map, start, s.giantSheepDistance, far, 20f, out var g, c => HasTag(map, c, BiomeTags.Grassland)) ||
                FindPoint(map, start, s.giantSheepDistance, far, 20f, out g))
            {
                WorldFeatures.Add(FeatureKeys.GiantSheep, "Kadim Dev Beyaz Koyun", g, 6f);
                SpecialSheep.CreateGiant(g);
            }
            int pleas = Roll(s.pleasCount);
            for (int i = 0; i < pleas; i++)
                if (FindPoint(map, start, 30f, far, 15f, out var p))
                {
                    WorldFeatures.Add(FeatureKeys.SheepPleas, "Koyun", p, 1f);
                    SpecialSheep.CreatePleas(p);
                }
        }

        // ------------------------------------------------------------------ intact ruins

        static void RebuildSites()
        {
            foreach (var r in live) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            live.Clear();
            foreach (var site in st.sites) SpawnSite(site);
        }

        static void SpawnSite(RuinSiteData data)
        {
            var go = new GameObject("Ruin");
            go.transform.position = new Vector2(data.x, data.y);
            var r = go.AddComponent<RuinSite>();
            r.Setup(data, FindDefinition(data.definition));
            live.Add(r);
        }

        static BuildingDefinition FindDefinition(string name)
        {
            var map = MapData.Instance;
            if (map == null) return null;
            foreach (var d in map.Gameplay.buildMenu) if (d != null && d.name == name) return d;
            return null;
        }

        /// <summary>The first villager in an abandoned kingdom: a line in his journal.</summary>
        internal static void Entered(int settlement, Villager v)
        {
            if (st.enteredSettlements.Contains(settlement)) return;
            st.enteredSettlements.Add(settlement);
            v.AddJournal(JournalLines.Ruins);
        }
    }

    /// <summary>
    /// An intact building of an abandoned kingdom (pale grey, nobody lives there). The first villager who walks in finds
    /// what was left: 4d6+6 wood or stone, on 1d20 15+ 3d6+2 gold, on 1d20 17+ a scroll (any scroll).
    /// </summary>
    public class RuinSite : MonoBehaviour, IBookSubject
    {
        WorldFeatureGenerator.RuinSiteData data;
        SpriteRenderer sr;
        PlaceholderVisual placeholder;
        float nextCheck;
        static readonly Color Pale = new Color(0.72f, 0.72f, 0.7f, 1f);

        public void Setup(WorldFeatureGenerator.RuinSiteData site, BuildingDefinition def)
        {
            data = site;
            var frames = def != null ? def.Frames : null;
            if (frames != null && frames.Length > 0 && frames[0] != null)
            {
                sr = gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = frames[0];
                sr.color = Pale;
                transform.localScale = Vector3.one * (def != null ? def.VisualScale : 1f);
                sr.sortingOrder = MapSorting.Order(transform.position.x, transform.position.y);
            }
            else
            {
                placeholder = PlaceholderVisual.Attach(gameObject, PH.Ruin, 1f, Vector2.zero, false);
                placeholder.UpdateSorting();
            }
            BookSubjects.Add(this);
        }

        void OnDestroy() => BookSubjects.Remove(this);

        void Update()
        {
            if (data == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 1f;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || (v.GroundPoint - (Vector2)transform.position).sqrMagnitude > 9f) continue;
                WorldFeatureGenerator.Entered(data.settlement, v);
                if (!data.looted) Loot(v);
                return;
            }
        }

        void Loot(Villager v)
        {
            data.looted = true;
            var s = SpecialSettings.Current;
            var map = MapData.Instance;
            var c = CharacterSettings.Current;
            var drops = new List<DropEntry>();
            var stuff = Dice.Chance(0.5f) ? c.wood : c.stone;
            if (stuff != null) drops.Add(new DropEntry(stuff, s.ruinResources.Roll()));
            if (Dice.D20() >= s.ruinGoldMin && map != null && map.Gameplay.goldCoin != null) drops.Add(new DropEntry(map.Gameplay.goldCoin, s.ruinGold.Roll()));
            var cell = MapData.WorldToCell(transform.position);
            if (map != null && drops.Count > 0) ItemDropper.Drop(drops, new RectInt(cell, Vector2Int.one), null, map);
            if (Dice.D20() >= s.ruinScrollMin)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Ruin);
                if (n > 0) ScrollDrops.Give(n, transform.position, v);
            }
            BodyLanguage.Play(v, BodyCue.LookAround, 1.5f);
            if (sr != null) sr.color = new Color(Pale.r * 0.9f, Pale.g * 0.9f, Pale.b * 0.9f, 1f);
        }

        // ------------------------------------------------------------------ book
        public string BookTitle => "Harabe";
        public bool NeedsVisitor => false;
        public Vector2 BookAnchor => transform.position;
        public string BookPicture => PH.Ruin;
        public void OnBookOpened() { }

        public bool BookHit(Vector2 world)
        {
            Vector2 p = transform.position;
            return world.x > p.x - 1.2f && world.x < p.x + 1.2f && world.y > p.y - 0.3f && world.y < p.y + 2.2f;
        }

        public List<string> BookLines() => new List<string>
        {
            "Terk edilmiş bir krallığın ayakta kalan yapısı. Kimse yaşamıyor.",
            data != null && data.looted ? "İçinde işe yarar bir şey kalmamış." : "İçinde bir şeyler kalmış olabilir.",
        };

        public List<(string label, Action action)> BookActions()
        {
            var list = new List<(string, Action)>();
            if (data != null && !data.looted)
                list.Add(("Yağmala", () =>
                {
                    var sel = KingOfNothing.Units.SelectionManager.Instance != null ? KingOfNothing.Units.SelectionManager.Instance.Selected : null;
                    if (sel == null) return;
                    foreach (var u in sel)
                        if (u != null) u.MoveTo((Vector2)transform.position + UnityEngine.Random.insideUnitCircle);
                }));
            return list;
        }
    }
}
