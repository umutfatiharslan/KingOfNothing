using System.Collections.Generic;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// Any small thing a character can carry goes into the two inventory slots (a stack of at most ten of the same
    /// item in a slot): food, wood, gold, stones, coins, bones... Taken from a pile on the ground ("Al"), put down
    /// again ("Yere bırak"), stocked in the nearest store that takes it ("Depoya koy") or eaten when he is hungry.
    /// While something is in the slots the pawn carries it like the load of his last work.
    /// </summary>
    public static class Pockets
    {
        /// <summary>A pile on the ground that fits in the slots (no buildings, giant bones or big things).</summary>
        public static bool CanTake(WorldObject o)
        {
            if (o == null || o.IsCarried || o.Definition == null || !o.MovableByCharacters) return false;
            if (o.Footprint != Vector2Int.one || o.Definition.name.Contains("Giant")) return false;
            var kind = o.Definition.Kind;
            return kind == WorldObjectKind.Item || kind == WorldObjectKind.Bone || kind == WorldObjectKind.Skull
                || (o is ResourceNode node && node.IsCollectable);
        }

        /// <summary>Walks to the pile and takes as much of it as fits.</summary>
        public static UnitJob TakeJob(WorldObject pile) =>
            new ReachJob(pile.GroundPoint, "Envanterine alıyor", v => Take(v, pile), true);

        public static int Take(Villager v, WorldObject pile)
        {
            if (v == null || pile == null || pile.IsCarried || pile.Definition == null) return 0;
            string id = pile.Definition.name;
            int n = Mathf.Min(pile.Amount, v.RoomFor(id));
            if (n <= 0)
            {
                v.Say(PH.SymCross, 0.5f);
                return 0;
            }
            v.AddStack(id, n);
            if (n >= pile.Amount) pile.Remove();
            else pile.AddAmount(-n);
            BodyLanguage.Play(v, BodyCue.Crouch, 0.8f, true);
            return n;
        }

        /// <summary>The whole slot is put on the ground at his feet.</summary>
        public static bool DropHere(Villager v, InventoryItem item)
        {
            var def = item != null ? ItemNames.Definition(item.id) : null;
            var map = MapData.Instance;
            if (v == null || def == null || map == null || !map.IsReady) return false;
            int count = item.Count;
            if (!v.RemoveItem(item)) return false;
            ItemDropper.Drop(new List<DropEntry> { new DropEntry(def, count) },
                new RectInt(MapData.WorldToCell(v.transform.position), Vector2Int.one), null, map);
            return true;
        }

        /// <summary>The nearest working store that takes this item, or null.</summary>
        public static Building StoreFor(Villager v, InventoryItem item)
        {
            var stored = StockLootJob.StoredItemOf(item != null ? ItemNames.Definition(item.id) : null);
            if (v == null || stored == null) return null;
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || !b.IsUsable || !b.AcceptsItem(stored)) continue;
                float d = Vector2.Distance(v.transform.position, b.GroundPoint);
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>Walks to the store and stocks what fits there.</summary>
        public static void Stock(Villager v, InventoryItem item)
        {
            var store = StoreFor(v, item);
            if (store == null || v == null || v.Movement == null || v.Movement.Worker == null) return;
            var stored = StockLootJob.StoredItemOf(ItemNames.Definition(item.id));
            v.Movement.Worker.Assign(new ReachJob(store.GroundPoint + new Vector2(0f, -0.6f), "Depoya götürüyor", who =>
            {
                if (!store.IsUsable) return;
                int put = store.Stock(stored, item.Count, who);
                if (put > 0) who.TakeFrom(item, put);
            }, true));
        }
    }
}
