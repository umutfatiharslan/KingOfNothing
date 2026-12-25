using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Goblins;
using KingOfNothing.Special;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Generation;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// Where a new game starts: a different place every new world, fair for the player - dry open land in a friendly
    /// biome, away from the edge of the map and from the goblins, with trees and stone in reach. The Castle is put
    /// there at once (finished, in the player's colour); the camera and the first villagers start at its door.
    /// All numbers are in GameplaySettings (Start of the game).
    /// </summary>
    public static class StartSite
    {
        /// <summary>Puts the Castle down for a new world and returns the point the villagers start at.</summary>
        public static Vector2 PlaceCastle(int seed)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return Settlement.Center;
            var castleDef = CastleDefinition(map);
            // the castles of an older world go away (there is only one)
            foreach (var b in new List<Building>(Building.All))
                if (b != null && b.Type == BuildingType.Castle) b.Remove();
            if (castleDef == null) return Settlement.Center;

            var rng = new System.Random(seed ^ 0x5EED);
            var g = map.Gameplay;
            Vector2Int best = new Vector2Int(-1, -1);
            float bestScore = float.MinValue;
            int candidates = Mathf.Max(1, g.startCandidates);
            for (int i = 0; i < g.startTries; i++)
            {
                var c = new Vector2Int(rng.Next(g.startEdgeDistance, Mathf.Max(g.startEdgeDistance + 1, map.Width - g.startEdgeDistance)),
                                       rng.Next(g.startEdgeDistance, Mathf.Max(g.startEdgeDistance + 1, map.Height - g.startEdgeDistance)));
                if (!Friendly(map, c) || !SitePlacement.Fits(map, castleDef, c, g.startEdgeDistance)) continue;
                if (NearGoblins(MapData.CellCenter(c), g.startGoblinDistance)) continue;
                int trees = Count(map, c, g.startTreeRadius, o => o is TreeResource);
                int stones = Count(map, c, g.startStoneRadius, o => o.Definition != null &&
                    (o.Definition.Kind == WorldObjectKind.Stone || o.Definition.Kind == WorldObjectKind.GoldStone));
                if (trees < g.startMinTrees || stones < g.startMinStones) continue;
                // a little randomness so the start is never the same, but no corner far from everything
                float score = Mathf.Min(trees, g.startMinTrees * 3) + Mathf.Min(stones, g.startMinStones * 3) * 2f + (float)rng.NextDouble() * 10f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
                if (--candidates <= 0) break;
            }
            if (best.x < 0)
            {
                // nothing fair found: the map's own start, cleared
                var spawner = StartingPartySpawner.Instance;
                var fallback = spawner != null && spawner.Generator != null ? spawner.Generator.StartCell : new Vector2Int(map.Width / 2, map.Height / 2);
                best = fallback - new Vector2Int(castleDef.Footprint.x / 2, 0);
                var found = new List<WorldObject>();
                map.CollectObjects(SitePlacement.Room(castleDef, best), found);
                foreach (var o in found) if (o != null && !(o is Building)) o.Remove();
                Debug.LogWarning("[StartSite] No fair start found: the castle stands at the map's start.");
            }
            SitePlacement.ClearFootprint(map, castleDef, best);
            var castle = WorldObjectFactory.Create(castleDef, best, Vector2.zero, null, map) as Building;
            if (castle == null) return MapData.CellCenter(best);
            WorldFeatureGenerator.TrackStart(castle);
            Debug.Log($"[StartSite] The castle stands at {best}.");
            // the first stores: bread enough for the first days
            var characters = KingOfNothing.Characters.CharacterSettings.Current;
            if (characters != null && characters.bread != null && characters.startingBread > 0)
            {
                int stocked = castle.Stock(characters.bread, characters.startingBread);
                Debug.Log($"[StartSite] {stocked} {characters.bread.DisplayName} put in the castle.");
            }
            return castle.DoorPoint + Vector2.down * 1.2f;
        }

        static BuildingDefinition CastleDefinition(MapData map)
        {
            foreach (var d in map.Gameplay.buildMenu)
                if (d != null && d.buildingType == BuildingType.Castle) return d;
            return null;
        }

        static bool Friendly(MapData map, Vector2Int c)
        {
            var b = map.GetBiome(c);
            return b == null || (b.Tags & (BiomeTags.Wet | BiomeTags.Arid | BiomeTags.Rocky)) == 0;
        }

        static bool NearGoblins(Vector2 p, float distance)
        {
            float d2 = distance * distance;
            foreach (var g in Goblin.All)
                if (g != null && ((Vector2)g.transform.position - p).sqrMagnitude < d2) return true;
            foreach (var s in GoblinStructure.All)
                if (s != null && (s.GroundPoint - p).sqrMagnitude < d2) return true;
            // the camps of the world, also the sleeping ones (never right next to the kingdom)
            float camp = Mathf.Max(distance, SpecialSettings.Current.campMinStartDistance);
            foreach (var c in GoblinCamps.AllCamps)
                if (c != null && !c.destroyed && (c.Center - p).sqrMagnitude < camp * camp) return true;
            return false;
        }

        static readonly List<WorldObject> Found = new List<WorldObject>();

        static int Count(MapData map, Vector2Int c, int radius, System.Predicate<WorldObject> match)
        {
            Found.Clear();
            map.CollectObjects(new RectInt(c.x - radius, c.y - radius, radius * 2 + 1, radius * 2 + 1), Found);
            int n = 0;
            foreach (var o in Found) if (o != null && match(o)) n++;
            return n;
        }
    }
}
