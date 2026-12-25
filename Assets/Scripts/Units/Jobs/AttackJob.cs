using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// Attack targets one after the other (nearest first): soldiers with their weapon, workers with the tool of their
    /// level 20 milestone, hunters with the knife. The hit roll and damage follow CombatRules (D&D); the war
    /// milestones add their tricks: Combo, the counter after a block, Cleave and Lunge (Sword), Distance Keeper,
    /// Impale and Whirlwind (Spear), Double Arrow, Flaming Arrows and Arrow Rain (Archery), Harvest Bow (Farming 20).
    /// Hit XP = damage dealt; the one who hit most gets the target's HP when it falls. Hitting the dummy (Kukla)
    /// as training teaches without danger: training never breaks it, every hit gives a little XP (at most three
    /// soldiers on one dummy). An attack order (Saldır) hits it like any other building, so it can be torn down.
    /// </summary>
    public sealed class AttackJob : UnitJob
    {
        readonly List<ICombatTarget> targets;
        readonly Approach approach = new Approach();
        readonly bool training;
        ICombatTarget current;
        float swingTime;
        bool swinging, impactDone;
        bool started;
        int hitsOnCurrent;
        float nextChase;
        static readonly List<ICombatTarget> Around = new List<ICombatTarget>();

        public AttackJob(List<ResourceNode> objects)
        {
            targets = new List<ICombatTarget>();
            foreach (var o in objects) if (o != null) targets.Add(o);
        }

        public AttackJob(List<ICombatTarget> list, bool dummyTraining = false)
        {
            targets = new List<ICombatTarget>(list);
            training = dummyTraining;
        }

        public override string Label => training
            ? $"{(current != null ? current.DisplayName : "Kukla")} ile çalışıyor"
            : current != null ? $"Saldırıyor: {current.DisplayName}" : targets.Count > 1 ? $"Saldırıyor ({targets.Count} hedef)" : "Saldırıyor";

        public ICombatTarget Current => current;
        public override object TargetObject => current != null ? current : targets.Count > 0 ? targets[0] : null;
        bool DirectOrder => !IsRoutine;

        public static InteractionTool WeaponFor(Unit unit, ICombatTarget target)
        {
            var v = unit != null ? unit.Villager : null;
            var role = v != null ? v.Role : VillagerRole.Villager;
            if (VillagerRoles.IsSoldier(role)) return VillagerRoles.WeaponFor(role);
            var tool = StatEffects.FightingTool(v);
            if (tool != InteractionTool.Auto) return tool;
            // Hunters go after animals with the knife
            if (target != null && target.TargetKind == TargetKind.Animal) return InteractionTool.Knife;
            return target is ResourceNode node && node.Definition != null ? node.Definition.Tool : InteractionTool.Pickaxe;
        }

        public static bool CanAttack(Unit unit)
        {
            var v = unit != null ? unit.Villager : null;
            if (v == null) return true;
            if (v.IsBard || v.IsCaptive) return false;
            if (VillagerRoles.IsSoldier(v.Role))
            {
                var weapon = VillagerRoles.WeaponStat(v.Role);
                return !weapon.HasValue || v.Stats.CanDo(weapon.Value);
            }
            return StatEffects.CanFight(unit) || v.Stats.Has(StatType.Farming, 20);
        }

        public override void Begin(Unit unit)
        {
            approach.Reset();
            swinging = false;
            unit.SetWorkAnimation(WeaponFor(unit, targets.Count > 0 ? targets[0] : null), false);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var villager = unit.Villager;
            if (villager != null && villager.Status != null && villager.Status.Disabled) return JobState.Running;
            if (!CombatTargets.Valid(current))
            {
                bool hadTarget = started;
                started = true;
                current = Nearest(unit);
                approach.Reset(hadTarget);
                swinging = false;
                hitsOnCurrent = 0;
                unit.CurrentTarget = current;
                if (villager != null)
                {
                    villager.Memory.comboCount = 0;
                    villager.Memory.firstStrikeDone = false;
                }
                if (current == null)
                {
                    Approach.Release(unit);
                    unit.SetWorkAnimation(unit.WorkTool, false);
                    unit.CurrentTarget = null;
                    return JobState.Done;
                }
            }
            var weapon = WeaponFor(unit, current);
            var stat = CombatRules.WeaponStat(weapon);
            if (villager != null && !villager.Stats.CanDo(stat) && !(weapon == InteractionTool.Pickaxe && villager.Stats.CanDo(StatType.Mining)))
            {
                villager.Say(PH.SymQuestion, 0.5f);
                return JobState.Failed;
            }
            var gameplay = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
            var interaction = MapData.Instance != null ? MapData.Instance.Interaction : InteractionSettings.Fallback;
            var box = current is Building targetBuilding ? targetBuilding.WorkBox : current.Hitbox;
            bool archer = weapon == InteractionTool.Bow;
            bool lancer = weapon == InteractionTool.Spear;
            var status = villager != null ? villager.Status : null;
            bool immobile = status != null && status.IsImmobile;

            if (archer)
            {
                var tower = unit.Host as Building;
                float range = StatEffects.ArcheryRange(villager) * (tower != null ? tower.RangeMultiplierFor(unit) : 1f) +
                              (tower != null ? tower.RangeBonusFor(unit) : 0f);
                if (training) range = Mathf.Min(range, CharacterSettings.Current.scarecrowArcherDistance);
                if (Approach.DistanceTo(unit, box) > range)
                {
                    if (unit.IsPerched || immobile) return Skip(unit);
                    if (!ApproachTarget(unit, box, range - 0.5f, false, out bool lost))
                    {
                        unit.SetWorkAnimation(weapon, false);
                        swinging = false;
                        return lost ? Skip(unit) : JobState.Running;
                    }
                }
                else if (unit.IsMoving) unit.Stop();
            }
            else
            {
                float reach = lancer ? StatEffects.SpearReach(villager) : Approach.Reach(unit);
                if (immobile && Approach.DistanceTo(unit, box) > reach + 0.3f) return Skip(unit);
                if (!immobile && !ApproachTarget(unit, box, reach, !lancer && !current.Moves, out bool failed))
                {
                    unit.SetWorkAnimation(weapon, false);
                    swinging = false;
                    return failed ? Skip(unit) : JobState.Running;
                }
                TryLunge(unit, villager, weapon);
            }

            unit.SetWorkAnimation(weapon, true);
            Vector2 aim = box.center - (Vector2)unit.transform.position;
            unit.Face(aim);
            float interval = archer ? StatEffects.ArrowInterval(villager) : StatEffects.MeleeInterval(villager, stat);
            if (villager == null) interval = archer ? gameplay.archerAttackInterval : gameplay.meleeAttackInterval;
            if (training) interval *= StatSettings.Current.dummyIntervalMultiplier;
            float impact = archer ? gameplay.arrowReleasePoint : interaction.hitImpactPoint;
            if (!swinging)
            {
                swinging = true;
                impactDone = false;
                swingTime = 0f;
                // Distance Keeper (Spear 5): the first thrust at a new target comes at once
                if (lancer && hitsOnCurrent == 0 && villager != null && villager.Stats.Has(StatType.Spear, 5)) swingTime = interval * impact;
                unit.PlaySwing(interval, aim);
            }
            swingTime += deltaTime;
            if (!impactDone && swingTime >= interval * impact)
            {
                impactDone = true;
                if (archer) Shoot(unit, villager, gameplay);
                else Strike(unit, villager, weapon, stat, aim);
            }
            if (swingTime >= interval) swinging = false;
            if (villager != null && !training)
            {
                if (lancer) TryWhirlwind(unit, villager);
                if (archer) TryArrowRain(unit, villager, gameplay);
                TryHarvestBow(unit, villager);
            }
            return JobState.Running;
        }

        bool ApproachTarget(Unit unit, Rect box, float reach, bool workSpot, out bool failed)
        {
            failed = false;
            if (workSpot) return approach.TickWork(unit, box, out failed, current as WorldObject);
            if (!current.Moves) return approach.Tick(unit, box, reach, out failed, current as WorldObject);
            float distance = Approach.DistanceTo(unit, box);
            if (distance <= reach)
            {
                if (unit.IsMoving) unit.Stop();
                return true;
            }
            if (distance > 60f)
            {
                failed = true;
                return false;
            }
            if (!unit.IsMoving || Time.time >= nextChase)
            {
                nextChase = Time.time + 0.5f;
                unit.MoveTo(current.GroundPoint);
            }
            return false;
        }

        // ------------------------------------------------------------------ melee

        /// <summary>The training dummy (Kukla, a Scarecrow building): training hits only teach, attack orders harm it.</summary>
        public static bool IsDummy(ICombatTarget t) => t is Building b && b.Type == BuildingType.Scarecrow;

        /// <summary>A hit on the dummy: no damage; the soldier who hit gets a little XP (StatSettings.dummyHitXp).</summary>
        public static void TrainOnDummy(Villager villager, StatType stat, ICombatTarget dummy)
        {
            if (dummy is Building b) HitShake.Play(b);
            if (villager != null) villager.GainXp(stat, StatSettings.Current.dummyHitXp);
        }

        void Strike(Unit unit, Villager villager, InteractionTool weapon, StatType stat, Vector2 aim)
        {
            var s = StatSettings.Current;
            var interaction = MapData.Instance != null ? MapData.Instance.Interaction : InteractionSettings.Fallback;
            if (interaction.hitLunge > 0f) unit.PlayLunge(aim, interaction.hitLunge);
            if (training && IsDummy(current))
            {
                hitsOnCurrent++;
                TrainOnDummy(villager, stat, current);
                return;
            }
            var hit = CombatRules.MakeHit(unit, current, weapon, false);
            hit.Training = false;
            var target = current;
            if (villager != null)
            {
                var memory = villager.Memory;
                float m = hit.TotalMultiplier;
                // Combo (Sword 10): +10% per consecutive hit on the same target, at most +30%
                if (weapon == InteractionTool.Sword && villager.Stats.Has(StatType.Sword, 10))
                {
                    m *= 1f + Mathf.Min(s.comboMax, s.comboStep * memory.comboCount);
                    memory.comboCount++;
                }
                // Shield Stance (Sword 5): the first hit after a block is harder
                if (memory.afterBlock && villager.Stats.Has(StatType.Sword, 5))
                {
                    m *= 1f + s.afterBlockBonus;
                    memory.afterBlock = false;
                }
                // Distance Keeper (Spear 5): the first hit on an approaching enemy
                if (weapon == InteractionTool.Spear && hitsOnCurrent == 0 && villager.Stats.Has(StatType.Spear, 5)) m *= 1f + s.distanceKeeperBonus;
                // Lunge (Sword 15): the first hit after the lunge counts twice
                if (lunged)
                {
                    m *= 2f;
                    lunged = false;
                }
                hit.Multiplier = m;
            }
            hitsOnCurrent++;
            int dealt = target.ReceiveHit(hit);
            AfterDamage(villager, stat, target, dealt);
            if (villager == null) return;
            // Cleave (Sword 15): a second enemy next to the target, half damage
            if (weapon == InteractionTool.Sword && villager.Stats.Has(StatType.Sword, 15) && Dice.Chance(s.cleaveChance))
            {
                CombatTargets.Around(target.GroundPoint, 1.2f, target.TargetKind, target, unit, Around);
                if (Around.Count > 0)
                {
                    var half = CombatRules.MakeHit(unit, Around[0], weapon, false);
                    half.Multiplier = hit.TotalMultiplier * 0.5f;
                    AfterDamage(villager, stat, Around[0], Around[0].ReceiveHit(half));
                }
            }
            // Impale (Spear 15): the next enemy in line, 75%
            if (weapon == InteractionTool.Spear && villager.Stats.Has(StatType.Spear, 15))
            {
                var dir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
                CombatTargets.Around(target.GroundPoint + dir, 1f, target.TargetKind, target, unit, Around);
                foreach (var t in Around)
                {
                    if (Vector2.Dot(t.GroundPoint - target.GroundPoint, dir) <= 0f) continue;
                    var second = CombatRules.MakeHit(unit, t, weapon, false);
                    second.Multiplier = hit.TotalMultiplier * s.impaleSecond;
                    AfterDamage(villager, stat, t, t.ReceiveHit(second));
                    break;
                }
            }
            // Friendly fire of lancers (20% - Spear%, off at Spear 20): an ally next to the target is hit too
            if (weapon == InteractionTool.Spear && Dice.Chance(CombatRules.FriendlyFire(villager, StatType.Spear, DirectOrder)))
                HitAllyNear(target.GroundPoint, unit, hit);
        }

        /// <summary>XP for the damage dealt; the target's HP to the one who hit most when it falls.</summary>
        void AfterDamage(Villager villager, StatType stat, ICombatTarget target, int dealt)
        {
            if (villager == null || dealt <= 0 || target == null) return;
            villager.GainXp(stat, dealt);
            WorkCredit.Add(target, villager, dealt);
            if (!target.IsAlive)
            {
                var top = WorkCredit.Take(target) ?? villager;
                float hp = target is IHealthDisplay h ? h.MaximumHealth : dealt;
                top.GainXp(stat, hp);
            }
        }

        bool lunged;

        /// <summary>Cleave and Lunge (Sword 15): every 15 seconds leaps up to 3 cells at the target.</summary>
        void TryLunge(Unit unit, Villager villager, InteractionTool weapon)
        {
            if (villager == null || weapon != InteractionTool.Sword || !villager.Stats.Has(StatType.Sword, 15) || current == null) return;
            var s = StatSettings.Current;
            if (Time.time < villager.Memory.lungeReadyAt) return;
            float d = Approach.DistanceTo(unit, current.Hitbox);
            if (d < 1.2f || d > s.lungeCells) return;
            villager.Memory.lungeReadyAt = Time.time + s.lungeSeconds;
            var to = current.GroundPoint - ((current.GroundPoint - (Vector2)unit.transform.position).normalized * 0.7f);
            Effects.Play(FxKind.Dust, unit.transform.position, 0.6f);
            unit.Stop();
            unit.transform.position = new Vector3(to.x, to.y, unit.transform.position.z);
            lunged = true;
        }

        /// <summary>Whirlwind (Spear 20): every 12 s hits every enemy within 2 cells (no hit roll; Dex save halves).</summary>
        void TryWhirlwind(Unit unit, Villager villager)
        {
            if (!villager.Stats.Has(StatType.Spear, 20) || current == null) return;
            var s = StatSettings.Current;
            if (Time.time < villager.Memory.whirlwindReadyAt) return;
            if (Approach.DistanceTo(unit, current.Hitbox) > s.whirlwindRadius) return;
            villager.Memory.whirlwindReadyAt = Time.time + s.whirlwindSeconds;
            CombatTargets.Around(unit.transform.position, s.whirlwindRadius, current.TargetKind, null, unit, Around);
            int level = villager.Stats.Get(StatType.Spear);
            foreach (var t in Around.ToArray())
            {
                var hit = CombatRules.MakeHit(unit, t, InteractionTool.Spear, false);
                hit.Damage = Dice.Roll(1, 6, level);
                hit.DicePart = hit.Damage - level;
                hit.AutoHit = true;
                hit.Save = SaveKind.Dex;
                hit.SaveDC = 8 + level / 2;
                AfterDamage(villager, StatType.Spear, t, t.ReceiveHit(hit));
            }
            // The attack plays fast in four directions
            unit.PlaySwing(0.2f, Vector2.up);
            unit.PlayLunge(Vector2.left, 0.12f);
        }

        /// <summary>Harvest Bow (Farming 20): every 8 s the sickle hits 3 cells in a front arc for 1d6 + Farming.</summary>
        void TryHarvestBow(Unit unit, Villager villager)
        {
            if (!villager.Stats.Has(StatType.Farming, 20) || villager.IsSoldier || current == null) return;
            var s = StatSettings.Current;
            if (Time.time < villager.Memory.harvestBowReadyAt) return;
            if (Approach.DistanceTo(unit, current.Hitbox) > 1.5f) return;
            villager.Memory.harvestBowReadyAt = Time.time + s.harvestBowSeconds;
            var dir = (current.GroundPoint - (Vector2)unit.transform.position).normalized;
            CombatTargets.Around((Vector2)unit.transform.position + dir, 1.5f, current.TargetKind, null, unit, Around);
            int count = 0;
            foreach (var t in Around.ToArray())
            {
                if (count++ >= 3) break;
                var hit = CombatRules.MakeHit(unit, t, InteractionTool.Knife, false);
                hit.Damage = villager.Stats.Rolled2(StatType.Farming);
                hit.DicePart = Mathf.Max(0, hit.Damage - villager.Stats.Base(StatType.Farming));
                AfterDamage(villager, StatType.Farming, t, t.ReceiveHit(hit));
            }
        }

        // ------------------------------------------------------------------ archery

        void Shoot(Unit unit, Villager villager, GameplaySettings gameplay)
        {
            var s = StatSettings.Current;
            var from = (Vector2)unit.transform.position + new Vector2(0f, gameplay.arrowLaunchHeight);
            // A blind archer cannot pick his target: the arrow goes to a random creature near it (friends too)
            var aim = current;
            if (villager != null && villager.Status != null && villager.Status.IsBlind)
            {
                CombatTargets.Around(current.GroundPoint, 3f, TargetKind.Character, null, unit, Around);
                var pool = new List<ICombatTarget>(Around);
                CombatTargets.Around(current.GroundPoint, 3f, current.TargetKind, null, unit, Around);
                pool.AddRange(Around);
                if (pool.Count > 0) aim = pool[Dice.Range(0, pool.Count - 1)];
            }
            var hit = CombatRules.MakeHit(unit, aim, InteractionTool.Bow, true);
            hit.Training = training;
            Arrow.Launch(from, aim, hit, unit, gameplay, 0f, DirectOrder);
            // Double Arrow (Archery 5): sometimes a second arrow right after
            if (villager != null && villager.Stats.Has(StatType.Archery, 5) && Dice.Chance(s.doubleArrowChance))
            {
                var second = CombatRules.MakeHit(unit, current, InteractionTool.Bow, true);
                second.Training = training;
                Arrow.Launch(from + new Vector2(0f, 0.12f), current, second, unit, gameplay, 0.12f, DirectOrder);
            }
            hitsOnCurrent++;
        }

        /// <summary>Arrow Rain (Archery 20): every 20 s nine arrows into a 3x3 area (each its own d20 at advantage).</summary>
        void TryArrowRain(Unit unit, Villager villager, GameplaySettings gameplay)
        {
            if (!villager.Stats.Has(StatType.Archery, 20) || current == null) return;
            var s = StatSettings.Current;
            if (Time.time < villager.Memory.arrowRainReadyAt) return;
            villager.Memory.arrowRainReadyAt = Time.time + s.arrowRainSeconds;
            var center = current.GroundPoint;
            var from = (Vector2)unit.transform.position + new Vector2(0f, gameplay.arrowLaunchHeight);
            for (int i = 0; i < s.arrowRainCount; i++)
            {
                var spot = center + new Vector2(i % 3 - 1, i / 3 - 1);
                // Every creature in the cell is a candidate; friends inside are hit too
                ICombatTarget victim = null;
                CombatTargets.Around(spot, 0.7f, current.TargetKind, null, unit, Around);
                if (Around.Count > 0) victim = Around[0];
                if (victim == null)
                {
                    CombatTargets.Around(spot, 0.7f, TargetKind.Character, null, unit, Around);
                    if (Around.Count > 0) victim = Around[0];
                }
                var hit = CombatRules.MakeHit(unit, victim ?? current, InteractionTool.Bow, true);
                hit.Advantage = true;
                hit.Damage = Dice.Roll(1, 6, villager.Stats.Get(StatType.Archery));
                hit.DicePart = hit.Damage - villager.Stats.Get(StatType.Archery);
                Arrow.LaunchAt(from, spot, victim, hit, unit, gameplay, i * 0.05f);
            }
        }

        public static void HitAllyNear(Vector2 point, Unit attacker, HitInfo hit)
        {
            foreach (var v in Villager.All)
            {
                if (v == null || v.Movement == attacker || !v.IsAlive) continue;
                if (((Vector2)v.transform.position - point).sqrMagnitude > 1f) continue;
                hit.PreRolled = false;
                hit.AutoHit = true;
                v.ReceiveHit(hit);
                return;
            }
        }

        JobState Skip(Unit unit)
        {
            targets.Remove(current);
            current = null;
            Approach.Release(unit);
            return targets.Count > 0 ? JobState.Running : JobState.Failed;
        }

        ICombatTarget Nearest(Unit unit)
        {
            targets.RemoveAll(t => !CombatTargets.Valid(t) || (t is Villager v && v.Movement == unit));
            ICombatTarget best = null;
            float bestDistance = float.MaxValue;
            Vector2 from = unit.transform.position;
            foreach (var t in targets)
            {
                float d = (t.GroundPoint - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = t;
                }
            }
            return best;
        }

        public override void Cancel(Unit unit)
        {
            Approach.Release(unit);
            unit.SetWorkAnimation(unit.WorkTool, false);
            unit.CurrentTarget = null;
        }
    }

    /// <summary>
    /// A flying arrow. The hit roll is made when it leaves the bow: a missed arrow lands beside the target (and may
    /// hit a friend standing there: friendly fire), a hit arrow delivers its damage on landing. Flaming Arrows set
    /// the target alight; on buildings they start a fire now and then.
    /// </summary>
    public class Arrow : MonoBehaviour
    {
        Vector2 start, end;
        float duration, time, arc, delay;
        ICombatTarget target;
        HitInfo hit;
        bool miss;
        bool directOrder;
        Unit shooter;
        SpriteRenderer spriteRenderer;
        GameplaySettings settings;

        public static void Launch(Vector2 from, ICombatTarget target, HitInfo hit, Unit shooter, GameplaySettings settings, float delay = 0f, bool directOrder = false)
        {
            if (!CombatTargets.Valid(target)) return;
            var box = target.Hitbox;
            var to = new Vector2(box.center.x, box.yMin + Mathf.Min(box.height, 0.6f));
            // The roll is made now: a miss flies past
            if (target is ICombatant combatant)
            {
                var status = (target as Component) != null ? (target as Component).GetComponent<StatusEffects>() : null;
                CombatRules.RollToHit(ref hit, combatant.ArmorClass, status != null && status.Helpless);
                hit.PreRolled = true;
            }
            else
            {
                hit.Hit = true;
                hit.PreRolled = true;
            }
            if (!hit.Hit)
            {
                float off = Random.Range(settings.missDistance.x, Mathf.Max(settings.missDistance.x, settings.missDistance.y));
                to = new Vector2(box.center.x, box.yMin) + Random.insideUnitCircle.normalized * off;
            }
            Create(from, to, target, hit, !hit.Hit, shooter, settings, delay, directOrder);
        }

        /// <summary>An arrow at a point (Arrow Rain); the victim (if any) rolls its own d20.</summary>
        public static void LaunchAt(Vector2 from, Vector2 point, ICombatTarget victim, HitInfo hit, Unit shooter, GameplaySettings settings, float delay)
        {
            if (victim is ICombatant combatant)
            {
                CombatRules.RollToHit(ref hit, combatant.ArmorClass);
                hit.PreRolled = true;
            }
            Create(from, point, victim, hit, victim == null || !hit.Hit, shooter, settings, delay, false);
        }

        static void Create(Vector2 from, Vector2 to, ICombatTarget target, HitInfo hit, bool miss, Unit shooter, GameplaySettings settings, float delay, bool directOrder)
        {
            var go = new GameObject("Arrow");
            var arrow = go.AddComponent<Arrow>();
            arrow.settings = settings;
            arrow.spriteRenderer = go.AddComponent<SpriteRenderer>();
            arrow.spriteRenderer.sprite = settings.arrowSprite;
            arrow.spriteRenderer.sortingOrder = short.MaxValue - 60;
            go.transform.localScale = new Vector3(settings.arrowScale, settings.arrowScale, 1f);
            arrow.start = from;
            arrow.end = to;
            float distance = Vector2.Distance(from, to);
            arrow.duration = Mathf.Max(0.05f, distance / Mathf.Max(0.5f, settings.arrowSpeed));
            arrow.arc = settings.arrowArc * distance / 10f;
            arrow.target = target;
            arrow.hit = hit;
            arrow.miss = miss;
            arrow.shooter = shooter;
            arrow.delay = delay;
            arrow.directOrder = directOrder;
            go.transform.position = from;
            if (arrow.spriteRenderer.sprite == null) arrow.spriteRenderer.enabled = false;
            if (delay > 0f) arrow.spriteRenderer.enabled = false;
            arrow.AddTrail();
            // Flaming Arrows: a small flame at the tip
            if (hit.Burn) Effects.Loop(go.transform, FxKind.FireSmall, new Vector2(0.25f, 0f), 0.25f, null, 1);
        }

        static Material trailMaterial;

        void AddTrail()
        {
            if (settings.arrowTrailTime <= 0f) return;
            if (trailMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) trailMaterial = new Material(shader) { name = "Arrow Trail" };
            }
            var trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = settings.arrowTrailTime;
            trail.startWidth = settings.arrowTrailWidth;
            trail.endWidth = 0f;
            var c = settings.arrowTrailColor;
            trail.startColor = c;
            trail.endColor = new Color(c.r, c.g, c.b, 0f);
            trail.sortingOrder = short.MaxValue - 61;
            trail.numCapVertices = 2;
        }

        Vector2 PointAt(float t) => Vector2.Lerp(start, end, t) + Vector2.up * (4f * arc * t * (1f - t));

        void Update()
        {
            if (delay > 0f)
            {
                delay -= Time.deltaTime;
                if (delay > 0f) return;
                if (settings.arrowSprite != null) spriteRenderer.enabled = true;
            }
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            var p = PointAt(t);
            var ahead = PointAt(Mathf.Min(1f, t + 0.02f)) - p;
            if (t >= 1f) ahead = p - PointAt(0.98f);
            transform.position = new Vector3(p.x, p.y, 0f);
            if (ahead.sqrMagnitude > 0.000001f)
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(ahead.y, ahead.x) * Mathf.Rad2Deg);
            if (t < 1f) return;
            if (miss) Missed(p);
            else Landed(p);
            Destroy(gameObject);
        }

        void Missed(Vector2 p)
        {
            var villager = shooter != null ? shooter.Villager : null;
            // Friendly fire: an ally right where the arrow comes down
            if (villager != null && Dice.Chance(CombatRules.FriendlyFire(villager, StatType.Archery, directOrder)))
            {
                foreach (var v in Villager.All)
                {
                    if (v == null || v.Movement == shooter || !v.IsAlive) continue;
                    if (((Vector2)v.transform.position - p).sqrMagnitude > 0.8f) continue;
                    var friendly = hit;
                    friendly.PreRolled = false;
                    friendly.AutoHit = true;
                    v.ReceiveHit(friendly);
                    return;
                }
            }
            StickInGround(p, transform.rotation);
        }

        void Landed(Vector2 p)
        {
            if (!CombatTargets.Valid(target)) return;
            var villager = shooter != null ? shooter.Villager : null;
            if (hit.Training && AttackJob.IsDummy(target))
            {
                AttackJob.TrainOnDummy(villager, StatType.Archery, target);
                return;
            }
            int dealt = target.ReceiveHit(hit);
            if (villager != null && dealt > 0)
            {
                villager.GainXp(StatType.Archery, dealt);
                WorkCredit.Add(target, villager, dealt);
                if (!target.IsAlive)
                {
                    var top = WorkCredit.Take(target) ?? villager;
                    top.GainXp(StatType.Archery, target is IHealthDisplay h ? h.MaximumHealth : dealt);
                }
            }
            // Flaming Arrows on a building: it may catch fire
            if (hit.Burn && target is Building b && Dice.Chance(StatSettings.Current.flamingBuildingChance))
                KingOfNothing.World.Fire.FireSystem.Ignite(b, false);
        }

        void StickInGround(Vector2 point, Quaternion rotation)
        {
            if (settings.stuckArrowGameHours <= 0f) return;
            var sprite = settings.stuckArrowSprite != null ? settings.stuckArrowSprite : settings.arrowSprite;
            if (sprite == null) return;
            var go = new GameObject("Stuck Arrow");
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = MapSorting.Order(point.x, point.y);
            go.transform.position = new Vector3(point.x, point.y + 0.05f, 0f);
            float z = rotation.eulerAngles.z;
            float steep = (z > 90f && z < 270f) ? 235f : -55f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, steep);
            go.transform.localScale = new Vector3(settings.arrowScale, settings.arrowScale, 1f);
            Destroy(go, settings.stuckArrowGameHours * settings.HourSeconds);
        }
    }
}
