using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Climate;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// A house's hearth (Zaman: heat sources). Haulers carry wood from the stores into the house; that wood only
    /// burns. In Winter and White Winter the hearth burns from dusk to dawn while it has fuel: the inside is a warm
    /// house, the house is a light source, smoke rises from the chimney. One night eats 2 wood in Winter, 4 in White
    /// Winter; a hearth lit by a Fire Keeper (Baking 5) needs half.
    /// </summary>
    public class Hearth : BuildingFeature
    {
        [Serializable]
        class State
        {
            public float fuel;
            public bool keeper;
        }

        float fuel;
        bool lighterIsKeeper;
        HeatSource heat;
        LightSource glow;
        float nextSmoke;
        float lastSaveFuel = -1f;

        public override string Key => "hearth";
        public float Fuel => fuel;
        public int Capacity => WorldRules.Current.hearthFuelCapacity;
        public bool Burning { get; private set; }
        public int SpaceForWood => Mathf.Max(0, Capacity - Mathf.CeilToInt(fuel));

        /// <summary>Haulers refill a hearth from Autumn on when it holds less than the refill line (only finished houses).</summary>
        public bool WantsWood => Host != null && Host.IsUsable && fuel < WorldRules.Current.hearthRefillBelow && SeasonNeedsFire;

        static bool SeasonNeedsFire
        {
            get
            {
                var season = GameCalendar.Season;
                if (season == Season.Winter || season == Season.WhiteWinter) return true;
                // the last week of Autumn: wood is carried before the cold comes
                return season == Season.Autumn && GameCalendar.DayInSeason > GameCalendar.SeasonLength(Season.Autumn) - 7;
            }
        }

        protected override void OnAttached()
        {
            heat = HeatSource.Add(gameObject, WorldRules.Current.hearthOutsideRadius, Host);
            glow = LightSource.Add(gameObject, WorldRules.Current.lightRadius, 0.9f);
            heat.lit = false;
            glow.lit = false;
        }

        /// <summary>Wood carried in by a villager (a Fire Keeper's wood burns twice as long).</summary>
        public int AddWood(int amount, bool fireKeeper)
        {
            int take = Mathf.Min(amount, SpaceForWood);
            if (take <= 0) return 0;
            fuel += take;
            if (fireKeeper) lighterIsKeeper = true;
            Changed();
            return take;
        }

        void Update()
        {
            if (Host == null) return;
            var season = GameCalendar.Season;
            bool cold = season == Season.Winter || season == Season.WhiteWinter;
            bool dark = GameCalendar.Phase != DayPhase.Day;
            Burning = Host.IsUsable && cold && dark && fuel > 0f;
            heat.lit = Burning;
            glow.lit = Burning;
            if (!Burning) return;
            var r = WorldRules.Current;
            float perNight = season == Season.WhiteWinter ? r.hearthWoodWhiteWinter : r.hearthWoodWinter;
            if (lighterIsKeeper) perNight *= 0.5f;
            float darkHours = Mathf.Max(1f, 24f - DaylightHours(season));
            float hours = GameClock.HoursFromSeconds(Time.deltaTime);
            fuel = Mathf.Max(0f, fuel - perNight / darkHours * hours);
            if (fuel <= 0f) lighterIsKeeper = false;
            if (Mathf.Abs(fuel - lastSaveFuel) >= 0.25f)
            {
                lastSaveFuel = fuel;
                Changed();
            }
            // Chimney smoke
            if (Time.time >= nextSmoke)
            {
                nextSmoke = Time.time + UnityEngine.Random.Range(0.6f, 1.1f);
                var b = Host.VisualBounds;
                Effects.Puff(new Vector2(b.center.x + b.extents.x * 0.35f, b.max.y - 0.1f), new Color(0.75f, 0.75f, 0.78f, 0.55f), 0.25f, 0.8f, 2.6f,
                    new Vector2(0.1f, 0.45f));
            }
        }

        static float DaylightHours(Season season)
        {
            var t = WorldRules.Current.PhasesOf(season);
            return Mathf.Max(1f, t.duskStart - t.dayStart);
        }

        public override string Save() => fuel <= 0f && !lighterIsKeeper ? null : JsonUtility.ToJson(new State { fuel = fuel, keeper = lighterIsKeeper });

        public override void Load(string json)
        {
            var s = FromJson<State>(json);
            fuel = s != null ? s.fuel : 0f;
            lighterIsKeeper = s != null && s.keeper;
        }

        public override void Describe(List<string> lines)
        {
            lines.Add(Burning ? "Ocak yanıyor." : fuel > 0f ? "Ocakta odun var." : "Ocak boş.");
            if (GameModeManager.IsDeveloperMode) lines.Add($"Yakacak: {fuel:0.#} / {Capacity}");
        }
    }
}
