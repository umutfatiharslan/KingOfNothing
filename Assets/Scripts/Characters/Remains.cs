using System.Collections.Generic;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>What a dead character or goblin leaves where he fell: a skull (with the death animation) and small bones.</summary>
    public static class Remains
    {
        /// <summary>The skull falls on the spot itself; when something already lies there it comes down next to it.</summary>
        public static void LeaveSkull(Vector2 spot, MapData map)
        {
            var c = CharacterSettings.Current;
            var skull = SkullOnSpot(c.skull, spot, map);
            DeathEffect.Play(spot, skull);
            if (skull == null) Drop(c.skull, 1, spot, map);
        }

        public static void LeaveBones(int amount, Vector2 spot, MapData map) => Drop(CharacterSettings.Current.smallBone, amount, spot, map);

        static void Drop(SpawnableDefinition item, int amount, Vector2 spot, MapData map)
        {
            if (item == null || amount <= 0 || map == null) return;
            ItemDropper.Drop(new List<DropEntry> { new DropEntry(item, amount) }, new RectInt(MapData.WorldToCell(spot), Vector2Int.one), null, map);
        }

        /// <summary>Null when the cell is water or something already lies there.</summary>
        static WorldObject SkullOnSpot(SpawnableDefinition skull, Vector2 spot, MapData map)
        {
            if (skull == null || map == null || !map.IsReady) return null;
            var cell = MapData.WorldToCell(spot);
            if (!map.IsLand(cell) || map.IsAreaBlocked(new RectInt(cell, Vector2Int.one))) return null;
            var offset = spot - WorldObjectFactory.BasePoint(Vector2Int.one, cell, Vector2.zero);
            offset = new Vector2(Mathf.Clamp(offset.x, -0.45f, 0.45f), Mathf.Clamp(offset.y, -0.1f, 0.8f));
            return WorldObjectFactory.Create(skull, cell, offset, null, map, configure: o => o.Amount = 1);
        }
    }
}
