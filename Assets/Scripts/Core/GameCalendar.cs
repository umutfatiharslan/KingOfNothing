using System;
using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Core
{
    /// <summary>
    /// The calendar on top of the game clock (Zaman): a 70-day year starting with Autumn day 1 at 06:00, the names of
    /// the seasons and of the parts of the day, and the daily counters: 00:00 day turn, 06:00 morning (events, daily
    /// rights), every 7th morning a new week, 00:00 of a season's first day the new season. Seasons and night are
    /// only names on the clock: they change nothing in the world.
    /// </summary>
    [DisallowMultipleComponent]
    public class GameCalendar : MonoBehaviour
    {
        static GameCalendar instance;

        /// <summary>Every new game hour (0-23).</summary>
        public static event Action<int> HourStarted;
        /// <summary>00:00 of a new day (day number since the start, 1-based).</summary>
        public static event Action<int> DayStarted;
        /// <summary>06:00: events arrive, once-per-day rights renew.</summary>
        public static event Action<int> MorningStarted;
        /// <summary>06:00 of every 7th day.</summary>
        public static event Action<int> WeekStarted;
        /// <summary>00:00 of the first day of a season.</summary>
        public static event Action<Season> SeasonStarted;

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

        public static Season SeasonOfDay(int day)
        {
            var r = R;
            int d = (day - 1) % r.YearDays + 1;
            if (d <= r.autumnDays) return Season.Autumn;
            if (d <= r.autumnDays + r.winterDays) return Season.Winter;
            if (d <= r.autumnDays + r.winterDays + r.springDays) return Season.Spring;
            return Season.Summer;
        }

        public static Season Season => SeasonOfDay(Day);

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

        /// <summary>The part of the day by the clock; the hours change with the season (WorldRules).</summary>
        public static DayPhase Phase => R.DayPartsOf(Season).PhaseAt(Hour);
        /// <summary>Night hours on the clock (for the few night stories: Night Lantern, Sealed Jars, Sheep's Pleas).</summary>
        public static bool IsNight => Phase == DayPhase.Night;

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
            if (hour == r.morningHour)
            {
                MorningStarted?.Invoke(Day);
                if ((Day - 1) % Mathf.Max(1, r.weekDays) == 0 && Day > 1) WeekStarted?.Invoke(Day);
            }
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

        /// <summary>A new or loaded game: the season is known again from the day.</summary>
        public void ResetSeason() => seasonKnown = false;
    }
}
