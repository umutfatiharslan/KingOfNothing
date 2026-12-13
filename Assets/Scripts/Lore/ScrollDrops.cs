using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Lore
{
    /// <summary>Where a scroll can be found (each place draws from its own categories).</summary>
    public enum ScrollSpot
    {
        TreeHollow,
        UnderStone,
        OreVein,
        GiantSkull,
        Ruin,
        GoblinHouse,
        ChiefHouse,
        Water,
        BiomeEdge,
        DeepMine,
        Jar,
        Merchant,
    }

    /// <summary>
    /// Scroll placement (Parşömenler 3.1): a felled tree, a broken stone or a dug vein 0.5% each (the Mine Chief twice
    /// as often under stones), a giant skull 50%, an intact ruin building 20%, a goblin house 15%, the chief's house 50%,
    /// the water of a Precious Catch 1%. Each place draws from its own categories, and every scroll appears only once
    /// in a world. The finder bends down and presses the paper to his chest (into his inventory when a slot is free,
    /// else it stays on the ground).
    /// </summary>
    public static class ScrollDrops
    {
        static float BaseChance(ScrollSpot spot)
        {
            switch (spot)
            {
                case ScrollSpot.TreeHollow:
                case ScrollSpot.UnderStone:
                case ScrollSpot.OreVein: return 0.005f;
                case ScrollSpot.GiantSkull: return 0.5f;
                case ScrollSpot.Ruin: return 0.2f;
                case ScrollSpot.GoblinHouse: return 0.15f;
                case ScrollSpot.ChiefHouse: return 0.5f;
                case ScrollSpot.Water: return 0.01f;
                case ScrollSpot.Jar: return 0.25f;
                default: return 0.01f;
            }
        }

        static IEnumerable<int> Range(int from, int to)
        {
            for (int i = from; i <= to; i++) yield return i;
        }

        /// <summary>The scrolls a place can give (special scrolls never appear by chance).</summary>
        public static List<int> Pool(ScrollSpot spot)
        {
            var list = new List<int>();
            void Add(IEnumerable<int> numbers) { foreach (var n in numbers) list.Add(n); }
            switch (spot)
            {
                case ScrollSpot.GiantSkull: Add(Range(2, 9)); Add(Range(20, 24)); list.Add(40); break;
                case ScrollSpot.TreeHollow: list.Add(26); list.Add(28); break;
                case ScrollSpot.UnderStone: Add(Range(2, 9)); Add(Range(42, 73)); break;
                case ScrollSpot.OreVein:
                case ScrollSpot.DeepMine: list.Add(27); list.Add(25); Add(Range(14, 19)); break;
                case ScrollSpot.GoblinHouse: Add(Range(42, 73)); list.Add(11); break;
                case ScrollSpot.ChiefHouse: list.Add(11); list.Add(67); Add(Range(42, 73)); break;
                case ScrollSpot.Water: list.Add(30); Add(Range(2, 9)); Add(Range(20, 24)); break;
                case ScrollSpot.BiomeEdge: Add(Range(20, 24)); Add(Range(14, 19)); break;
                case ScrollSpot.Jar: Add(Range(2, 9)); Add(Range(20, 24)); Add(Range(42, 73)); break;
                default: Add(Range(2, 73)); break;
            }
            // never by chance: the Start Letter, the Gruk Dictionary (placed), the Red Merchant's No.15, Silence's No.41
            list.RemoveAll(n => n == 1 || n == 10 || n == 15 || n == 41);
            list.RemoveAll(Archive.WasFound);
            return list;
        }

        /// <summary>A scroll number the place still has, or 0.</summary>
        public static int Pick(ScrollSpot spot)
        {
            var pool = Pool(spot);
            return pool.Count == 0 ? 0 : pool[Dice.Range(0, pool.Count - 1)];
        }

        /// <summary>Rolls for a scroll at a place. True when one was found (given to the finder or left on the ground).</summary>
        public static bool Roll(ScrollSpot spot, Vector2 where, float chanceMultiplier, Villager finder)
        {
            float chance = Mathf.Clamp01(BaseChance(spot) * Mathf.Max(0f, chanceMultiplier));
            if (!Dice.Chance(chance)) return false;
            int number = Pick(spot);
            if (number <= 0) return false;
            Give(number, where, finder);
            return true;
        }

        /// <summary>A known scroll appears (placed scrolls, a boss's scroll, the merchant's goods).</summary>
        public static void Give(int number, Vector2 where, Villager finder)
        {
            Archive.MarkFound(number);
            if (finder != null && finder.HasFreeSlot)
            {
                finder.AddItem(new InventoryItem { id = ItemIds.Scroll, scroll = number, takenAt = GameClock.Now });
                BodyLanguage.Play(finder, BodyCue.Crouch, 1.2f, true);
                finder.AddJournal(JournalLines.ScrollFound);
                finder.Say(PH.SymBook, 0.5f);
                return;
            }
            ScrollObject.Spawn(number, where);
        }
    }

    /// <summary>A scroll lying on the ground (the paper of its kind); a villager picks it up.</summary>
    public class ScrollObject : WorldObject
    {
        [Serializable]
        class State
        {
            public int number;
        }

        int number;
        public int Number => number;
        public override string DisplayName => "Parşömen";

        public static ScrollObject Spawn(int number, Vector2 where)
        {
            var map = MapData.Instance;
            var def = CharacterSettings.Current.scrollDefinition;
            if (map == null || def == null) return null;
            var cell = MapData.WorldToCell(where);
            if (map.IsAreaBlocked(new RectInt(cell, Vector2Int.one))) ItemDropper.FindFreeCell(map, new RectInt(cell, Vector2Int.one), 3, out cell);
            var created = WorldObjectFactory.Create(def, cell, Vector2.zero, null, map, 0, o =>
            {
                if (o is ScrollObject s)
                {
                    s.number = number;
                    s.ApplyPaper();
                }
            }) as ScrollObject;
            return created;
        }

        void ApplyPaper()
        {
            var info = ScrollDatabase.Get(number);
            var ph = GetComponent<PlaceholderVisual>();
            if (ph == null || info == null) return;
            ph.SetId(info.Paper == ScrollPaper.Unworn ? PH.ScrollUnworn : info.Paper == ScrollPaper.Written ? PH.ScrollWritten : PH.ScrollOld);
        }

        /// <summary>Picked up by a villager (into the inventory).</summary>
        public bool PickUp(Villager v)
        {
            if (v == null || !v.HasFreeSlot) return false;
            v.AddItem(new InventoryItem { id = ItemIds.Scroll, scroll = number, takenAt = GameClock.Now });
            BodyLanguage.Play(v, BodyCue.Crouch, 1f, true);
            v.AddJournal(JournalLines.ScrollFound);
            Remove();
            return true;
        }

        public override string SaveState() => JsonUtility.ToJson(new State { number = number });

        public override void LoadState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { number = JsonUtility.FromJson<State>(json).number; }
            catch (Exception) { }
            ApplyPaper();
        }
    }
}
