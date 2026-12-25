using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// State of the running game that is not on the map: the player's colour, the world seed of the generated world
    /// features, counters of the kingdom (raids repelled, daily mood averages, deaths) and one-time flags. Saved as a
    /// section of the game save.
    /// </summary>
    public static class GameSession
    {
        [Serializable]
        public class State
        {
            public int color;
            public int worldSeed;
            public bool started;
            public int raidsRepelled;
            public int bigRaidsRepelled;
            public List<float> dailyMood = new List<float>();
            public List<string> flags = new List<string>();
            public int deaths;
        }

        static State state = new State();

        public static event Action ColorChanged;

        public static PlayerColor PlayerColor => (PlayerColor)Mathf.Clamp(state.color, 0, 4);
        public static int WorldSeed => state.worldSeed;
        public static bool Started => state.started;
        public static int RaidsRepelled => state.raidsRepelled;
        public static int BigRaidsRepelled => state.bigRaidsRepelled;
        public static State Current => state;

        public static void SetColor(PlayerColor color)
        {
            state.color = (int)color;
            RaiseColorChanged();
        }

        /// <summary>The kingdom's colour is known (new game, loaded save): every building of the kingdom is drawn in it.</summary>
        static void RaiseColorChanged()
        {
            ColorChanged?.Invoke();
            KingOfNothing.World.Buildings.Building.RefreshAllLooks();
        }

        public static void BeginNew(PlayerColor color, int seed)
        {
            state = new State { color = (int)color, worldSeed = seed, started = true };
            RaiseColorChanged();
        }

        public static bool Flag(string key) => state.flags.Contains(key);

        public static void SetFlag(string key, bool on = true)
        {
            if (on && !state.flags.Contains(key)) state.flags.Add(key);
            if (!on) state.flags.Remove(key);
        }

        public static void RaidRepelled(bool big)
        {
            state.raidsRepelled++;
            if (big) state.bigRaidsRepelled++;
        }

        /// <summary>The village mood average of the last days (Ozan joins after 3 days above 60%).</summary>
        public static void RecordDailyMood(float share)
        {
            state.dailyMood.Add(share);
            if (state.dailyMood.Count > 10) state.dailyMood.RemoveAt(0);
        }

        public static float MoodAverage(int days)
        {
            if (state.dailyMood.Count < days) return 0f;
            float sum = 0f;
            for (int i = state.dailyMood.Count - days; i < state.dailyMood.Count; i++) sum += state.dailyMood[i];
            return sum / days;
        }

        static GameSession()
        {
            CharacterSave.Saving += data => data.Set("session", JsonUtility.ToJson(state));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("session");
                state = string.IsNullOrEmpty(json) ? new State { started = true } : JsonUtility.FromJson<State>(json) ?? new State();
                RaiseColorChanged();
            };
        }

        /// <summary>Touches the static constructor (registers the save hooks).</summary>
        public static void Init() { }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            state = new State();
            ColorChanged = null;
        }
    }
}
