using System.Collections.Generic;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Units
{
    public enum TargetKind
    {
        Object,
        Building,
        Animal,
        Character,
        /// <summary>Goblins and other enemies of the kingdom.</summary>
        Enemy,
    }

    /// <summary>Saving throws (Çekirdek Kurallar 3.7): Dex (explosions, areas, immobility), Con (bleed, burn, poison), Will (fear, song, mind).</summary>
    public enum SaveKind
    {
        None,
        Dex,
        Con,
        Will,
    }

    /// <summary>
    /// One attack (Çekirdek Kurallar: D&D combat). The attacker fills the dice and bonuses; the target makes the hit
    /// roll against its own Armor Class (d20 + hit bonus &gt;= AC; natural 20 = critical, the dice part counts twice;
    /// natural 1 = miss), lets saves halve area damage, applies its damage reduction (capped at 60%) and the status
    /// effects. Hunting animals and hitting buildings / objects need no hit roll.
    /// </summary>
    public struct HitInfo
    {
        /// <summary>Total rolled damage before % bonuses (the fixed value of the stat level, or the creature's dice).</summary>
        public int Damage;
        /// <summary>The dice part of Damage (counted twice on a critical hit).</summary>
        public int DicePart;
        /// <summary>The blow never does more than this, critical and bonuses included (hired warriors); 0 = no limit.</summary>
        public int DamageCap;
        /// <summary>Product of the % damage bonuses (0 = none).</summary>
        public float Multiplier;
        /// <summary>Extra multiplier against buildings and structures (goblins' building multiplier, War Hammer x2).</summary>
        public float BuildingMultiplier;
        public int HitBonus;
        /// <summary>No hit roll (hunting animals, hitting buildings and objects, area effects with saves).</summary>
        public bool AutoHit;
        public bool Advantage;
        public bool Disadvantage;
        /// <summary>Lowest d20 that is a critical hit (0 = 20).</summary>
        public int CritFrom;
        public Unit Attacker;
        /// <summary>The attacking creature (villager, goblin, sheep...) for Gifts, retaliation and XP.</summary>
        public Component Source;
        public InteractionTool Weapon;
        public bool Ranged;
        // Status effects carried by the hit
        public float StunSeconds;
        public bool Bleed;
        public bool ArmorBreak;
        public bool Burn;
        public float SlowSeconds;
        public float SlowMultiplier;
        public float KnockbackCells;
        public float ImmobileSeconds;
        /// <summary>Hits on the dummy (Kukla): no damage to living things, only training.</summary>
        public bool Training;
        /// <summary>Area damage: a save of this kind against the DC halves it.</summary>
        public SaveKind Save;
        public int SaveDC;
        /// <summary>Ignores every reduction and immunity (Executioner's Grace sets the target's HP to 1 instead).</summary>
        public bool SetToOne;
        public bool IgnoreReductions;
        /// <summary>Fire damage (Burn ticks, burning buildings) for resistances.</summary>
        public bool Fire;
        /// <summary>The hit roll was already made by the attacker (arrows decide at launch); Hit and Crit hold the result.</summary>
        public bool PreRolled;
        /// <summary>Results written by the target.</summary>
        public bool Hit;
        public bool Crit;
        public bool Saved;

        public float TotalMultiplier => Multiplier <= 0f ? 1f : Multiplier;

        public static HitInfo Simple(int damage, Unit attacker, InteractionTool weapon, bool ranged = false) =>
            new HitInfo { Damage = damage, Attacker = attacker, Weapon = weapon, Ranged = ranged, AutoHit = true };

        /// <summary>Area damage with a save (explosions, whirlwinds, Arms of the Mother...).</summary>
        public static HitInfo Area(int damage, Component source, SaveKind save, int dc) =>
            new HitInfo { Damage = damage, DicePart = damage, Source = source, AutoHit = true, Save = save, SaveDC = dc };
    }

    public interface ICombatTarget
    {
        bool IsAlive { get; }
        string DisplayName { get; }
        Rect Hitbox { get; }
        Vector2 GroundPoint { get; }
        TargetKind TargetKind { get; }
        bool Moves { get; }
        GameObject gameObject { get; }
        int ReceiveHit(HitInfo hit);
    }

    /// <summary>A living target with D&D numbers (villagers, goblins, special creatures).</summary>
    public interface ICombatant : ICombatTarget
    {
        int ArmorClass { get; }
        int SaveBonus(SaveKind kind);
        /// <summary>Belongs to the player's side (villagers, soldiers, mercenaries).</summary>
        bool IsPlayerSide { get; }
    }

    public static class CombatTargets
    {
        public static bool Valid(ICombatTarget t) => t != null && (t as Object) != null && t.IsAlive;

        /// <summary>Enemies, characters, animals or buildings around a point.</summary>
        public static void Around(Vector2 point, float radius, TargetKind kind, ICombatTarget except, Unit attacker, List<ICombatTarget> result)
        {
            result.Clear();
            float r2 = radius * radius;
            switch (kind)
            {
                case TargetKind.Animal:
                    foreach (var s in KingOfNothing.Animals.Sheep.All)
                        if (s != null && s.IsAlive && !ReferenceEquals(s, except) && (s.GroundPoint - point).sqrMagnitude <= r2) result.Add(s);
                    break;
                case TargetKind.Character:
                    foreach (var v in KingOfNothing.Characters.Villager.All)
                        if (v != null && v.IsAlive && !ReferenceEquals(v, except) && (attacker == null || v.Movement != attacker) &&
                            (v.GroundPoint - point).sqrMagnitude <= r2) result.Add(v);
                    break;
                case TargetKind.Building:
                    foreach (var b in KingOfNothing.World.Buildings.Building.All)
                        if (b != null && b.CanBeHit && !ReferenceEquals(b, except) && (b.GroundPoint - point).sqrMagnitude <= r2) result.Add(b);
                    break;
                case TargetKind.Enemy:
                    foreach (var e in Enemies)
                        if (e != null && e.IsAlive && !ReferenceEquals(e, except) && (e.GroundPoint - point).sqrMagnitude <= r2 && (IsHidden == null || !IsHidden(e))) result.Add(e);
                    break;
            }
        }

        /// <summary>Enemies the kingdom cannot pick as a target right now (inside a Smoke Cover).</summary>
        public static System.Func<ICombatTarget, bool> IsHidden;

        /// <summary>Every living enemy of the kingdom (goblins, hostile creatures); filled by their components.</summary>
        public static readonly List<ICombatTarget> Enemies = new List<ICombatTarget>();
    }
}
