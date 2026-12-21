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
        class State
        {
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
            };
            CharacterSave.NewGameStarted += () =>
            {
                RemoveWorldObjects();
                st = new State();
                // the beings of the old world go with it
                foreach (var m in MercyBeing.AllMercy.ToArray()) if (m != null) UnityEngine.Object.Destroy(m.gameObject);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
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

        /// <summary>Something the start of a new world put down (the castle): a newer world takes it away.</summary>
        public static void TrackStart(WorldObject o) => Track(o);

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
            PlaceSkulls(map, start);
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
            BuildingDefinition bridgeH = null, bridgeV = null;
            foreach (var d in map.Gameplay.buildMenu)
            {
                if (d == null) continue;
                if (d.isBridge)
                {
                    if (d.Footprint.x >= d.Footprint.y) bridgeH = bridgeH ?? d;
                    else bridgeV = bridgeV ?? d;
                    continue;
                }
                if (d.destroyedHealth > 0 && d.buildingType != BuildingType.Castle && d.buildingType != BuildingType.Bridge && !d.UsesPlaceholder) defs.Add(d);
            }
            int count = Mathf.Max(0, Mathf.RoundToInt(Roll(s.ruins) * Mathf.Max(0f, s.ruinCountMultiplier)));
            float far = MaxDistance(map) * 0.6f;
            var taken = new List<RectInt>();
            for (int k = 0; k < count && defs.Count > 0; k++)
            {
                if (!FindPoint(map, start, s.ruinMinDistance, far, 14f, out var center)) continue;
                int level = 1 + rng.Next(3);
                float spread = 4f + level * 2.5f;
                int wanted = Mathf.Max(1, Roll(level == 1 ? s.ruinLevel1 : level == 2 ? s.ruinLevel2 : s.ruinLevel3));
                var placed = new List<Building>();
                for (int i = 0; i < wanted; i++)
                {
                    var def = defs[rng.Next(defs.Count)];
                    Vector2Int cell = default;
                    bool found = false;
                    for (int t = 0; t < 40 && !found; t++)
                    {
                        var p = center + new Vector2(Next(-1f, 1f), Next(-1f, 1f)) * spread;
                        cell = MapData.WorldToCell(p) - new Vector2Int(def.Footprint.x / 2, 0);
                        found = SitePlacement.Fits(map, def, cell, s.ruinEdgeDistance, taken);
                    }
                    if (!found) continue;
                    SitePlacement.ClearFootprint(map, def, cell);
                    var b = Track(WorldObjectFactory.Create(def, cell, Vector2.zero, null, map)) as Building;
                    if (b == null) continue;
                    taken.Add(SitePlacement.Room(def, cell));
                    placed.Add(b);
                }
                if (placed.Count == 0) continue;
                // destroyed ones: at least one, so the place has to be won back
                bool anyRuined = false;
                foreach (var b in placed)
                    if (Next(0f, 1f) < s.ruinDestroyedShare && b.SetRuined()) anyRuined = true;
                if (!anyRuined) placed[rng.Next(placed.Count)].SetRuined();
                float radius = spread + 3f;
                WorldFeatures.Add(FeatureKeys.Ruin, "Terk Edilmiş Yerleşke", center, radius);
                AbandonedKingdoms.Add(center, radius, placed);
                // by the water: a bridge across a narrow water, or a short pier (whole or broken)
                if (bridgeH != null && bridgeV != null) PlaceWaterside(map, center, radius + 4f, bridgeH, bridgeV);
                // a goblin camp near some abandoned kingdoms
                if (rng.Next(20) + 1 >= s.ruinCampMin && FindPoint(map, center, 12f, 25f, 8f, out var campAt))
                    GoblinCamps.Create(campAt, Mathf.Max(1, Roll(new DiceSpec(1, 4, 1))), rng);
            }
        }

        static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        /// <summary>
        /// Bridges only stand over water: near an abandoned place by the water either a bridge across a narrow water
        /// (land on both sides, at most ruinBridgeMaxCells of water) or a short pier going out from the shore. Some of
        /// them are broken (repairable).
        /// </summary>
        static void PlaceWaterside(MapData map, Vector2 center, float radius, BuildingDefinition bridgeH, BuildingDefinition bridgeV)
        {
            var s = S;
            if (Next(0f, 1f) > s.ruinWatersideChance) return;
            var c0 = MapData.WorldToCell(center);
            int r = Mathf.CeilToInt(radius);
            // shore cells: land with water right next to it
            var shores = new List<(Vector2Int cell, Vector2Int dir)>();
            for (int y = c0.y - r; y <= c0.y + r; y++)
            for (int x = c0.x - r; x <= c0.x + r; x++)
            {
                var c = new Vector2Int(x, y);
                if (!map.InBounds(c) || !map.IsLand(c)) continue;
                foreach (var d in Sides)
                    if (map.InBounds(c + d) && map.IsWater(c + d)) shores.Add((c, d));
            }
            if (shores.Count == 0) return;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var (shore, dir) = shores[rng.Next(shores.Count)];
                var def = dir.x != 0 ? bridgeH : bridgeV;
                int length = Mathf.Max(1, Mathf.Max(def.Footprint.x, def.Footprint.y));
                // how much water lies ahead (until land or the limit)
                int water = 0;
                bool across = false;
                for (int i = 1; i <= s.ruinBridgeMaxCells + 1; i++)
                {
                    var c = shore + dir * i;
                    if (!map.InBounds(c)) break;
                    if (map.IsLand(c)) { across = i > 1; break; }
                    water++;
                }
                int pieces = across ? Mathf.CeilToInt(water / (float)length) : Mathf.Min(rng.Next(1, 3), water / length);
                if (pieces <= 0 || pieces > 3) continue;
                var cells = new List<Vector2Int>();
                bool free = true;
                for (int p = 0; p < pieces && free; p++)
                {
                    // the first water cell of this piece; a piece going left / down starts at its far end
                    var first = shore + dir * (1 + p * length);
                    var origin = dir.x > 0 || dir.y > 0 ? first : first + dir * (length - 1);
                    var area = new RectInt(origin, def.Footprint);
                    var found = new List<WorldObject>();
                    map.CollectObjects(area, found);
                    if (found.Count > 0) free = false;
                    // a pier stands over water only
                    if (!across)
                        for (int y = area.yMin; y < area.yMax; y++)
                        for (int x = area.xMin; x < area.xMax; x++)
                            if (!map.InBounds(new Vector2Int(x, y)) || map.IsLand(new Vector2Int(x, y))) free = false;
                    cells.Add(origin);
                }
                if (!free) continue;
                bool broken = Next(0f, 1f) < s.ruinBridgeBrokenShare;
                foreach (var origin in cells)
                {
                    var o = Track(WorldObjectFactory.Create(def, origin, Vector2.zero, null, map));
                    if (broken && o is Building b && Next(0f, 1f) < 0.6f) b.SetRuined();
                }
                return;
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
            var bones = new List<SpawnableDefinition>();
            if (s.giantBonePileDefinition != null) bones.Add(s.giantBonePileDefinition);
            if (s.giantBone2Definition != null) bones.Add(s.giantBone2Definition);
            if (bones.Count == 0) return;
            int count = Roll(s.giantBonePiles);
            for (int i = 0; i < count; i++)
            {
                var def = bones[rng.Next(bones.Count)];
                if (FindPoint(map, start, 25f, far, 10f, out var p, null, 300, def.Footprint))
                {
                    Track(WorldObjectFactory.Create(def, MapData.WorldToCell(p), Vector2.zero, null, map));
                    WorldFeatures.Add(FeatureKeys.GiantBonePile, "Dev Kemik", p, 2f);
                }
            }
            // The Giant Bone Field: one place made only of giant bones
            if (!FindPoint(map, start, s.boneFieldMinDistance, far, s.boneFieldRadius + 10f, out var field, null, 400)) return;
            WorldFeatures.Add(FeatureKeys.BoneField, "Dev Kemik Mezarlığı", field, s.boneFieldRadius);
            int wanted = Mathf.Max(5, Roll(s.boneFieldBones));
            int placed = 0;
            for (int t = 0; t < wanted * 30 && placed < wanted; t++)
            {
                var def = bones[rng.Next(bones.Count)];
                var p = field + new Vector2(Next(-1f, 1f), Next(-1f, 1f)) * s.boneFieldRadius;
                var c = MapData.WorldToCell(p);
                var area = new RectInt(c, def.Footprint);
                if (!map.InBounds(c) || !map.InBounds(c + def.Footprint) || map.IsAreaBlocked(area)) continue;
                // a cell of room around every bone (they never overlap)
                var around = new List<WorldObject>();
                map.CollectObjects(new RectInt(c.x - 1, c.y - 1, def.Footprint.x + 2, def.Footprint.y + 2), around);
                if (around.Exists(o => o != null && o.Definition != null && (o.Definition.Kind == WorldObjectKind.Bone || o.Definition.Kind == WorldObjectKind.Skull))) continue;
                Track(WorldObjectFactory.Create(def, c, Vector2.zero, null, map));
                placed++;
            }
        }

        /// <summary>Small skulls with up to three bones (Bone1 / Bone2) one cell around them, all over the land.</summary>
        static void PlaceSkulls(MapData map, Vector2 start)
        {
            var s = S;
            var skull = CharacterSettings.Current.skull;
            if (skull == null || skull.UsesPlaceholder) return;
            int n = Roll(s.skullSpots);
            float far = MaxDistance(map) * 0.7f;
            for (int i = 0; i < n; i++)
            {
                if (!FindPoint(map, start, 12f, far, 6f, out var p, null, 200)) continue;
                var c = MapData.WorldToCell(p);
                Track(WorldObjectFactory.Create(skull, c, Vector2.zero, null, map));
                if (s.smallBones == null || s.smallBones.Length == 0) continue;
                int bones = rng.Next(0, 4);
                for (int b = 0; b < bones; b++)
                {
                    var bone = s.smallBones[rng.Next(s.smallBones.Length)];
                    if (bone == null) continue;
                    var at = c + new Vector2Int(rng.Next(-1, 2), rng.Next(-1, 2));
                    if (at == c || !map.InBounds(at) || !map.IsLand(at) || map.GetObjectAt(at) != null) continue;
                    Track(WorldObjectFactory.Create(bone, at, Vector2.zero, null, map));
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
    }
}
