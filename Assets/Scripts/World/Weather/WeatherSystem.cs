using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.World.Weather
{
    public enum Precipitation
    {
        None,
        Rain,
        Snow,
        Snowstorm,
    }

    /// <summary>
    /// Weather of the world (Zaman 3.x): the daily precipitation roll at 05:00 (rain, snow, White Winter
    /// snowstorms, the few short summer rains), how long it lasts, the summer drought counter, rain weariness and the
    /// daily building wear at 00:00 by the weather of the day that ended.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        static WeatherSystem instance;

        [Serializable]
        public class State
        {
            public int rolledDay = -1;
            public int kind;
            public float startHour;
            public float endHour;
            public int drought;
            public int rainyStreak;
            public int dryStreak;
            public List<int> summerRainDays = new List<int>();
            public int summerRainsYear = -1;
            public int lastWearDay = -1;
        }

        State state = new State();
        Precipitation todayKind;
        bool wasFalling;

        public static WeatherSystem Instance => instance;
        /// <summary>Rain or snow is falling right now.</summary>
        public static bool Falling => instance != null && instance.IsFalling;
        public static bool RainingNow => instance != null && instance.IsRaining;
        public static int CurrentDrought => instance != null ? instance.Drought : 0;
        public static event Action<bool> FallingChanged;
        public static event Action<Precipitation> DayRolled;

        static WorldRules R => WorldRules.Current;

        public static WeatherSystem Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<WeatherSystem>();
            if (instance == null) instance = new GameObject("Weather").AddComponent<WeatherSystem>();
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
        }

        void OnEnable()
        {
            GameCalendar.WeatherHour += OnWeatherHour;
            GameCalendar.DayStarted += OnDayStarted;
            GameCalendar.SeasonStarted += OnSeasonStarted;
        }

        void OnDisable()
        {
            GameCalendar.WeatherHour -= OnWeatherHour;
            GameCalendar.DayStarted -= OnDayStarted;
            GameCalendar.SeasonStarted -= OnSeasonStarted;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Today's precipitation kind (even outside its hours).</summary>
        public Precipitation Today => state.rolledDay == GameCalendar.Day ? (Precipitation)state.kind : Precipitation.None;
        public bool IsFalling
        {
            get
            {
                if (Today == Precipitation.None) return false;
                float h = GameCalendar.Hour;
                return h >= state.startHour && h < state.endHour;
            }
        }
        public bool IsRaining => IsFalling && Today == Precipitation.Rain;
        public bool IsSnowing => IsFalling && (Today == Precipitation.Snow || Today == Precipitation.Snowstorm);
        public bool IsRainyDay => Today == Precipitation.Rain;
        public bool IsSnowyDay => Today == Precipitation.Snow || Today == Precipitation.Snowstorm;
        public int Drought => state.drought;
        public int RainyStreak => state.rainyStreak;

        /// <summary>Passive mood of the whole village from rain (rainy day + rain weariness).</summary>
        public float RainMoodPassive
        {
            get
            {
                float total = 0f;
                if (IsRainyDay) total += R.rainMoodPassive;
                total += RainWeariness;
                return total;
            }
        }

        /// <summary>Rain weariness: from the 3rd consecutive rainy day -1 per day (max -6); one dry day resets.</summary>
        public float RainWeariness
        {
            get
            {
                var r = R;
                if (state.rainyStreak < r.rainWearinessFromDay) return 0f;
                float v = r.rainWearinessStep * (state.rainyStreak - r.rainWearinessFromDay + 1);
                return Mathf.Max(r.rainWearinessMax, v);
            }
        }

        // ------------------------------------------------------------------ rolls

        void OnSeasonStarted(Season season)
        {
            if (season == Season.Summer) PlanSummerRains();
            if (season == Season.Summer && state.drought < 1) state.drought = 1;
        }

        void PlanSummerRains()
        {
            int year = GameCalendar.Year;
            if (state.summerRainsYear == year) return;
            state.summerRainsYear = year;
            state.summerRainDays.Clear();
            int count = Mathf.Max(0, R.summerRainCount.Roll());
            int first = GameCalendar.Day - GameCalendar.DayInSeason + 1;
            int length = GameCalendar.SeasonLength(Season.Summer);
            for (int i = 0; i < count; i++)
            {
                int day = first + Dice.Range(0, Mathf.Max(0, length - 1));
                if (!state.summerRainDays.Contains(day)) state.summerRainDays.Add(day);
            }
        }

        void OnWeatherHour(int day) => Roll(day);

        /// <summary>The daily roll (also used by the developer tools with a forced result).</summary>
        public void Roll(int day, Precipitation? forced = null)
        {
            var r = R;
            var season = GameCalendar.SeasonOfDay(day);
            var kind = Precipitation.None;
            float hours = r.rainHours.Roll();
            if (forced.HasValue) kind = forced.Value;
            else
            {
                int d20 = Dice.D20();
                switch (season)
                {
                    case Season.Autumn: if (d20 <= r.autumnRainMax) kind = Precipitation.Rain; break;
                    case Season.Winter: if (d20 <= r.winterSnowMax) kind = Precipitation.Snow; break;
                    case Season.Spring: if (d20 <= r.springRainMax) kind = Precipitation.Rain; break;
                    case Season.WhiteWinter: if (d20 <= r.whiteWinterStormMax) kind = Precipitation.Snowstorm; break;
                    case Season.Summer:
                        if (state.summerRainsYear != GameCalendar.Year) PlanSummerRains();
                        if (state.summerRainDays.Contains(day))
                        {
                            kind = Precipitation.Rain;
                            hours = r.summerRainHours.Roll();
                        }
                        break;
                }
            }
            if (season == Season.Summer && kind == Precipitation.Rain && forced.HasValue) hours = r.summerRainHours.Roll();
            if (kind == Precipitation.Snowstorm) hours = 24f;
            state.rolledDay = day;
            state.kind = (int)kind;
            hours = Mathf.Clamp(hours, 1f, 24f);
            float latestStart = Mathf.Max(r.weatherHour, 24f - hours);
            state.startHour = kind == Precipitation.Snowstorm ? 0f : Dice.Range((float)r.weatherHour, latestStart);
            state.endHour = Mathf.Min(24f, state.startHour + hours);
            todayKind = kind;

            bool wet = kind != Precipitation.None;
            if (wet)
            {
                state.rainyStreak++;
                state.dryStreak = 0;
                // Rain resets the drought
                if (kind == Precipitation.Rain) state.drought = 0;
            }
            else
            {
                state.rainyStreak = 0;
                state.dryStreak++;
            }
            DayRolled?.Invoke(kind);
        }

        void OnDayStarted(int day)
        {
            ApplyWear(day - 1);
            // Drought: +1 for every dry summer day (day 1 of summer starts at 1)
            if (GameCalendar.Season == Season.Summer)
            {
                var yesterday = state.rolledDay == day - 1 ? (Precipitation)state.kind : Precipitation.None;
                if (yesterday == Precipitation.Rain) state.drought = 0;
                else if (!GameCalendar.IsFirstDayOfSeason) state.drought++;
                else state.drought = Mathf.Max(1, state.drought);
            }
            else state.drought = 0;
        }

        /// <summary>Building wear by the weather of the day that ended (share of max HP).</summary>
        void ApplyWear(int endedDay)
        {
            if (endedDay < 1 || state.lastWearDay == endedDay) return;
            state.lastWearDay = endedDay;
            var r = R;
            var kind = state.rolledDay == endedDay ? (Precipitation)state.kind : Precipitation.None;
            var season = GameCalendar.SeasonOfDay(endedDay);
            float share = 0f;
            if (season == Season.WhiteWinter) share = r.wearWhiteWinterDay;
            else if (kind == Precipitation.Rain) share = r.wearRainyDay;
            else if (kind == Precipitation.Snow) share = r.wearSnowyDay;
            if (share <= 0f) return;
            foreach (var b in Building.All.ToArray())
                if (b != null && b.IsComplete) b.WeatherWear(share);
        }

        void Update()
        {
            bool falling = IsFalling;
            if (falling != wasFalling)
            {
                wasFalling = falling;
                FallingChanged?.Invoke(falling);
            }
        }

        // ------------------------------------------------------------------ save

        public State Save() => JsonUtility.FromJson<State>(JsonUtility.ToJson(state));

        public void Load(State saved)
        {
            state = saved ?? new State();
            todayKind = Today;
        }

        /// <summary>Developer tool: sets the drought counter.</summary>
        public void SetDrought(int value) => state.drought = Mathf.Max(0, value);
    }
}
