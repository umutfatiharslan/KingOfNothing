using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public enum Activity
    {
        Idle,
        PlayerOrder,
        Holding,
        Working,
        Eating,
        Sleeping,
        Recreation,
        Patrol,
        Training,
        DummyTraining,
        Resting,
        Healing,
        Playing,
        Equipping,
        Captive,
        Defending,
    }

    /// <summary>
    /// The daily routine of a villager when the player gives no order: the day plan (work 06-18, free time 18-22,
    /// sleep 22-06 by default), needs first (a hungry one eats,
    /// a wounded one rests in the church: health never comes back by itself), then the block of the plan. Soldiers
    /// guard in work hours and hit the dummy in their free time; priests heal; Ozan only plays. A villager whose mood
    /// collapsed leaves work and sits.
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterBrain : MonoBehaviour
    {
        Villager villager;
        Unit unit;
        UnitWorker worker;
        UnitJob assigned;
        Activity assignedActivity;
        float nextThink;
        float noFoodUntil;
        float noWorkUntil;
        float noRestUntil;
        Building routineHost;
        string doing = "";
        Activity activity;
        int lastHour = -1;
        StatType? currentWorkStat;

        public Activity Activity => activity;
        public string Doing => doing;
        public bool IsSleeping => activity == Activity.Sleeping;
        /// <summary>A point a villager on his routine stops to watch (the Smiling Knight's duel), or null.</summary>
        public static System.Func<Villager, Vector2?> Spectacle;
        /// <summary>The work stat of the routine job being done (favourite work mood, title counters).</summary>
        public StatType? CurrentWorkStat => activity == Activity.Working ? currentWorkStat : null;

        static CharacterSettings C => CharacterSettings.Current;

        void Awake()
        {
            villager = GetComponent<Villager>();
            unit = GetComponent<Unit>();
        }

        void Start()
        {
            worker = unit != null ? unit.Worker : GetComponent<UnitWorker>();
            if (worker != null) worker.Finished += OnJobFinished;
            nextThink = Time.time + Random.Range(0.2f, 0.8f);
        }

        void OnDestroy()
        {
            if (worker != null) worker.Finished -= OnJobFinished;
        }

        void OnJobFinished(UnitJob job, JobState state)
        {
            if (job == null) return;
            if (job.IsRoutine)
            {
                if (state == JobState.Failed && job.TargetObject != null) JobTargets.MarkFailed(job.TargetObject, 45f);
                if (job is EatJob && state == JobState.Failed) noFoodUntil = Time.time + 20f;
                if (job is EnterBuildingJob enter && state == JobState.Done) routineHost = unit.Host as Building;
                if (job is SleepJob && state == JobState.Done) routineHost = unit.Host as Building;
                nextThink = Mathf.Min(nextThink, Time.time + 0.1f);
                return;
            }
            // A player job ended: inside a building the character stays there, otherwise the routine comes back
            if (unit.Host != null) villager.Memory.manualHold = true;
        }

        // ------------------------------------------------------------------ player orders

        /// <summary>
        /// Will the villager follow an order? A collapsed mood refuses half of them (head shake); captives cannot.
        /// Ozan does no work at all.
        /// </summary>
        public bool AcceptOrder(bool isWork)
        {
            if (villager == null || villager.IsDead) return false;
            if (villager.IsCaptive || villager.IsEquipping) return false;
            if (villager.IsBard && isWork)
            {
                Refuse();
                return false;
            }
            if (villager.MoodBand == MoodBand.Collapse && Dice.Chance(C.collapseRefusal))
            {
                Refuse();
                villager.AddJournal(JournalLines.Refused);
                return false;
            }
            if (isWork && villager.Memory.revoltDay == GameCalendar.Day)
            {
                Refuse();
                return false;
            }
            return true;
        }

        void Refuse()
        {
            BodyLanguage.Play(villager, BodyCue.HeadShake, -1f, true);
        }

        public void OnPlayerOrder(bool moveOnly)
        {
            if (villager == null) return;
            villager.Memory.commandBoostUntil = Time.time + StatSettings.Current.agileSeconds;
            villager.Memory.manualHold = moveOnly;
            if (villager.Training.active && !TrainingInside())
            {
                villager.Training.Stop();
            }
            assigned = null;
            routineHost = null;
        }

        /// <summary>Runs somewhere on his own (a revolt, a flight): a routine walk the player can stop.</summary>
        public void RunTo(Vector2 point)
        {
            Assign(new WalkToJob(point, "Kaçıyor"), Activity.Holding);
        }

        public void ResumeRoutine()
        {
            villager.Memory.manualHold = false;
            nextThink = Time.time;
        }

        // ------------------------------------------------------------------ decisions

        void Update()
        {
            if (villager == null || unit == null || villager.IsDead) return;
            int hour = GameClock.CurrentHour;
            if (hour != lastHour)
            {
                lastHour = hour;
                nextThink = Time.time; // a new hour may be a new block of the plan
            }
            if (activity == Activity.Training) TickTraining(GameClock.HoursFromSeconds(Time.deltaTime));
            if (Time.time < nextThink) return;
            nextThink = Time.time + C.thinkInterval;
            Think();
        }

        void Think()
        {
            var status = villager.Status;
            if (status != null && (status.Disabled || status.IsImmobile)) return;
            if (villager.IsCaptive)
            {
                if (worker != null && worker.Current != null) worker.ClearJobs();
                unit.Stop();
                Set(Activity.Captive, "Esir");
                return;
            }
            if (villager.IsEquipping)
            {
                Set(Activity.Equipping, "Kuşanıyor");
                return;
            }
            var current = worker != null ? worker.Current : null;
            // A revolting slave runs for the edge of the map; caught, he idles the day away
            if (villager.Memory.revoltDay == GameCalendar.Day && (current == null || current.IsRoutine))
            {
                Set(Activity.Holding, "İsyan ediyor");
                return;
            }
            // A player job is running
            if (current != null && !current.IsRoutine)
            {
                Set(Activity.PlayerOrder, current.Activity);
                return;
            }
            // Soldiers (and hired warriors) fall on any goblin that comes within their reach by themselves
            if (Defend(current)) return;
            // Something worth watching (the Smiling Knight's duel): villagers on their routine stop and look
            if (Spectacle != null)
            {
                var look = Spectacle(villager);
                if (look.HasValue)
                {
                    if (current != null) worker.ClearJobs();
                    unit.Stop();
                    unit.Face(look.Value - villager.GroundPoint);
                    Set(Activity.Holding, "Düelloyu izliyor");
                    return;
                }
            }
            var block = villager.BlockAt(GameClock.CurrentHour);
            var memory = villager.Memory;
            if (memory.manualHold)
            {
                if (block != ScheduleBlock.Sleep)
                {
                    Set(Activity.Holding, unit.Host is Building h ? $"{h.DisplayName} içinde bekliyor" : "Yerinde bekliyor");
                    return;
                }
                memory.manualHold = false;
            }

            // Inside a building for the routine: stay or come out
            if (unit.Host is Building host && StayInside(host, block)) return;

            // Needs first: hunger, wounds
            if (villager.IsHungry && Time.time >= noFoodUntil)
            {
                if (current is EatJob) { Set(Activity.Eating, current.Activity); return; }
                if (FoodSources.HasSafeFood(villager))
                {
                    Assign(new EatJob(), Activity.Eating);
                    return;
                }
                noFoodUntil = Time.time + 20f;
                villager.Say(PH.Bread, 0.3f);
            }
            if (current is EatJob) { Set(Activity.Eating, current.Activity); return; }
            if (NeedsRest(block) && Time.time >= noRestUntil)
            {
                var church = NearestChurch();
                if (church != null && church.Accepts(unit, out _))
                {
                    Assign(new EnterBuildingJob(church, false), Activity.Resting);
                    return;
                }
                noRestUntil = Time.time + 30f;
            }

            if (villager.IsBard)
            {
                if (block == ScheduleBlock.Sleep) Sleep(current);
                else Play(current);
                return;
            }

            switch (block)
            {
                case ScheduleBlock.Sleep: Sleep(current); break;
                case ScheduleBlock.Recreation:
                    if (TrainingWanted(true)) GoTrain(current);
                    else if (villager.IsSoldier || villager.Origin == VillagerOrigin.Mercenary) DummyOrPatrol(current);
                    else Recreate(current, false);
                    break;
                default: Work(current); break;
            }
        }

        /// <summary>A soldier outdoors attacks the nearest goblin within C.soldierAggroRadius cells.</summary>
        bool Defend(UnitJob current)
        {
            if (!(villager.IsSoldier || villager.IsHired) || unit.Host != null || !AttackJob.CanAttack(unit)) return false;
            if (current is AttackJob && activity == Activity.Defending) return true;
            // walking where the player sent him (away from a fight, too): he does not turn back on his own
            if (villager.Memory.manualHold && unit.IsMoving) return false;
            KingOfNothing.Goblins.Goblin best = null;
            float bestD = C.soldierAggroRadius;
            Vector2 p = villager.GroundPoint;
            foreach (var g in KingOfNothing.Goblins.Goblin.All)
            {
                if (g == null || !g.IsAlive || KingOfNothing.Visuals.FogOfWar.IsHidden(g.GroundPoint)) continue;
                float d = Vector2.Distance(p, g.GroundPoint);
                if (d < bestD)
                {
                    bestD = d;
                    best = g;
                }
            }
            if (best == null) return false;
            Assign(new AttackJob(new List<ICombatTarget> { best }), Activity.Defending);
            return true;
        }

        bool NeedsRest(ScheduleBlock block)
        {
            float hp = villager.Needs.Health.Normalized;
            if (block == ScheduleBlock.Sleep) return false;
            if (block == ScheduleBlock.Recreation) return hp < 0.75f;
            return hp < 0.35f;
        }

        bool StayInside(Building host, ScheduleBlock block)
        {
            bool hungry = villager.IsHungry && Time.time >= noFoodUntil;
            var training = villager.Training;
            // Training in the school
            if (training.active && host.Uid == training.buildingUid)
            {
                if (block == ScheduleBlock.Sleep || !TrainingService.Eligible(villager, out _))
                {
                    host.Release(unit);
                    return false;
                }
                if (hungry && FoodSources.HasSafeFood(villager))
                {
                    training.resumeAfterMeal = true;
                    host.Release(unit);
                    return false;
                }
                Set(Activity.Training, $"{StatInfo.Name(training.stat)} eğitimi");
                return true;
            }
            // Sleeping at home
            if (block == ScheduleBlock.Sleep && (host == routineHost || host.Uid == villager.Memory.homeUid || host.Type == BuildingType.Castle || host.Type == BuildingType.House))
            {
                Set(Activity.Sleeping, $"{host.DisplayName} içinde uyuyor");
                return true;
            }
            // Resting in the church while wounded
            if (host.Type == BuildingType.Church && villager.Needs.Health.Normalized < 0.98f && !hungry && block != ScheduleBlock.Sleep
                && (block == ScheduleBlock.Recreation || villager.Needs.Health.Normalized < 0.6f))
            {
                Set(Activity.Resting, "Kilisede dinleniyor");
                return true;
            }
            // Mining inside a gold mine during work hours
            if (block == ScheduleBlock.Work && host.Info != null && host.Info.IsMine && !hungry && villager.PriorityOf(StatType.Mining) > 0)
            {
                currentWorkStat = StatType.Mining;
                Set(Activity.Working, $"{host.DisplayName} içinde kazıyor");
                return true;
            }
            host.Release(unit);
            routineHost = null;
            return false;
        }

        void Set(Activity a, string text)
        {
            activity = a;
            doing = text;
        }

        void Assign(UnitJob job, Activity a)
        {
            job.IsRoutine = true;
            assigned = job;
            assignedActivity = a;
            worker.Assign(job);
            Set(a, job.Activity);
        }

        bool Keep(UnitJob current, Activity a)
        {
            if (current != null && current.IsRoutine && current == assigned && assignedActivity == a)
            {
                Set(a, current.Activity);
                return true;
            }
            if (current != null && current.IsRoutine) worker.ClearJobs();
            return false;
        }

        // ------------------------------------------------------------------ blocks

        void Sleep(UnitJob current)
        {
            if (Keep(current, Activity.Sleeping))
            {
                if (current is SleepJob s && s.AsleepOnGround)
                {
                    Set(Activity.Sleeping, "Yerde uyuyor");
                    villager.Memory.sleptUnderLantern = KingOfNothing.World.Nature.NightLantern.IsNear(villager.GroundPoint);
                }
                return;
            }
            var bed = Housing.BedFor(villager);
            if (bed != null && JobTargets.RecentlyFailed(bed)) bed = null;
            // Only a bed within reach: no walk across the whole map for a night. With no house near (and far from the
            // settlement too) the villager goes on with his work instead.
            float reach = C.sleepSearchRadius;
            Vector2 at = villager.GroundPoint;
            if (bed != null && (bed.DoorPoint - at).sqrMagnitude > reach * reach) bed = null;
            if (bed == null && (Settlement.Center - at).sqrMagnitude > reach * reach)
            {
                Work(current);
                return;
            }
            var spot = Settlement.Center + Random.insideUnitCircle * 3f;
            Assign(new SleepJob(bed, spot), Activity.Sleeping);
        }

        void Recreate(UnitJob current, bool idle)
        {
            var a = idle ? Activity.Idle : Activity.Recreation;
            if (Keep(current, a)) return;
            Assign(new RecreationJob(idle ? Settlement.Center : Settlement.RecreationCenter, C.recreationRadius, idle), a);
        }

        void Patrol(UnitJob current)
        {
            if (Keep(current, Activity.Patrol)) return;
            Assign(new PatrolJob(Settlement.Center), Activity.Patrol);
        }

        void Play(UnitJob current)
        {
            if (Keep(current, Activity.Playing)) return;
            Assign(new RecreationJob(Settlement.Center, C.recreationRadius * 0.6f, true), Activity.Playing);
        }

        /// <summary>Soldiers' free time: hitting the dummy (deathless learning), else patrolling.</summary>
        void DummyOrPatrol(UnitJob current)
        {
            if (Keep(current, Activity.DummyTraining)) return;
            var dummy = WorkGivers.FreeDummy(villager);
            if (dummy != null)
            {
                Assign(new AttackJob(new List<ICombatTarget> { dummy }, true), Activity.DummyTraining);
                return;
            }
            Patrol(current);
        }

        void Work(UnitJob current)
        {
            if (TrainingWanted(false))
            {
                GoTrain(current);
                return;
            }
            // Mood collapsed: leaves work and sits
            if (villager.MoodBand == MoodBand.Collapse)
            {
                Recreate(current, true);
                Set(Activity.Recreation, "Oturuyor");
                return;
            }
            if (villager.IsSoldier || villager.Origin == VillagerOrigin.Mercenary)
            {
                Patrol(current);
                return;
            }
            var workActivity = villager.Role == VillagerRole.Priest ? Activity.Healing : Activity.Working;
            if (Keep(current, workActivity)) return;
            if (Time.time >= noWorkUntil)
            {
                var job = NextWork(out var stat);
                if (job != null)
                {
                    currentWorkStat = stat;
                    Assign(job, workActivity);
                    return;
                }
                noWorkUntil = Time.time + 3f;
            }
            Recreate(current, true);
        }

        UnitJob NextWork(out StatType stat)
        {
            for (int priority = 1; priority <= 5; priority++)
                foreach (var work in WorkTypes.All)
                {
                    if (villager.PriorityOf(work) != priority) continue;
                    var job = WorkGivers.Find(villager, work);
                    if (job == null) continue;
                    stat = work;
                    return job;
                }
            // Aptitude: in free moments the villager goes to that tool by himself
            stat = StatType.Building;
            return null;
        }

        // ------------------------------------------------------------------ school

        bool TrainingInside()
        {
            var t = villager.Training;
            return t.active && unit.Host is Building b && b.Uid == t.buildingUid;
        }

        bool TrainingWanted(bool recreationBlock)
        {
            var t = villager.Training;
            if (!t.active || (recreationBlock && !t.resumeAfterMeal)) return false;
            return TrainingService.Eligible(villager, out _);
        }

        void GoTrain(UnitJob current)
        {
            if (Keep(current, Activity.Training)) return;
            var b = TrainingService.SchoolOf(villager);
            if (b == null || JobTargets.RecentlyFailed(b)) return;
            villager.Training.resumeAfterMeal = false;
            Assign(new EnterBuildingJob(b, false), Activity.Training);
        }

        void TickTraining(float hours)
        {
            if (!TrainingInside() || hours <= 0f) return;
            if (TrainingService.Tick(villager, hours))
            {
                var b = TrainingService.SchoolOf(villager);
                if (b != null) b.Release(unit);
                nextThink = Time.time;
            }
        }

        Building NearestChurch()
        {
            Building best = null;
            float bestDistance = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.Church || !b.IsUsable) continue;
                float d = Vector2.Distance(villager.transform.position, b.GroundPoint);
                if (d < bestDistance) { bestDistance = d; best = b; }
            }
            return best;
        }
    }

    /// <summary>Walks to a point (warming up at a fire, going somewhere for the routine).</summary>
    public sealed class WalkToJob : UnitJob
    {
        readonly Vector2 point;
        readonly string label;
        bool started;

        public WalkToJob(Vector2 point, string label)
        {
            this.point = point;
            this.label = label;
        }

        public override string Label => label;

        public override void Begin(Unit unit)
        {
            unit.ClearWorkAnimation();
            unit.MoveTo(point);
            started = true;
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (!started) Begin(unit);
            if (unit.IsMoving) return JobState.Running;
            // Stays at the spot until the routine decides otherwise
            return JobState.Running;
        }
    }
}
