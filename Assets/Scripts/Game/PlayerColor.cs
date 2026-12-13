namespace KingOfNothing.Game
{
    /// <summary>The five palettes of the packs; the player picks one at the start (rival kingdoms come later).</summary>
    public enum PlayerColor
    {
        Blue = 0,
        Red = 1,
        Purple = 2,
        Yellow = 3,
        Black = 4,
    }

    public static class PlayerColors
    {
        public static readonly PlayerColor[] All = { PlayerColor.Blue, PlayerColor.Red, PlayerColor.Purple, PlayerColor.Yellow, PlayerColor.Black };

        public static string Name(PlayerColor c)
        {
            switch (c)
            {
                case PlayerColor.Red: return "Kırmızı";
                case PlayerColor.Purple: return "Mor";
                case PlayerColor.Yellow: return "Sarı";
                case PlayerColor.Black: return "Siyah";
                default: return "Mavi";
            }
        }

        /// <summary>File name part of the packs ("Blue", "Red"...).</summary>
        public static string FileName(PlayerColor c) => c.ToString();

        public static UnityEngine.Color Swatch(PlayerColor c)
        {
            switch (c)
            {
                case PlayerColor.Red: return new UnityEngine.Color(0.78f, 0.25f, 0.22f);
                case PlayerColor.Purple: return new UnityEngine.Color(0.52f, 0.33f, 0.66f);
                case PlayerColor.Yellow: return new UnityEngine.Color(0.9f, 0.75f, 0.25f);
                case PlayerColor.Black: return new UnityEngine.Color(0.2f, 0.2f, 0.22f);
                default: return new UnityEngine.Color(0.25f, 0.45f, 0.8f);
            }
        }
    }
}
