using System;
using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Core
{
    /// <summary>
    /// The calendar on top of the game clock (Zaman): a 70-day year starting with Autumn day 1 at 06:00, the seasons
    /// (Spring may be replaced by White Winter), the day phases of each season and the daily counters: 00:00 day
    /// turn, 05:00 weather roll, 06:00 morning (events, daily rights), every 7th morning a new week, 00:00 of a
    /// season's first day the new season. Accumulated states (cold, drought...) are not reset by a new season.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameCalendar : MonoBehaviour
    {
        static GameCalendar instance;

        /// <summary>Every new game hour (0-23).</summary>
        public static event Action<int> HourStarted;
        /// <summary>00:00 of a new day (day number since the start, 1-based).</summary>
        public static event Action<int> DayStarted;
        /// <summary>The daily weather roll hour (05:00).</summary>
        public static event Action<int> WeatherHour;
        /// <summary>06:00: events arrive, once-per-day rights renew.</summary>
        public static event Action<int> MorningStarted;
        /// <summary>06:00 of every 7th day.</summary>
        public static event Action<int> WeekStarted;
        /// <summary>00:00 of the first day of a season.</summary>
        public static event Action<Season> SeasonStarted;

        [SerializeField] List<int> whiteWinterYears = new List<int>();

        Season lastSeason;
        bool seasonKnown;

        public static GameCalendar Instance => instance;
        static WorldRules R => WorldRules.Current;

        public static GameCalendar Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<GameCalendar>();
            if (instance == null)
            {
                var clock = GameClock.Ensure();
                instance = clock.gameObject.AddComponent<GameCalendar>();
            }
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
        }

        void OnEnable()
        {
            GameClock.HourPassed += OnHour;
            GameClock.DayPassed += OnDay;
        }

        void OnDisable()
        {
            GameClock.HourPassed -= OnHour;
            GameClock.DayPassed -= OnDay;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Days since the start (1 = Autumn day 1 of year 1).</summary>
        public static int Day => GameClock.Today;
        public static int Year => (Day - 1) / R.YearDays + 1;
        public static int DayOfYear => (Day - 1) % R.YearDays + 1;
        /// <summary>Hour with fraction (14.5 = 14:30).</summary>
        public static float Hour => GameClock.Instance != null ? GameClock.Instance.DayProgress * 24f : 12f;

        public static bool IsWhiteWinterYear(int year) => instance != null && instance.whiteWinterYears.Contains(year);

        public static Season SeasonOfDay(int day)
        {
            var r = R;
            int d = (day - 1) % r.YearDays + 1;
            int year = (day - 1) / r.YearDays + 1;
            if (d <= r.autumnDays) return Season.Autumn;
            if (d <= r.autumnDays + r.winterDays) return Season.Winter;
            if (d <= r.autumnDays + r.winterDays + r.springDays) return IsWhiteWinterYear(year) ? Season.WhiteWinter : Season.Spring;
            return Season.Summer;
        }

        public static Season Season => SeasonOfDay(Day);
        public static bool IsWinterLike => Season == Season.Winter || Season == Season.WhiteWinter;

        /// <summary>Day number inside the current season (1-based).</summary>
        public static int DayInSeason
        {
            get
            {
                var r = R;
                int d = DayOfYear;
                if (d <= r.autumnDays) return d;
                d -= r.autumnDays;
                if (d <= r.winterDays) return d;
                d -= r.winterDays;
                if (d <= r.springDays) return d;
                return d - r.springDays;
            }
        }

        public static int SeasonLength(Season season)
        {
            var r = R;
            switch (season)
            {
                case Season.Autumn: return r.autumnDays;
                case Season.Winter: return r.winterDays;
                case Season.Summer: return r.summerDays;
                default: return r.springDays;
            }
        }

        public static bool IsFirstDayOfSeason => DayInSeason == 1;
        public static bool IsLastDayOfSeason => DayInSeason == SeasonLength(Season);

        public static DayPhase Phase => R.PhasesOf(Season).PhaseAt(Hour);
        public static bool IsNight => Phase == DayPhase.Night;
        public static bool IsDaylight => Phase == DayPhase.Day;

        /// <summary>0 at the first and last night hour, 1 in the middle of the night (Night Weight).</summary>
        public static float NightDepth
        {
            get
            {
                var table = R.PhasesOf(Season);
                if (!IsNight) return 0f;
                float length = Mathf.Max(0.5f, table.NightHours);
                float into = Hour - table.nightStart;
                if (into < 0f) into += 24f;
                float t = Mathf.Clamp01(into / length);
                return 1f - Mathf.Abs(t * 2f - 1f);
            }
        }

        /// <summary>"Kış, Gün 4" (+ " · 2. Yıl" after the first year).</summary>
        public static string DateText
        {
            get
            {
                string text = $"{Tr.Season(Season)}, Gün {DayInSeason}";
                if (Year > 1) text += $" · {Year}. Yıl";
                return text;
            }
        }

        public static string ClockText
        {
            get
            {
                float h = Hour;
                int hours = Mathf.FloorToInt(h);
                int minutes = Mathf.FloorToInt((h - hours) * 60f);
                return $"{hours:00}:{minutes:00}";
            }
        }

        // ------------------------------------------------------------------ counters

        void OnHour(int hour)
        {
            var r = R;
            HourStarted?.Invoke(hour);
            if (hour == r.weatherHour) WeatherHour?.Invoke(Day);
            if (hour == r.morningHour)
            {
                MorningStarted?.Invoke(Day);
                if ((Day - 1) % Mathf.Max(1, r.weekDays) == 0 && Day > 1) WeekStarted?.Invoke(Day);
            }
            if (hour == 23 && Season == Season.Winter && IsLastDayOfSeason) RollWhiteWinter();
        }

        void OnDay(int day)
        {
            DayStarted?.Invoke(day);
            var season = Season;
            if (!seasonKnown || season != lastSeason || IsFirstDayOfSeason)
            {
                bool changed = seasonKnown && season != lastSeason;
                lastSeason = season;
                seasonKnown = true;
                if (changed || IsFirstDayOfSeason) SeasonStarted?.Invoke(season);
            }
        }

        void Update()
        {
            if (!seasonKnown && MapData.Instance != null && MapData.Instance.IsReady)
            {
                lastSeason = Season;
                seasonKnown = true;
            }
        }

        /// <summary>White Winter: 10%, never in the first year, never two years in a row.</summary>
        void RollWhiteWinter()
        {
            int year = Year;
            if (year <= 1 || whiteWinterYears.Contains(year) || whiteWinterYears.Contains(year - 1)) return;
            if (Dice.D20() <= R.whiteWinterMax)
            {
                whiteWinterYears.Add(year);
                Debug.Log($"[GameCalendar] White Winter comes in year {year}.");
            }
        }

        // ------------------------------------------------------------------ save

        public List<int> SavedWhiteWinters() => new List<int>(whiteWinterYears);

        public void Load(List<int> years)
        {
            whiteWinterYears.Clear();
            if (years != null) whiteWinterYears.AddRange(years);
            seasonKnown = false;
        }

        /// <summary>Developer tool: forces (or clears) White Winter for the current year.</summary>
        public void SetWhiteWinterThisYear(bool on)
        {
            int year = Year;
            if (on && !whiteWinterYears.Contains(year)) whiteWinterYears.Add(year);
            if (!on) whiteWinterYears.Remove(year);
        }
    }
}
