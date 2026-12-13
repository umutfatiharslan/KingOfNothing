using KingOfNothing.Units;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>The level effects of the stats (Stat Tablosu summary) used by jobs, buildings and combat.</summary>
    public static class StatEffects
    {
        static StatSettings S => StatSettings.Current;

        public static Villager Of(Unit unit) => unit != null ? unit.Villager : null;
        public static Villager Of(GameObject go) => go != null ? go.GetComponent<Villager>() : null;
        public static int Level(Villager v, StatType stat) => v != null ? v.Stats.Get(stat) : 0;
        public static bool Has(Villager v, StatType stat, int milestone) => v != null && v.Stats.Has(stat, milestone);

        /// <summary>The speed curve H(s) = 0.7 + 0.03 s.</summary>
        public static float H(int level) => S.Speed(level);

        // ------------------------------------------------------------------ tools and work

        public static StatType StatForTool(InteractionTool tool, bool onAnimal = false)
        {
            switch (tool)
            {
                case InteractionTool.Axe: return StatType.Woodcutting;
                case InteractionTool.Pickaxe: return StatType.Mining;
                case InteractionTool.Knife: return onAnimal ? StatType.Hunting : StatType.Farming;
                case InteractionTool.Sword: return StatType.Sword;
                case InteractionTool.Spear: return StatType.Spear;
                case InteractionTool.Bow: return StatType.Archery;
                case InteractionTool.Heal: return StatType.Healing;
                default: return StatType.Building;
            }
        }

        /// <summary>
        /// Hit power / damage of a work hit: 1d4 + stat, rolled once per level (non-villagers: 10). Stats change only
        /// what a hit does, never how fast the hands move: Master Hand (Building 10) hits x1.5 harder instead.
        /// </summary>
        public static int WorkPower(Villager v, StatType stat)
        {
            if (v == null) return 10;
            if (!v.Stats.CanDo(stat)) return 0;
            int power = Mathf.Max(1, v.Stats.Rolled(stat));
            if (stat == StatType.Building && v.Stats.Has(StatType.Building, 10)) power = Mathf.RoundToInt(power * S.masterHandSpeed);
            return power;
        }

        /// <summary>Kept for older callers: the work hit damage.</summary>
        public static int WorkDamage(Villager v, StatType stat) => WorkPower(v, stat);

        public static int BuildPower(Villager v) => WorkPower(v, StatType.Building);

        /// <summary>Seconds of one work hit: always the same natural rhythm (stats change the damage, not the speed).</summary>
        public static float WorkInterval(Villager v, StatType stat) => S.workHitSeconds;

        /// <summary>Critical chance of a build hit (crit counts double): Master Hand 20%, Foreman 35%.</summary>
        public static float BuildCritChance(Villager v) => Has(v, StatType.Building, 15) ? S.foremanCrit : Has(v, StatType.Building, 10) ? S.masterHandCrit : 0f;

        /// <summary>Building wear multiplier of a builder level: 1 - 0.02 x level.</summary>
        public static float DecayMultiplier(int builderLevel) => Mathf.Clamp01(1f - S.wearReductionPerLevel * builderLevel);

        /// <summary>Real seconds for one gold ore in a mine: 30 / H(s) game minutes.</summary>
        public static float GoldOreSeconds(Villager v)
        {
            int level = v != null ? Mathf.Max(1, Level(v, StatType.Mining)) : 10;
            float minutes = S.goldOreMinutes / Mathf.Max(0.1f, H(level));
            if (v != null) minutes /= Mathf.Max(0.1f, v.WorkSpeed(StatType.Mining) / Mathf.Max(0.1f, H(level)));
            var g = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
            return minutes / 60f * g.HourSeconds;
        }

        /// <summary>Kept for older callers.</summary>
        public static float MineSeconds(Villager v) => GoldOreSeconds(v);

        /// <summary>Mining: chance of an extra resource (2.5% x level, the yield cap +100% holds).</summary>
        public static float ExtraResourceChance(Villager v) => v != null ? Mathf.Min(S.yieldCap, S.extraResourcePerLevel * Level(v, StatType.Mining)) : 0f;

        public static float GrowthMultiplier(int farmingLevel) => S.growthBase + S.growthPerLevel * farmingLevel;
        public static float HarvestBonus(Villager v) => v != null ? S.harvestPerLevel * Level(v, StatType.Farming) : 0f;
        public static float LootBonus(Villager v) => v != null ? S.lootPerLevel * Level(v, StatType.Hunting) : 0f;
        public static float FleeDistance(int huntingLevel) => Mathf.Max(0.5f, S.fleeBase - S.fleePerLevel * huntingLevel);

        /// <summary>Catch chance: 20% + 1.5% x level (Bridge Fisherman bonuses added by the caller; max 95%).</summary>
        public static float CatchChance(Villager v) => v != null ? S.catchBase + S.catchPerLevel * Level(v, StatType.Fishing) : 0.2f;
        public static float CastSeconds(Villager v) => Mathf.Max(1f, S.castSecondsBase - S.castSecondsPerLevel * Level(v, StatType.Fishing));

        /// <summary>Bakery speed H(s) (with the baker's work speed).</summary>
        public static float BakingSpeed(Villager v) => v != null ? v.WorkSpeed(StatType.Baking) : 1f;
        public static float FuelSaving(Villager v) => v != null ? S.fuelSavingPerLevel * Level(v, StatType.Baking) : 0f;
        /// <summary>Satiety bonus of food made by a baker: +1% x level, +10% (Perfect Cast) or +20% (Feast Table).</summary>
        public static float SatietyBonus(Villager v)
        {
            if (v == null) return 0f;
            float b = S.satietyPerLevel * Level(v, StatType.Baking);
            if (Has(v, StatType.Baking, 15)) b += S.satiety15;
            else if (Has(v, StatType.Baking, 10)) b += S.satiety10;
            return b;
        }
        /// <summary>Extra fresh days of food made by a baker (Perfect Cast +1, Feast Table +2).</summary>
        public static float FreshnessBonus(Villager v) => Has(v, StatType.Baking, 15) ? S.freshness15 : Has(v, StatType.Baking, 10) ? S.freshness10 : 0f;

        /// <summary>Carry capacity: 10, +5 / +10 / +15 / +20 with the Efficiency milestones (Wood Pile and Reserve Keeper add for wood / stone).</summary>
        public static int CarryCapacity(Villager v, SpawnableDefinition item = null)
        {
            var s = S;
            int cap = s.carryBase;
            if (v == null) return cap;
            if (Has(v, StatType.Efficiency, 20)) cap += s.carry20;
            else if (Has(v, StatType.Efficiency, 15)) cap += s.carry15;
            else if (Has(v, StatType.Efficiency, 10)) cap += s.carry10;
            else if (Has(v, StatType.Efficiency, 5)) cap += s.carry5;
            if (item != null && item.ResourceType == ResourceType.Wood && Has(v, StatType.Woodcutting, 5)) cap += s.carryBonus5;
            if (item != null && (item.ResourceType == ResourceType.SmallStone || item.ResourceType == ResourceType.FlatStone) && Has(v, StatType.Mining, 15))
                cap += s.stoneCarry15;
            return cap;
        }

        /// <summary>Kept for older callers: extra items carried at once.</summary>
        public static int CarryBonus(Villager v, SpawnableDefinition item, bool supplying) => CarryCapacity(v, item) - S.carryBase;

        /// <summary>Material saving of a supplier: 1.5% x Efficiency (Calculating Master -10% more), capped at 40%.</summary>
        public static float MaterialSaving(Villager v)
        {
            if (v == null) return 0f;
            float saving = S.materialSavingPerLevel * Level(v, StatType.Efficiency);
            if (Has(v, StatType.Efficiency, 10)) saving += S.calculatingMasterSaving;
            return Mathf.Min(S.materialSavingCap, saving);
        }

        // ------------------------------------------------------------------ war

        public static float ArcheryRange(Villager v) => v == null ? 10f : S.archeryRangeBase + S.archeryRangePerLevel * Level(v, StatType.Archery);

        /// <summary>Seconds between two arrows: 1.2 / H(s), faster with attack speed bonuses.</summary>
        public static float ArrowInterval(Villager v) => S.arrowSecondsBase / Mathf.Max(0.1f, H(Mathf.Max(1, Level(v, StatType.Archery))) * AttackSpeed(v));

        /// <summary>Seconds between two melee blows: 0.8 / H(s).</summary>
        public static float MeleeInterval(Villager v, StatType weaponStat) =>
            S.swordSecondsBase / Mathf.Max(0.1f, H(Mathf.Max(1, Level(v, weaponStat))) * AttackSpeed(v));

        /// <summary>Attack speed multiplier: Last Word (+25% below 25% HP), Hungry Wolf, War March, slows.</summary>
        public static float AttackSpeed(Villager v)
        {
            if (v == null) return 1f;
            float m = 1f;
            if (Has(v, StatType.Sword, 20) && v.Needs.Health.Normalized < S.lastWordThreshold) m *= 1f + S.lastWordSpeed;
            if (Has(v, StatType.Hunger, 15) && v.Needs.Satiety.Normalized < S.hungryWolfThreshold) m *= 1f + S.hungryWolfBonus;
            foreach (var f in CombatRules.AttackSpeedBonuses) m *= f(v);
            var status = v.Status;
            if (status != null) m *= status.SlowMultiplier;
            return m;
        }

        public static float SpearReach(Villager v) => S.spearReachBase + S.spearReachPerLevel * (v != null ? Level(v, StatType.Spear) : 0);

        /// <summary>Healing wave of a priest: 1d4 + Healing (rolled once per level).</summary>
        public static int HealWave(Villager v) => v != null ? Mathf.Max(1, v.Stats.Rolled(StatType.Healing)) : 0;
        public static float HealingRadius(Villager v) => S.healRadiusBase + S.healRadiusPerLevel * Level(v, StatType.Healing);
        /// <summary>Sacrifice cost per wave from Healing 10: 1d4 + floor(s / 5) (rolled once per level).</summary>
        public static int SacrificeCost(Villager v) => Has(v, StatType.Healing, 10) ? Mathf.Max(1, v.Stats.Rolled2(StatType.Healing)) : 0;

        /// <summary>Tool of a villager who fights without being a soldier (the level 20 milestones).</summary>
        public static InteractionTool FightingTool(Villager v)
        {
            if (v == null) return InteractionTool.Auto;
            if (VillagerRoles.IsSoldier(v.Role)) return VillagerRoles.WeaponFor(v.Role);
            if (!VillagerRoles.IsWorker(v.Role)) return InteractionTool.Auto;
            if (Has(v, StatType.Building, 20)) return InteractionTool.Hammer;
            if (Has(v, StatType.Woodcutting, 20)) return InteractionTool.Axe;
            if (Has(v, StatType.Mining, 20)) return InteractionTool.Pickaxe;
            if (Has(v, StatType.Hunting, 20)) return InteractionTool.Knife;
            return InteractionTool.Auto;
        }

        public static bool CanFight(Unit unit)
        {
            var v = Of(unit);
            if (v == null) return false;
            if (v.IsBard || v.IsCaptive) return false;
            var tool = FightingTool(v);
            return tool != InteractionTool.Auto && v.Stats.CanDo(CombatRules.WeaponStat(tool));
        }

        public static StatType FightStat(InteractionTool tool) => CombatRules.WeaponStat(tool);
    }
}
