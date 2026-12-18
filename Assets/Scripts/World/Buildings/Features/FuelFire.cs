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
