using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Core
{
    /// <summary>
    /// Game speed (x1, x2, x10 — only real time changes) and pausing. Reading screens (scrolls, character book,
    /// Goblin Card, Archive, shop) do NOT pause: the game runs on at its speed while they are open, and the player
    /// pauses or speeds up as he likes. Only the new-game screens and a few decisions hold the game (not the settings).
    /// </summary>
    public static class TimeControl
    {
        public static readonly float[] Speeds = { 1f, 2f, 10f, 24f };

        static readonly HashSet<object> pausers = new HashSet<object>();
        static readonly HashSet<object> readers = new HashSet<object>();
        static int speedIndex;
        static bool playerPaused;
        static bool gameOver;

        public static event Action Changed;

        public static int SpeedIndex => speedIndex;
        public static float Speed => Speeds[Mathf.Clamp(speedIndex, 0, Speeds.Length - 1)];
        public static bool PlayerPaused => playerPaused;
        public static bool IsGameOver => gameOver;
        /// <summary>Paused by a holding screen (new game, settings, a decision), by the player or by the end of the game.</summary>
        public static bool IsPaused => pausers.Count > 0 || playerPaused || gameOver;
        /// <summary>A holding screen stops the game (the world is drawn desaturated).</summary>
        public static bool IsHeld => pausers.Count > 0;
        /// <summary>A reading screen is open (the game keeps running).</summary>
        public static bool IsReading => readers.Count > 0;

        public static void OpenReading(object who)
        {
            if (who != null) readers.Add(who);
        }

        public static void CloseReading(object who)
        {
            if (who != null) readers.Remove(who);
        }

        public static void Pause(object who)
        {
            if (who == null || !pausers.Add(who)) return;
            Apply();
        }

        public static void Resume(object who)
        {
            if (who == null || !pausers.Remove(who)) return;
            Apply();
        }

        public static bool IsPausedBy(object who) => who != null && pausers.Contains(who);

        public static void TogglePlayerPause() => SetPlayerPaused(!playerPaused);

        public static void SetPlayerPaused(bool paused)
        {
            if (playerPaused == paused) return;
            playerPaused = paused;
            Apply();
        }

        public static void SetSpeed(int index)
        {
            index = Mathf.Clamp(index, 0, Speeds.Length - 1);
            if (index == speedIndex && !playerPaused) return;
            speedIndex = index;
            playerPaused = false;
            Apply();
        }

        public static void SetGameOver(bool over)
        {
            gameOver = over;
            Apply();
        }

        /// <summary>Clears every pause (new scene / new game).</summary>
        public static void ResetAll()
        {
            pausers.Clear();
            readers.Clear();
            playerPaused = false;
            gameOver = false;
            speedIndex = 0;
            Apply();
        }

        static void Apply()
        {
            Time.timeScale = IsPaused ? 0f : Speed;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            pausers.Clear();
            readers.Clear();
            playerPaused = false;
            gameOver = false;
            speedIndex = 0;
            Changed = null;
        }
    }
}
