using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Climate;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// The fire of a campfire (light and heat 3 cells, one wood every 4 game hours) or a torch pole (light 3 cells,
    /// heat 1 cell, one wood every 8 hours). Built with its first wood; haulers bring more from the stores. Rain and
    /// snow make it burn twice as fast. Without wood it goes out (a last puff of smoke).
    /// </summary>
    public class FuelFire : BuildingFeature
    {
        [Serializable]
        class State
        {
            public float hours;
            public bool lit;
            public bool started;
        }

        float hours;
        bool started;
        HeatSource heat;
        LightSource glow;
        SpriteRenderer flame;
        float lastSaved = -1f;

        public override string Key => "fuelfire";
        bool IsCampfire => Host != null && Host.Type == BuildingType.Campfire;
        float HoursPerWood => IsCampfire ? WorldRules.Current.campfireHoursPerWood : WorldRules.Current.torchPoleHoursPerWood;
        public int Capacity => IsCampfire ? WorldRules.Current.campfireFuelCapacity : WorldRules.Current.torchPoleFuelCapacity;
        public float WoodLeft => hours / Mathf.Max(0.1f, HoursPerWood);
        public bool Burning => Host != null && Host.IsUsable && hours > 0f;
        public int SpaceForWood => Mathf.Max(0, Capacity - Mathf.CeilToInt(WoodLeft));
        public bool WantsWood => Host != null && Host.IsUsable && WoodLeft < Capacity * 0.5f;

        protected override void OnAttached()
        {
            var r = WorldRules.Current;
            heat = HeatSource.Add(gameObject, IsCampfire ? r.campfireRadius : r.torchPoleHeatRadius);
            glow = LightSource.Add(gameObject, IsCampfire ? r.campfireRadius : r.torchPoleLightRadius);
            heat.lit = false;
            glow.lit = false;
        }

        public int AddWood(int amount)
        {
            int take = Mathf.Min(amount, SpaceForWood);
            if (take <= 0) return 0;
            hours += take * HoursPerWood;
            Changed();
            return take;
        }

        void Update()
        {
            if (Host == null) return;
            // The first wood comes with the construction (its cost)
            if (!started && Host.IsUsable)
            {
                started = true;
                hours = HoursPerWood;
                Changed();
            }
            bool burning = Burning;
            heat.lit = burning;
            glow.lit = burning;
            ShowFlame(burning);
            if (!burning) return;
            float use = GameClock.HoursFromSeconds(Time.deltaTime);
            if (WeatherSystem.Falling) use *= WorldRules.Current.wetFuelMultiplier;
            hours = Mathf.Max(0f, hours - use);
            if (hours <= 0f)
            {
                Effects.Puff(Host.GroundPoint + new Vector2(0f, IsCampfire ? 0.3f : 1.3f), new Color(0.6f, 0.6f, 0.62f, 0.7f), 0.3f, 1f, 2f, new Vector2(0f, 0.5f));
                Changed();
            }
            else if (Mathf.Abs(hours - lastSaved) >= 0.5f)
            {
                lastSaved = hours;
                Changed();
            }
        }

        void ShowFlame(bool on)
        {
            if (on && flame == null)
                flame = Effects.Loop(transform, IsCampfire ? FxKind.Fire : FxKind.FireSmall, new Vector2(0f, IsCampfire ? 0.25f : 1.35f), IsCampfire ? 0.6f : 0.35f);
            if (flame != null) flame.enabled = on;
        }

        public override string Save() => JsonUtility.ToJson(new State { hours = hours, started = started });

        public override void Load(string json)
        {
            var s = FromJson<State>(json);
            if (s == null) return;
            hours = s.hours;
            started = s.started;
        }

        public override void Describe(List<string> lines)
        {
            lines.Add(Burning ? "Yanıyor." : "Söndü: odun bekliyor.");
            if (GameModeManager.IsDeveloperMode) lines.Add($"Odun: {WoodLeft:0.#} / {Capacity}");
        }
    }

    /// <summary>The bakery's oven: warm inside and one cell around while it runs; chimney smoke and light.</summary>
    public class BakeryFire : BuildingFeature
    {
        HeatSource heat;
        LightSource glow;

        public override string Key => "bakery";

        protected override void OnAttached()
        {
            heat = HeatSource.Add(gameObject, WorldRules.Current.bakeryHeatRadius, Host);
            glow = LightSource.Add(gameObject, 2f, 0.7f);
        }

        void Update()
        {
            bool on = Host != null && Host.IsUsable && Host.FurnaceWorking;
            heat.lit = on;
            glow.lit = on;
        }

        public override void Describe(List<string> lines)
        {
            if (Host != null && Host.FurnaceWorking) lines.Add("Fırın sıcak.");
        }
    }

    /// <summary>
    /// The dummy (Kukla): soldiers hit it in their free time. When it falls it stands again one game hour later
    /// (Stat Tablosu: learning without danger).
    /// </summary>
    public class TrainingDummy : BuildingFeature
    {
        float fallenAt = -1f;

        public override string Key => "dummy";

        void Update()
        {
            if (Host == null) return;
            if (Host.Phase != BuildingPhase.Destroyed)
            {
                fallenAt = -1f;
                return;
            }
            if (fallenAt < 0f) fallenAt = GameClock.Now;
            if (GameClock.Now - fallenAt >= KingOfNothing.Characters.StatSettings.Current.dummyRebuildHours) Host.RebuildAtOnce();
        }

        public override void Describe(List<string> lines)
        {
            if (Host != null && Host.Phase == BuildingPhase.Destroyed) lines.Add("Kukla devrildi; birazdan yeniden dikilecek.");
        }
    }
}
