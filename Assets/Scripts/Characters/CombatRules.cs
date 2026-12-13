using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// The combat rules (Çekirdek Kurallar 3.7, Stat Tablosu): villagers' attacks (hit bonus floor(stat/2), the
    /// damage rolled once per stat level, % bonuses, milestone effects), the hit roll against Armor Class, critical
    /// hits (the dice part twice), saves, damage reduction (capped at 60%), blocks, status effects, knockback, and the
    /// feedback of hits (bigger effect and a shake on a critical, an empty swing on a miss; numbers only in
    /// developer mode).
    /// </summary>
    public static class CombatRules
    {
        static StatSettings S => StatSettings.Current;
        static readonly Dictionary<Unit, float> StunReadyAt = new Dictionary<Unit, float>();

        /// <summary>Extra % damage of a villager from world systems (Ozan's War March...). Multiplied together.</summary>
        public static readonly List<Func<Villager, float>> DamageBonuses = new List<Func<Villager, float>>();
        /// <summary>Extra attack speed of a villager from world systems (War March +15%...). Multiplied together.</summary>
        public static readonly List<Func<Villager, float>> AttackSpeedBonuses = new List<Func<Villager, float>>();

        /// <summary>The stat that fights with a weapon or tool.</summary>
        public static StatType WeaponStat(InteractionTool weapon)
        {
            switch (weapon)
            {
                case InteractionTool.Sword: return StatType.Sword;
                case InteractionTool.Spear: return StatType.Spear;
                case InteractionTool.Bow: return StatType.Archery;
                case InteractionTool.Hammer: return StatType.Building;
                case InteractionTool.Axe: return StatType.Woodcutting;
                case InteractionTool.Pickaxe: return StatType.Mining;
                case InteractionTool.Knife: return StatType.Hunting;
                case InteractionTool.Heal: return StatType.Healing;
                default: return StatType.Sword;
            }
        }

        static bool Living(ICombatTarget t) =>
            t != null && (t.TargetKind == TargetKind.Animal || t.TargetKind == TargetKind.Character || t.TargetKind == TargetKind.Enemy);

        // ------------------------------------------------------------------ villagers' attacks

        /// <summary>Builds a villager's attack on a target (the hit roll is made by the target).</summary>
        public static HitInfo MakeHit(Unit attacker, ICombatTarget target, InteractionTool weapon, bool ranged)
        {
            var v = attacker != null ? attacker.Villager : null;
            var hit = new HitInfo { Attacker = attacker, Source = v, Weapon = weapon, Ranged = ranged, Multiplier = 1f, BuildingMultiplier = 1f };
            if (v == null)
            {
                hit.Damage = 5;
                hit.DicePart = 5;
                hit.AutoHit = true;
                return hit;
            }
            var s = S;
            var stats = v.Stats;
            var stat = WeaponStat(weapon);
            int level = stats.Get(stat);
            hit.HitBonus = level / 2 + v.HitBonusFromPercent;
            switch (weapon)
            {
                case InteractionTool.Sword:
                case InteractionTool.Spear:
                case InteractionTool.Bow:
                    hit.Damage = stats.Rolled(stat);
                    hit.DicePart = Mathf.Max(0, hit.Damage - stats.Base(stat));
                    break;
                case InteractionTool.Knife:
                    hit.Damage = stats.Rolled(StatType.Hunting);
                    hit.DicePart = Mathf.Max(0, hit.Damage - stats.Base(StatType.Hunting));
                    // Knife Master (Hunting 20): two quick strikes in one swing
                    if (stats.Has(StatType.Hunting, 20))
                    {
                        hit.Damage *= 2;
                        hit.DicePart *= 2;
                    }
                    break;
                default:
                    // Tool fighting of the level 20 milestones: damage = stat
                    hit.Damage = Mathf.Max(1, level);
                    hit.DicePart = 0;
                    break;
            }
            bool living = Living(target);
            // Hunting animals and hitting buildings / objects: no hit roll (special creatures keep theirs)
            if (target != null && (target.TargetKind == TargetKind.Building || target.TargetKind == TargetKind.Object)) hit.AutoHit = true;
            if (target is KingOfNothing.Animals.Sheep sheep && !sheep.IsSpecial) hit.AutoHit = true;

            // % damage bonuses
            float m = 1f;
            float now = GameClock.Now;
            var memory = v.Memory;
            if (now < memory.essenceUntil && memory.essenceKind == (int)NectarKind.Attack) m *= 1f + v.Config.attackNectarBonus;
            if (stats.Has(StatType.Hunger, 15) && v.Needs.Satiety.Normalized < s.hungryWolfThreshold) m *= 1f + s.hungryWolfBonus;
            if (weapon == InteractionTool.Sword && stats.Has(StatType.Sword, 20) && v.Needs.Health.Normalized < s.lastWordThreshold) m *= s.lastWordDamage;
            if (target != null && target.TargetKind == TargetKind.Animal && HuntingPartyNearby(attacker, target)) m *= 1f + s.huntingPartyBonus;
            foreach (var f in DamageBonuses) m *= f(v);
            hit.Multiplier = m;
            // hired warriors never hit harder than their cap
            if (v.IsHired && hit.Damage > v.Config.hiredDamageCap)
            {
                hit.Damage = v.Config.hiredDamageCap;
                hit.DicePart = Mathf.Min(hit.DicePart, hit.Damage);
            }

            // Against structures
            if (target != null && target.TargetKind == TargetKind.Building)
            {
                if (weapon == InteractionTool.Hammer && stats.Has(StatType.Building, 20)) hit.BuildingMultiplier *= s.warHammerStructureMultiplier;
                if (v.Titles.Wears(TitleType.EndOfWalls)) hit.BuildingMultiplier *= 1f + v.Config.endOfWallsBonus;
            }

            // Milestone status effects
            if (weapon == InteractionTool.Hammer && stats.Has(StatType.Building, 20) && living && StunReady(attacker)) hit.StunSeconds = s.stunSeconds;
            if (weapon == InteractionTool.Axe && stats.Has(StatType.Woodcutting, 20) && living) hit.Bleed = true;
            if (weapon == InteractionTool.Pickaxe && stats.Has(StatType.Mining, 20)) hit.ArmorBreak = true;
            if (weapon == InteractionTool.Bow && stats.Has(StatType.Archery, 15)) hit.Burn = true;

            // Advantage / disadvantage
            var targetStatus = target is Component c ? c.GetComponent<StatusEffects>() : null;
            if (targetStatus != null && targetStatus.Helpless) hit.Advantage = true;
            if (ranged && attacker.IsPerched) hit.Advantage = true;
            var myStatus = v.Status;
            if (myStatus != null && (myStatus.IsBlind || (ranged && myStatus.IsStunned))) hit.Disadvantage = true;
            if (KingOfNothing.Core.GameCalendar.IsNight && target != null && !v.IsUnderLight && !LightSource.IsLitAt(target.GroundPoint))
                hit.Disadvantage = true;
            return hit;
        }

        static bool StunReady(Unit attacker)
        {
            if (attacker == null) return false;
            return !StunReadyAt.TryGetValue(attacker, out float t) || Time.time >= t;
        }

        static void StunUsed(Unit attacker)
        {
            if (attacker != null) StunReadyAt[attacker] = Time.time + S.stunCooldown;
        }

        static bool HuntingPartyNearby(Unit attacker, ICombatTarget target)
        {
            float r2 = S.huntingPartyRadius * S.huntingPartyRadius;
            foreach (var other in Villager.All)
            {
                if (other == null || other.Movement == null || other.Movement == attacker || !other.Stats.Has(StatType.Hunting, 15)) continue;
                if (!ReferenceEquals(other.Movement.CurrentTarget, target)) continue;
                if (((Vector2)other.transform.position - (Vector2)attacker.transform.position).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the roll

        /// <summary>
        /// The hit roll: d20 (advantage / disadvantage) + hit bonus &gt;= AC. Natural 1 always misses; a natural 20
        /// (or the crit range) always hits and is critical. Auto hits never roll and are never critical.
        /// </summary>
        public static bool RollToHit(ref HitInfo hit, int armorClass, bool targetHelpless = false)
        {
            if (hit.PreRolled) return hit.Hit;
            if (hit.AutoHit)
            {
                hit.Hit = true;
                hit.Crit = false;
                return true;
            }
            int d20 = Dice.D20(hit.Advantage || targetHelpless, hit.Disadvantage);
            int critFrom = hit.CritFrom > 0 ? hit.CritFrom : 20;
            if (d20 == 1)
            {
                hit.Hit = false;
                hit.Crit = false;
            }
            else if (d20 >= critFrom)
            {
                hit.Hit = true;
                hit.Crit = true;
            }
            else
            {
                hit.Hit = d20 + hit.HitBonus >= armorClass;
                hit.Crit = false;
            }
            if (GameModeManager.IsDeveloperMode && hit.Attacker != null)
                DevNumbers.Show(hit.Attacker.transform, $"d20 {d20}+{hit.HitBonus} / ZS {armorClass}{(hit.Crit ? " KRİTİK" : hit.Hit ? "" : " ıska")}", new Color(0.8f, 0.8f, 1f));
            return hit.Hit;
        }

        /// <summary>Damage after the roll: the dice part twice on a critical, % bonuses, the save (half).</summary>
        public static float RolledDamage(ref HitInfo hit, int saveBonus, bool saveAdvantage = false)
        {
            float damage = hit.Damage + (hit.Crit ? hit.DicePart : 0);
            damage *= hit.TotalMultiplier;
            if (hit.Save != SaveKind.None && hit.SaveDC > 0)
            {
                hit.Saved = Dice.D20(saveAdvantage, false) + saveBonus >= hit.SaveDC;
                if (hit.Saved) damage *= 0.5f;
            }
            return damage;
        }

        public static bool Save(int bonus, int dc, bool advantage = false) => Dice.D20(advantage, false) + bonus >= dc;

        // ------------------------------------------------------------------ villagers as targets

        /// <summary>Temporary Defense on top of the stat: armor, Full Belly, Spear Wall formations, minus armor break.</summary>
        public static int DefenseTotal(Villager v)
        {
            if (v == null) return 0;
            int def = v.Stats.Get(StatType.Defense) + v.ArmorDefense + v.Memory.fullBellyDefense + FormationDefense(v);
            var status = v.Status;
            if (status != null) def -= status.ArmorBroken;
            def -= v.DefensePenalty;
            return def;
        }

        /// <summary>Armor Class = 10 + floor(Defense / 2) (Defense may fall below 0: AC at least 8).</summary>
        public static int ArmorClass(Villager v) => Mathf.Max(8, 10 + Mathf.FloorToInt(DefenseTotal(v) / 2f));

        public static int SaveBonus(Villager v, SaveKind kind)
        {
            if (v == null) return 0;
            switch (kind)
            {
                case SaveKind.Dex: return v.Stats.Get(StatType.WalkSpeed) / 2;
                case SaveKind.Con: return v.Stats.Get(StatType.Health) / 2;
                case SaveKind.Will: return v.Stats.Base(StatType.MoodFactor) / 2;
                default: return 0;
            }
        }

        /// <summary>Spear Wall (Spear 10) of a standing lancer: friends in his 2x2 area get +1 Defense (Whirlwind lancers stack to +5).</summary>
        public static int FormationDefense(Villager v) => FormationBonus(v, 10);

        /// <summary>Impale and Shield Ring (Spear 15): friends in the 2x2 area get +1 Health (max HP +5, not filled).</summary>
        public static int FormationHealth(Villager v) => FormationBonus(v, 15);

        static int FormationBonus(Villager v, int milestone)
        {
            if (v == null) return 0;
            int count = 0;
            bool stacking = false;
            Vector2 p = v.GroundPoint;
            foreach (var other in Villager.All)
            {
                if (other == null || other == v || other.Role != VillagerRole.Lancer || !other.Stats.Has(StatType.Spear, milestone)) continue;
                var u = other.Movement;
                if (u == null || u.IsMoving || u.IsHidden) continue;
                var d = other.GroundPoint - p;
                if (Mathf.Abs(d.x) > 1.5f || Mathf.Abs(d.y) > 1.5f) continue;
                count++;
                if (other.Stats.Has(StatType.Spear, 20)) stacking = true;
            }
            if (count == 0) return 0;
            return stacking ? Mathf.Min(S.formationBonusMax, count) : 1;
        }

        /// <summary>Damage reduction of a villager (capped at 60%): Defense, the Defense nectar, Cover, the first hit, a title.</summary>
        public static float Reduction(Villager v, bool firstHit)
        {
            var s = S;
            float r = s.damageReductionPerLevel * DefenseTotal(v);
            if (GameClock.Now < v.Memory.essenceUntil && v.Memory.essenceKind == (int)NectarKind.Defense) r += v.Config.defenseNectarReduction;
            if (CoverNearby(v)) r += s.cover10;
            if (firstHit && v.Stats.Has(StatType.Defense, 15)) r += s.pushBackFirstHit;
            else if (firstHit && v.Stats.Has(StatType.Defense, 5)) r += s.thickSkin;
            if (v.Titles.Wears(TitleType.ShieldOfComrades)) r += v.Config.shieldTitleReduction;
            return Mathf.Min(s.reductionCap, r);
        }

        static bool CoverNearby(Villager target)
        {
            float r2 = S.coverRadius * S.coverRadius;
            foreach (var v in Villager.All)
            {
                if (v == null || v == target || v.Movement == null || v.Movement.IsHidden || !v.Stats.Has(StatType.Defense, 10)) continue;
                if ((v.GroundPoint - target.GroundPoint).sqrMagnitude <= r2) return true;
            }
            return false;
        }

        /// <summary>A villager is hit (called by Villager.ReceiveHit).</summary>
        public static int HitVillager(Villager target, HitInfo hit)
        {
            if (target == null || hit.Training || target.IsDead || target.IsEquipping) return 0;
            var s = S;
            var stats = target.Stats;
            var memory = target.Memory;
            memory.inFight = true;
            memory.lastCombatTime = Time.time;
            if (hit.SetToOne)
            {
                target.SetHealthToOne();
                Feedback(target, hit, true);
                return 1;
            }
            var status = target.Status;
            if (!RollToHit(ref hit, ArmorClass(target), status != null && status.Helpless))
            {
                Miss(target, hit);
                return 0;
            }
            // Swimmer (Walk 15): sidesteps a blow
            if (stats.Has(StatType.WalkSpeed, 15) && Dice.Chance(s.swimmerDodge) && hit.Save == SaveKind.None)
            {
                BodyLanguage.Play(target, BodyCue.Shrug, 0.4f, true);
                return 0;
            }
            // Shield Stance (Sword 5) and the lancer's block (1.5% per Spear level) against melee
            if (!hit.Ranged && hit.Save == SaveKind.None)
            {
                bool blocked = (target.Role == VillagerRole.Warrior && stats.Has(StatType.Sword, 5) && Dice.Chance(s.shieldBlock5))
                               || (target.Role == VillagerRole.Lancer && Dice.Chance(s.spearBlockPerLevel * stats.Get(StatType.Spear)));
                if (blocked)
                {
                    target.Movement.PlayGuard(0.5f);
                    memory.afterBlock = true;
                    target.CountTitle(TitleCounter.HitsTaken);
                    target.GainXp(StatType.Defense, s.defenseHitXp);
                    return 0;
                }
            }
            float damage = RolledDamage(ref hit, SaveBonus(target, hit.Save), GameClock.Now < memory.purifiedUntil);
            if (hit.Saved) BodyLanguage.Play(target, BodyCue.Shrug, 0.6f, true);
            bool firstHit = !memory.firstHitTaken;
            memory.firstHitTaken = true;
            float before = damage;
            if (!hit.IgnoreReductions) damage *= 1f - Reduction(target, firstHit);
            int final = Mathf.Max(1, Mathf.RoundToInt(damage));
            // Iron Body (Health 15): the first damage of each fight raises a shield
            if (firstHit && stats.Has(StatType.Health, 15))
            {
                memory.shieldAmount = target.MaxHealth * s.ironBodyShield;
                memory.shieldUntil = Time.time + s.ironBodySeconds;
            }
            target.GainXp(StatType.Defense, s.defenseHitXp + Mathf.Max(0f, before - final) * s.defenseBlockXp);
            target.CountTitle(TitleCounter.HitsTaken);
            int done = target.ApplyDamage(final, hit.Attacker);
            if (target.IsDead) return done;
            ApplyStatus(target, hit);
            // Push Back (Defense 15)
            var attacker = hit.Attacker;
            if (attacker != null && !hit.Ranged && stats.Has(StatType.Defense, 15) && Dice.Chance(s.pushBackChance))
            {
                var host = attacker.GetComponent<IStatusHost>();
                if (host == null || !host.ImmuneToStatus) Knockback(attacker, target.GroundPoint, 1f);
            }
            if (hit.KnockbackCells > 0f && !target.ImmuneToStatus) Knockback(target.Movement, hit.Attacker != null ? (Vector2)hit.Attacker.transform.position : target.GroundPoint - Vector2.right, hit.KnockbackCells);
            Feedback(target, hit, false);
            if (done > 0) DevNumbers.Show(target.transform, hit.Crit ? $"-{done}!" : $"-{done}", new Color(1f, 0.4f, 0.35f));
            return done;
        }

        /// <summary>Applies the status effects a hit carries (saves where the rules give one).</summary>
        public static void ApplyStatus(Component target, HitInfo hit)
        {
            if (target == null || hit.Training) return;
            var status = StatusEffects.Of(target);
            var s = S;
            if (hit.StunSeconds > 0f && status.Stun(hit.StunSeconds)) StunUsed(hit.Attacker);
            if (hit.Bleed) status.Bleed(s.bleedPerHour, s.bleedHours);
            if (hit.ArmorBreak) status.BreakArmor(1, s.armorBreakMax, s.armorBreakHours);
            if (hit.Burn) status.Burn();
            if (hit.SlowSeconds > 0f) status.Slow(hit.SlowMultiplier > 0f ? hit.SlowMultiplier : 0.5f, hit.SlowSeconds);
            if (hit.ImmobileSeconds > 0f) status.Immobilize(hit.ImmobileSeconds);
            if (status.IsAsleep) status.Wake();
        }

        /// <summary>Hit feedback: a dust puff, a red flash; a critical shakes the target back and the effect is bigger.</summary>
        public static void Feedback(Component target, HitInfo hit, bool heavy)
        {
            if (target == null) return;
            Vector2 p = target.transform.position;
            bool big = hit.Crit || heavy;
            Effects.Play(FxKind.Dust, p + new Vector2(0f, 0.2f), big ? 0.9f : 0.5f, new Color(1f, 0.92f, 0.85f, 0.85f), 18f);
            TintController.Set(target, TintKey.HitFlash, new Color(1f, 0.25f, 0.2f), 400, 0.3f, 0.15f);
            if (big) BodyLanguage.Play(target, BodyCue.Stagger, 0.35f, true);
        }

        /// <summary>A miss: the weapon swings empty; the target slips aside.</summary>
        public static void Miss(Component target, HitInfo hit)
        {
            if (target == null) return;
            BodyLanguage.Play(target, BodyCue.Shrug, 0.3f, false);
        }

        public static void Knockback(Unit unit, Vector2 from, float distance)
        {
            if (unit == null || unit.IsHidden || unit.IsPerched || distance <= 0f) return;
            Vector2 p = unit.transform.position;
            var dir = p - from;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            var to = p + dir.normalized * distance;
            var map = KingOfNothing.World.MapData.Instance;
            if (map != null && map.IsReady && !map.IsWalkable(KingOfNothing.World.MapData.WorldToCell(to)))
            {
                to = p + dir.normalized * (distance * 0.5f);
                if (!map.IsWalkable(KingOfNothing.World.MapData.WorldToCell(to))) return;
            }
            unit.Stop();
            unit.transform.position = new Vector3(to.x, to.y, unit.transform.position.z);
        }

        /// <summary>Friendly fire share of a weapon stat (20% - stat%; Archery 10+ only on direct orders, Spear off at 20).</summary>
        public static float FriendlyFire(Villager v, StatType weaponStat, bool directOrder)
        {
            if (v == null) return 0f;
            var s = S;
            int level = v.Stats.Get(weaponStat);
            if (weaponStat == StatType.Archery && v.Stats.Has(StatType.Archery, 10))
                return directOrder ? Mathf.Max(0.05f, s.friendlyFireBase - level / 100f) : 0f;
            if (weaponStat == StatType.Spear && v.Stats.Has(StatType.Spear, 20)) return 0f;
            return Mathf.Max(0f, s.friendlyFireBase - level / 100f);
        }
    }
}
