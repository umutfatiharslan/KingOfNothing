namespace KingOfNothing.Core
{
    /// <summary>
    /// Roadmap phase 1: the game starts either in the normal mode or in developer mode.
    /// Developer mode unlocks debug tools (mouse interaction with objects, spawning items / characters,
    /// exact numbers on screen). The default mode shows the world only through the feedback language.
    /// </summary>
    public enum GameMode
    {
        Default,
        Developer,
    }
}
