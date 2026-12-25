using System.Collections.Generic;
using KingOfNothing.Characters;

namespace KingOfNothing.Lore
{
    /// <summary>Scroll categories (Parşömenler).</summary>
    public enum ScrollCategory
    {
        StartLetter,
        GodsAndAncientAges,
        Goblins,
        Map,
        Creatures,
        AncientInscriptions,
        Gifts,
    }

    /// <summary>The three papers (one sprite on the ground and on the reading screen).</summary>
    public enum ScrollPaper
    {
        Unworn,
        Written,
        VeryOld,
    }

    /// <summary>One scroll of the game (73 + the First Silence; each is found once per world).</summary>
    public sealed class ScrollInfo
    {
        public int Number;
        public string Title;
        public ScrollCategory Category;
        public ScrollPaper Paper;
        public string Type;
        /// <summary>The line above the text (the scroll's own heading, e.g. who wrote to whom).</summary>
        public string Header;
        public string Found;
        public string Effect;
        public string Text;
    }

    /// <summary>The scrolls (texts and effects from the Parşömenler document; data in ScrollDatabase.Data.cs).</summary>
    public static partial class ScrollDatabase
    {
        static Dictionary<int, ScrollInfo> byNumber;

        public static ScrollInfo Get(int number)
        {
            if (byNumber == null)
            {
                byNumber = new Dictionary<int, ScrollInfo>();
                foreach (var s in All()) byNumber[s.Number] = s;
            }
            return byNumber.TryGetValue(number, out var info) ? info : null;
        }

        /// <summary>The empty-looking parchment in the middle of the First Death's Scream.</summary>
        public const int FirstSilence = 74;

        /// <summary>Papers that stay with the reader after reading, so others can read them too.</summary>
        public static bool StaysAfterReading(int number) => IsInscription(number) || number == FirstSilence;

        public static ScrollCategory CategoryOf(int number)
        {
            if (number == 1) return ScrollCategory.StartLetter;
            if (number == FirstSilence) return ScrollCategory.GodsAndAncientAges;
            if (number <= 9) return ScrollCategory.GodsAndAncientAges;
            if (number <= 13) return ScrollCategory.Goblins;
            if (number <= 19) return ScrollCategory.Map;
            if (number <= 24) return ScrollCategory.Creatures;
            if (number <= 40) return ScrollCategory.AncientInscriptions;
            return ScrollCategory.Gifts;
        }

        public static string CategoryName(ScrollCategory c)
        {
            switch (c)
            {
                case ScrollCategory.StartLetter: return "Başlangıç Mektubu";
                case ScrollCategory.GodsAndAncientAges: return "Tanrılar ve Kadim Çağlar";
                case ScrollCategory.Goblins: return "Goblinler";
                case ScrollCategory.Map: return "Harita";
                case ScrollCategory.Creatures: return "Hikâyelerdeki Canlılar";
                case ScrollCategory.AncientInscriptions: return "Kadim Yazıtlar";
                default: return "Tanrıların Hediyeleri";
            }
        }

        public static bool IsInscription(int number) => number >= 25 && number <= 40;

        static readonly StatType[] InscriptionStats =
        {
            StatType.Building, StatType.Woodcutting, StatType.Mining, StatType.Farming, StatType.Hunting, StatType.Fishing,
            StatType.Baking, StatType.Efficiency, StatType.Archery, StatType.Sword, StatType.Spear, StatType.Defense,
            StatType.WalkSpeed, StatType.Healing, StatType.MusicMastery, StatType.Health,
        };

        /// <summary>The stat of an Ancient Inscription (No. 25 Builder ... No. 40 Health); null for other scrolls.</summary>
        public static StatType? InscriptionStat(int number) =>
            IsInscription(number) ? InscriptionStats[number - 25] : (StatType?)null;

        /// <summary>Gift scrolls No. 42-73 teach the 32 Gifts in order.</summary>
        public static int GiftIndexOf(int number) => number >= 42 && number <= 73 ? number - 42 : -1;
    }
}
