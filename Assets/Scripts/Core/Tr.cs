namespace KingOfNothing.Core
{
    /// <summary>Turkish names used by the game's texts (all in-game text is Turkish; code stays English).</summary>
    public static class Tr
    {
        /// <summary>The first letter in upper case, the Turkish way (i -> İ, ı -> I).</summary>
        public static string Capitalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            char c = text[0];
            string first = c == 'i' ? "İ" : c == 'ı' ? "I" : char.ToUpperInvariant(c).ToString();
            return first + text.Substring(1);
        }

        public static string Season(Season season)
        {
            switch (season)
            {
                case KingOfNothing.Core.Season.Autumn: return "Sonbahar";
                case KingOfNothing.Core.Season.Winter: return "Kış";
                case KingOfNothing.Core.Season.Spring: return "İlkbahar";
                default: return "Yaz";
            }
        }

        public static string Phase(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: return "Şafak";
                case DayPhase.Day: return "Sabah";
                case DayPhase.Noon: return "Öğle";
                case DayPhase.Afternoon: return "Öğleden sonra";
                case DayPhase.Dusk: return "Alacakaranlık";
                default: return "Gece";
            }
        }

        /// <summary>"1 gün", "3 gün" (the number is the player's business only in the info windows).</summary>
        public static string Days(float days) => $"{days:0.#} gün";

        public static string Hours(float hours) => $"{hours:0.#} saat";

        public static string YesNo(bool value) => value ? "Evet" : "Hayır";
    }
}
