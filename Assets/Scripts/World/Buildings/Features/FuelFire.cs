using System;
using System.Collections.Generic;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// The flame of a campfire or a torch pole: it burns while the building stands (a sight only; there is no heat,
    /// light or fuel in the game).
    /// </summary>
    public class FuelFire : BuildingFeature
    {
        SpriteRenderer flame;

        public override string Key => "fuelfire";
        bool IsCampfire => Host != null && Host.Type == BuildingType.Campfire;

        void Update()
        {
            if (Host == null) return;
            bool on = Host.IsUsable;
            if (on && flame == null)
                flame = Effects.Loop(transform, IsCampfire ? FxKind.Fire : FxKind.FireSmall, new Vector2(0f, IsCampfire ? 0.25f : 1.35f), IsCampfire ? 0.6f : 0.35f);
            if (flame != null) flame.enabled = on;
        }
    }

    /// <summary>The bakery's oven (its window line).</summary>
    public class BakeryFire : BuildingFeature
    {
        public override string Key => "bakery";

        public override void Describe(List<string> lines)
        {
            if (Host != null && Host.FurnaceWorking) lines.Add("Fırın yanıyor.");
        }
    }

    /// <summary>
    /// The dummy (Kukla): soldiers hit it in their free time, at most three at once. Training never harms it (every
    /// hit gives the soldier a little XP); fire and attack orders destroy it like any other building, and like any
    /// other building it stays destroyed until it is repaired.
    /// </summary>
    public class TrainingDummy : BuildingFeature
    {
        public override string Key => "dummy";
    }
}
