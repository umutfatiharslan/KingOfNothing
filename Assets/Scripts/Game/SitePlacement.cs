using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// The building rules for things the world puts down by itself (the castle at the start, the buildings of abandoned
    /// kingdoms): the same as the player's (land under the whole footprint, nothing that blocks building in the way),
    /// plus the room the picture needs - nothing that blocks building (trees, rocks, decorations, other buildings)
    /// under the part of the picture that rises above the footprint or a cell around it, no water right next to it, and
    /// a distance from the edge of the map. Small things (grass, small bones) on the footprint are cleared away.
    /// </summary>
    public static class SitePlacement
    {
        /// <summary>Cells of the picture above the footprint (the roof of a house, the towers of a castle).</summary>
        public static int RoofCells(BuildingDefinition def)
        {
            if (def == null) return 0;
            var sprite = def.FinishedSprite;
            if (sprite == null) return 1;
            float height = sprite.bounds.size.y * Mathf.Max(0.01f, def.finishedScale);
            return Mathf.Clamp(Mathf.CeilToInt(height - def.Footprint.y), 0, 5);
        }

        /// <summary>The area the building really takes: footprint, its roof and a cell around (two below).</summary>
        public static RectInt Room(BuildingDefinition def, Vector2Int cell)
        {
            var fp = def.Footprint;
            int roof = RoofCells(def);
            return new RectInt(cell.x - 1, cell.y - 2, fp.x + 2, fp.y + roof + 3);
        }

        /// <summary>Can the world put this building here?</summary>
        public static bool Fits(MapData map, BuildingDefinition def, Vector2Int cell, int edge, IList<RectInt> taken = null) =>
            Fits(map, def, cell, edge, taken, false);

        /// <summary>
        /// Can the world put this building here if it first clears the nature in its way (trees, stumps, bushes, rocks,
        /// decorations)? Buildings, item piles, mines and special objects still block.
        /// </summary>
        public static bool FitsClearing(MapData map, BuildingDefinition def, Vector2Int cell, int edge, IList<RectInt> taken = null) =>
            Fits(map, def, cell, edge, taken, true);

        /// <summary>Natural things the world may clear away for a place it builds (never resources of value or special objects).</summary>
        public static bool IsNature(WorldObject o)
        {
            if (o == null || o is Building || o.Definition == null) return false;
            switch (o.Definition.Kind)
            {
                case WorldObjectKind.Tree:
                case WorldObjectKind.Bush:
                case WorldObjectKind.Stone:
                case WorldObjectKind.Stump:
                case WorldObjectKind.Decoration:
                case WorldObjectKind.Mushroom:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Removes the nature (IsNature) from the room of a building before the world puts it down.</summary>
        public static void ClearRoom(MapData map, BuildingDefinition def, Vector2Int cell)
        {
            var found = new List<WorldObject>();
            map.CollectObjects(Room(def, cell), found);
            foreach (var o in found)
                if (o != null && !o.IsCarried && IsNature(o)) o.Remove();
        }

        static bool Fits(MapData map, BuildingDefinition def, Vector2Int cell, int edge, IList<RectInt> taken, bool clearing)
        {
            if (map == null || def == null) return false;
            var fp = def.Footprint;
            var area = new RectInt(cell, fp);
            // away from the edge of the map
            if (cell.x < edge || cell.y < edge || area.xMax > map.Width - edge || area.yMax > map.Height - edge) return false;
            // land under the footprint and no water right next to it (never on the shore line)
            for (int y = area.yMin - 1; y < area.yMax + 1; y++)
            for (int x = area.xMin - 1; x < area.xMax + 1; x++)
            {
                var c = new Vector2Int(x, y);
                if (!map.InBounds(c) || !map.IsLand(c)) return false;
            }
            var room = Room(def, cell);
            if (taken != null)
                foreach (var t in taken)
                    if (t.Overlaps(room)) return false;
            var found = new List<WorldObject>();
            map.CollectObjects(room, found);
            foreach (var o in found)
                if (Blocks(o) && !(clearing && IsNature(o))) return false;
            return true;
        }

        /// <summary>Things a building may not stand on or overlap (trees, stones, stumps, decorations, item piles, buildings).</summary>
        public static bool Blocks(WorldObject o) =>
            o != null && (o.BlocksBuilding || o is Building || (o.Definition != null && (o.Definition.Kind == WorldObjectKind.Item ||
                o.Definition.Kind == WorldObjectKind.Decoration || o.Definition.Kind == WorldObjectKind.Tree || o.Definition.Kind == WorldObjectKind.Bush ||
                o.Definition.Kind == WorldObjectKind.Stone || o.Definition.Kind == WorldObjectKind.GoldStone || o.Definition.Kind == WorldObjectKind.Stump ||
                o.Definition.Kind == WorldObjectKind.Signpost || o.Definition.Kind == WorldObjectKind.Scarecrow || o.Definition.Kind == WorldObjectKind.Pumpkin ||
                o.Definition.Kind == WorldObjectKind.Mushroom || o.Definition.Kind == WorldObjectKind.Skull || o.Definition.Kind == WorldObjectKind.NightLantern ||
                o.Definition.Kind == WorldObjectKind.Scroll || o.Definition.Kind == WorldObjectKind.GoldMine)));

        /// <summary>Clears the small things (grass, small bones) off the footprint before the building is put down.</summary>
        public static void ClearFootprint(MapData map, BuildingDefinition def, Vector2Int cell)
        {
            var found = new List<WorldObject>();
            map.CollectObjects(new RectInt(cell, def.Footprint), found);
            foreach (var o in found)
                if (o != null && !o.IsCarried && !Blocks(o)) o.Remove();
        }
    }
}
