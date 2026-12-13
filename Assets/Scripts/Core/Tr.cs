namespace KingOfNothing.Core
{
    /// <summary>Turkish names used by the game's texts (all in-game text is Turkish; code stays English).</summary>
    public static class Tr
    {
        public static string Season(Season season)
        {
            switch (season)
            {
                case KingOfNothing.Core.Season.Autumn: return "Sonbahar";
                case KingOfNothing.Core.Season.Winter: return "Kış";
                case KingOfNothing.Core.Season.Spring: return "İlkbahar";
                case KingOfNothing.Core.Season.Summer: return "Yaz";
                default: return "Beyaz Kış";
            }
        }

        public static string Phase(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Dawn: return "Şafak";
                case DayPhase.Day: return "Gündüz";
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
