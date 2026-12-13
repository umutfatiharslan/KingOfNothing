using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// Base of the jobs where a villager stands at something and swings a tool at it (tilling, harvesting a field):
    /// walking there, the swing rhythm of the work stat and the impact moment. Subclasses decide what a blow does.
    /// </summary>
    public abstract class SwingJob : UnitJob
    {
        protected readonly Approach approach = new Approach();
        float swingTime;
        bool swinging, impactDone;

        protected abstract Rect Box { get; }
        protected abstract WorldObject Target { get; }
        protected abstract StatType Stat { get; }
        protected virtual InteractionTool Tool => InteractionTool.Knife;
        protected abstract bool StillValid { get; }
        protected abstract bool Finished { get; }
        /// <summary>One blow with the rolled work power.</summary>
        protected abstract void Impact(Unit unit, Villager villager, int power);

        public override object TargetObject => Target;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            swinging = false;
            unit.SetWorkAnimation(Tool, false);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (!StillValid) return JobState.Failed;
            if (Finished) return JobState.Done;
            var villager = unit.Villager;
            if (villager != null && !villager.Stats.CanDo(Stat))
            {
                villager.Say(PH.SymQuestion, 0.5f);
                return JobState.Failed;
            }
            if (!approach.TickWork(unit, Box, out bool failed, Target))
            {
                unit.SetWorkAnimation(Tool, false);
                swinging = false;
                return failed ? JobState.Failed : JobState.Running;
            }
            unit.SetWorkAnimation(Tool, true);
            var aim = Box.center - (Vector2)unit.transform.position;
            unit.Face(aim);
            var settings = MapData.Instance != null ? MapData.Instance.Interaction : InteractionSettings.Fallback;
            float interval = StatEffects.WorkInterval(villager, Stat);
            if (!swinging)
            {
                swinging = true;
                impactDone = false;
                swingTime = 0f;
                unit.PlaySwing(interval, aim);
            }
            swingTime += deltaTime;
            if (!impactDone && swingTime >= interval * settings.hitImpactPoint)
            {
                impactDone = true;
                Impact(unit, villager, StatEffects.WorkPower(villager, Stat));
            }
            if (swingTime >= interval) swinging = false;
            return Finished ? JobState.Done : JobState.Running;
        }

        public override void Cancel(Unit unit)
        {
            Approach.Release(unit);
            unit.SetWorkAnimation(unit.WorkTool, false);
        }
    }

    /// <summary>Tilling or harvesting a field (Farming): every blow adds the farmer's work power to the field.</summary>
    public sealed class FieldWorkJob : SwingJob
    {
        public enum Mode
        {
            Till,
            Harvest,
        }

        readonly Building field;
        readonly FieldPlot plot;
        readonly Mode mode;

        public FieldWorkJob(Building field, Mode mode)
        {
            this.field = field;
            plot = BuildingFeatures.Of<FieldPlot>(field);
            this.mode = mode;
        }

        public override string Label => mode == Mode.Till ? "Tarla sürüyor" : "Hasat ediyor";
        protected override Rect Box => field != null ? field.WorkBox : default;
        protected override WorldObject Target => field;
        protected override StatType Stat => StatType.Farming;
        protected override InteractionTool Tool => mode == Mode.Till ? InteractionTool.Pickaxe : InteractionTool.Knife;
        protected override bool StillValid => field != null && plot != null && plot.Usable && (mode == Mode.Till ? true : plot.Stage == FieldStage.Ripe || plot.Stage == FieldStage.Tilled);
        protected override bool Finished => plot == null || (mode == Mode.Till ? plot.Stage != FieldStage.Untilled : plot.Stage != FieldStage.Ripe);

        protected override void Impact(Unit unit, Villager villager, int power)
        {
            Effects.Play(FxKind.Dust, Box.center + new Vector2(Random.Range(-0.6f, 0.6f), -0.3f), 0.45f, new Color(0.55f, 0.42f, 0.28f, 0.8f));
            if (mode == Mode.Till)
            {
                plot.Till(power);
                villager?.GainXp(StatType.Farming, power);
            }
            else
            {
                villager?.GainXp(StatType.Farming, power);
                if (plot.Harvest(power, villager)) villager?.Say(PH.SymCheck, 0.3f);
            }
        }
    }

    /// <summary>
    /// A job in two legs: first to a source (a well, a store), then to the target. Subclasses decide what is taken
    /// and what is done there; a job may loop back to the source (fire fighting until the fire is out).
    /// </summary>
    public abstract class TwoLegJob : UnitJob
    {
        protected readonly Approach approach = new Approach();
        protected int leg;
        float wait;

        /// <summary>Where to get the thing (null = nothing to fetch, go straight to the target).</summary>
        protected abstract Building Source(Unit unit);
        protected abstract Rect TargetBox { get; }
        protected abstract WorldObject TargetWorld { get; }
        protected abstract bool StillValid { get; }
        /// <summary>At the source: take it. False = the job fails.</summary>
        protected abstract bool TakeAtSource(Unit unit, Building source);
        /// <summary>At the target. Done = finished, Running = go back to the source, Failed.</summary>
        protected abstract JobState UseAtTarget(Unit unit);
        protected virtual bool HasThing(Unit unit) => false;
        protected virtual float UseSeconds => 0.8f;
        /// <summary>Called when the job ends any way while the thing is still carried (put it back).</summary>
        protected virtual void Abandon(Unit unit) { }

        Building source;

        public override object TargetObject => TargetWorld;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            leg = HasThing(unit) ? 1 : 0;
            source = null;
            wait = 0f;
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (!StillValid)
            {
                Abandon(unit);
                return JobState.Failed;
            }
            if (leg == 0)
            {
                if (source == null || !source.IsUsable)
                {
                    source = Source(unit);
                    if (source == null)
                    {
                        Abandon(unit);
                        return JobState.Failed;
                    }
                    approach.Reset();
                }
                var door = source.DoorPoint;
                if (!approach.Tick(unit, new Rect(door.x - 0.4f, door.y - 0.4f, 0.8f, 0.8f), 0.6f, out bool failed, source))
                    return failed ? Fail(unit) : JobState.Running;
                wait += deltaTime;
                if (wait < UseSeconds) return JobState.Running;
                wait = 0f;
                if (!TakeAtSource(unit, source)) return Fail(unit);
                leg = 1;
                approach.Reset();
                return JobState.Running;
            }
            if (!approach.Tick(unit, TargetBox, 0.9f, out bool failedTarget, TargetWorld))
                return failedTarget ? Fail(unit) : JobState.Running;
            unit.Face(TargetBox.center - (Vector2)unit.transform.position);
            wait += deltaTime;
            if (wait < UseSeconds) return JobState.Running;
            wait = 0f;
            var state = UseAtTarget(unit);
            if (state == JobState.Running)
            {
                leg = HasThing(unit) ? 1 : 0;
                source = null;
                approach.Reset();
            }
            return state;
        }

        JobState Fail(Unit unit)
        {
            Abandon(unit);
            return JobState.Failed;
        }

        public override void Cancel(Unit unit)
        {
            Abandon(unit);
            Approach.Release(unit);
        }

        protected static Building NearestStoreWith(Unit unit, SpawnableDefinition item)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || !b.IsPublicStore || b.Inventory.Count(item) <= 0) continue;
                float d = Vector2.Distance(unit.transform.position, b.DoorPoint);
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        public static Building NearestWell(Vector2 from)
        {
            Building best = null;
            float bestD = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.Well || !b.IsUsable) continue;
                float d = Vector2.Distance(from, b.DoorPoint);
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Water from the well (Kuyu): waters a field or a withered bush, or is poured on a fire (smouldering: one
    /// bucket; burning: several, going back to the well between them). The bucket is in the villager's hand.
    /// </summary>
    public sealed class WaterJob : TwoLegJob
    {
        readonly WorldObject target;

        public WaterJob(WorldObject target) => this.target = target;

        bool IsFire => FireSystem.IsOnFire(target);
        public override string Label => IsFire ? "Yangın söndürüyor" : "Suluyor";
        protected override Rect TargetBox => target != null ? target.Hitbox : default;
        protected override WorldObject TargetWorld => target;
        protected override bool StillValid => target != null;
        protected override Building Source(Unit unit) => NearestWell(unit.transform.position);
        protected override bool HasThing(Unit unit) => unit.Villager != null && unit.Villager.Memory.carryingWater;

        protected override bool TakeAtSource(Unit unit, Building well)
        {
            var v = unit.Villager;
            if (v == null) return false;
            v.Memory.carryingWater = true;
            HandItem.Show(unit, PH.WellBucketHand, new Vector2(0.22f, 0.35f));
            return true;
        }

        protected override JobState UseAtTarget(Unit unit)
        {
            var v = unit.Villager;
            Drop(unit);
            if (FireSystem.IsOnFire(target)) return FireSystem.Pour(target, v) ? JobState.Done : JobState.Running;
            if (target is Building b)
            {
                var plot = BuildingFeatures.Of<FieldPlot>(b);
                if (plot != null) plot.Water(v);
            }
            else if (target is Gatherable g) g.Water();
            Effects.Play(FxKind.WaterSplash, target.GroundPoint + new Vector2(0f, 0.2f), 0.6f);
            return JobState.Done;
        }

        static void Drop(Unit unit)
        {
            if (unit.Villager != null) unit.Villager.Memory.carryingWater = false;
            HandItem.Hide(unit, PH.WellBucketHand);
        }

        protected override void Abandon(Unit unit) => Drop(unit);
    }

    /// <summary>Takes a seed from a store and sows a tilled field.</summary>
    public sealed class SowJob : TwoLegJob
    {
        readonly Building field;
        readonly FieldPlot plot;
        bool carrying;

        public SowJob(Building field)
        {
            this.field = field;
            plot = BuildingFeatures.Of<FieldPlot>(field);
        }

        public override string Label => "Tohum ekiyor";
        protected override Rect TargetBox => field != null ? field.WorkBox : default;
        protected override WorldObject TargetWorld => field;
        protected override bool StillValid => plot != null && plot.Usable && plot.CanPlantNow;
        static SpawnableDefinition Seed => CharacterSettings.Current.seed;
        protected override Building Source(Unit unit) => Seed != null ? NearestStoreWith(unit, Seed) : null;
        protected override bool HasThing(Unit unit) => carrying;

        protected override bool TakeAtSource(Unit unit, Building store)
        {
            int need = Mathf.Max(1, WorldRules.Current.seedsPerField);
            if (store.Inventory.Count(Seed) < need || store.Withdraw(Seed, need) < need) return false;
            carrying = true;
            return true;
        }

        protected override JobState UseAtTarget(Unit unit)
        {
            if (!plot.Plant(unit.Villager)) return JobState.Failed;
            carrying = false;
            Effects.Play(FxKind.Dust, field.GroundPoint, 0.6f, new Color(0.5f, 0.38f, 0.25f, 0.8f));
            return JobState.Done;
        }

        protected override void Abandon(Unit unit)
        {
            if (!carrying || Seed == null) return;
            carrying = false;
            Building.Deposit(Seed, Mathf.Max(1, WorldRules.Current.seedsPerField));
        }
    }

    /// <summary>Carries wood from the stores to a house hearth, a campfire or a torch pole.</summary>
    public sealed class RefuelJob : TwoLegJob
    {
        readonly Building target;
        int carried;

        public RefuelJob(Building target) => this.target = target;

        public override string Label => "Yakacak taşıyor";
        protected override Rect TargetBox => target != null ? (target.Type == BuildingType.House ? DoorBox : target.WorkBox) : default;
        Rect DoorBox
        {
            get
            {
                var d = target.DoorPoint;
                return new Rect(d.x - 0.4f, d.y - 0.4f, 0.8f, 0.8f);
            }
        }
        protected override WorldObject TargetWorld => target;
        protected override bool StillValid => target != null && target.IsUsable && Space > 0;
        static SpawnableDefinition Wood => CharacterSettings.Current.wood;
        protected override Building Source(Unit unit) => Wood != null ? NearestStoreWith(unit, Wood) : null;
        protected override bool HasThing(Unit unit) => carried > 0;

        int Space
        {
            get
            {
                var hearth = BuildingFeatures.Of<Hearth>(target);
                if (hearth != null) return hearth.SpaceForWood;
                var fire = BuildingFeatures.Of<FuelFire>(target);
                return fire != null ? fire.SpaceForWood : 0;
            }
        }

        protected override bool TakeAtSource(Unit unit, Building store)
        {
            int want = Mathf.Min(Space, StatEffects.CarryCapacity(unit.Villager, Wood));
            carried = store.Withdraw(Wood, Mathf.Max(1, want));
            if (carried <= 0) return false;
            unit.SetCarrying(ResourceType.Wood);
            return true;
        }

        protected override JobState UseAtTarget(Unit unit)
        {
            var v = unit.Villager;
            int used = 0;
            var hearth = BuildingFeatures.Of<Hearth>(target);
            if (hearth != null) used = hearth.AddWood(carried, v != null && v.Stats.Has(StatType.Baking, 5));
            var fire = BuildingFeatures.Of<FuelFire>(target);
            if (fire != null) used = fire.AddWood(carried);
            if (v != null && used > 0) v.GainXp(StatType.Efficiency, StatSettings.Current.carryXpPerItem * used);
            carried -= used;
            Abandon(unit);
            return used > 0 ? JobState.Done : JobState.Failed;
        }

        protected override void Abandon(Unit unit)
        {
            unit.SetCarrying(ResourceType.None);
            if (carried > 0 && Wood != null) Building.Deposit(Wood, carried);
            carried = 0;
        }
    }

    /// <summary>Picks a Night Lantern essence (player order "Çiçek Topla").</summary>
    public sealed class PickEssenceJob : UnitJob
    {
        readonly LanternFlower flower;
        readonly Approach approach = new Approach();
        float wait;

        public PickEssenceJob(LanternFlower flower) => this.flower = flower;

        public override string Label => "Çiçek topluyor";
        public override object TargetObject => flower;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            wait = 0f;
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (flower == null || !flower.EssenceReady) return JobState.Failed;
            if (!approach.Tick(unit, flower.Hitbox, 0.8f, out bool failed, flower)) return failed ? JobState.Failed : JobState.Running;
            if (!LanternFlower.CanPickNow)
            {
                unit.Villager?.Say(PH.SymSun, 0.6f);
                return JobState.Failed;
            }
            BodyLanguage.Play(unit, BodyCue.Crouch, 1.2f);
            wait += deltaTime;
            if (wait < 1.2f) return JobState.Running;
            flower.TryPick(unit.Villager, out _);
            return JobState.Done;
        }

        public override void Cancel(Unit unit) => Approach.Release(unit);
    }

    /// <summary>
    /// Putting on (or taking off) a soldier's gear in the Kışla: the villager goes inside for 8 seconds and comes out
    /// with the new class (Köylüler: military).
    /// </summary>
    public sealed class EquipJob : UnitJob
    {
        readonly Building barracks;
        readonly VillagerRole role;
        readonly Approach approach = new Approach();
        bool inside;
        float until;

        public EquipJob(Building barracks, VillagerRole role)
        {
            this.barracks = barracks;
            this.role = role;
        }

        public override string Label => role == VillagerRole.Villager ? "Zırhını çıkarıyor" : "Kuşanıyor";
        public override object TargetObject => barracks;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            inside = false;
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var v = unit.Villager;
            if (barracks == null || !barracks.IsUsable || v == null) return JobState.Failed;
            if (!inside)
            {
                var door = barracks.DoorPoint;
                if (!approach.Tick(unit, new Rect(door.x - 0.3f, door.y - 0.3f, 0.6f, 0.6f), 0.5f, out bool failed, barracks))
                    return failed ? JobState.Failed : JobState.Running;
                if (!barracks.Enter(unit)) return JobState.Failed;
                inside = true;
                until = Time.time + CharacterSettings.Current.equipSeconds;
                v.Memory.equipUntil = until;
                return JobState.Running;
            }
            if (Time.time < until) return JobState.Running;
            // SetRole writes the journal line (gear on / gear off)
            v.SetRole(role);
            barracks.Release(unit);
            return JobState.Done;
        }

        public override void Cancel(Unit unit)
        {
            Approach.Release(unit);
            if (inside && barracks != null) barracks.Release(unit);
            if (unit.Villager != null) unit.Villager.Memory.equipUntil = 0f;
        }
    }

    /// <summary>
    /// Fishing (Balıkçılık) from the shore or, with Bridge Fisherman (10), from a bridge: every cast takes the
    /// fisher's cast time and catches a fish with his catch chance. The fish lies at his feet for the haulers. Bridge
    /// Fisherman also pulls up small bones and skulls; Precious Catch (15) sometimes brings gold coins, wood or stone
    /// (and now and then a scroll); with Net and Hook (20) every fish comes out cooked. Patient Rod (5): fishing
    /// lifts the mood.
    /// </summary>
    public sealed class FishJob : UnitJob
    {
        readonly Approach approach = new Approach();
        Vector2 spot;
        Vector2 water;
        bool onBridge;
        int shoreCells;
        bool hasSpot;
        float castTime;
        float moodHours;
        float startedAt;

        Unit fisher;

        public override string Label => "Balık tutuyor";
        /// <summary>The fisher himself (a failed search for water is remembered for him).</summary>
        public override object TargetObject => fisher;

        public override void Begin(Unit unit)
        {
            fisher = unit;
            startedAt = GameClock.Now;
            approach.Reset();
            hasSpot = FindSpot(unit, out spot, out water, out onBridge, out shoreCells);
            castTime = 0f;
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var v = unit.Villager;
            if (!hasSpot || v == null || !v.Stats.CanDo(StatType.Fishing)) return JobState.Failed;
            if (!approach.Tick(unit, new Rect(spot.x - 0.3f, spot.y - 0.3f, 0.6f, 0.6f), 0.4f, out bool failed))
            {
                if (failed) HandItem.Hide(unit, PH.FishingRod);
                return failed ? JobState.Failed : JobState.Running;
            }
            unit.Face(water - (Vector2)unit.transform.position);
            HandItem.Show(unit, PH.FishingRod, new Vector2(0.3f, 0.3f));
            var s = StatSettings.Current;
            // Patient Rod (5): fishing lifts the mood
            if (v.Stats.Has(StatType.Fishing, 5))
            {
                v.Memory.patientRodUntil = Time.time + 1f;
                moodHours += GameClock.HoursFromSeconds(deltaTime);
                if (moodHours >= 1f)
                {
                    moodHours -= 1f;
                    v.AddMood(s.patientRodMood);
                }
            }
            // After a game hour the fisher looks around for other work (the routine decides again)
            if (GameClock.Now - startedAt >= 1f && castTime <= 0f)
            {
                HandItem.Hide(unit, PH.FishingRod);
                return JobState.Done;
            }
            castTime += deltaTime;
            if (castTime < StatEffects.CastSeconds(v)) return JobState.Running;
            castTime = 0f;
            Effects.Play(FxKind.WaterSplash, water, 0.5f);
            v.GainXp(StatType.Fishing, s.fishCastXp);
            float chance = StatEffects.CatchChance(v);
            if (onBridge && v.Stats.Has(StatType.Fishing, 10)) chance += s.bridgeBonus + s.shoreCellBonus * Mathf.Min(shoreCells, s.shoreCellsMax);
            if (!Dice.Chance(Mathf.Min(s.catchMax, chance))) return JobState.Running;
            Catch(unit, v, s);
            return JobState.Running;
        }

        void Catch(Unit unit, Villager v, StatSettings s)
        {
            var c = CharacterSettings.Current;
            var map = MapData.Instance;
            var feet = MapData.WorldToCell(unit.transform.position);
            var area = new RectInt(feet, Vector2Int.one);
            var drops = new List<DropEntry>();
            // Precious Catch (15): an item instead of the fish
            if (v.Stats.Has(StatType.Fishing, 15) && Dice.Chance(s.preciousChance))
            {
                if (Dice.Chance(s.preciousScrollShare))
                    KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.Water, unit.transform.position, 100f, v);
                else
                {
                    int pick = Dice.Range(1, 3);
                    var gold = map != null ? map.Gameplay.goldCoin : null;
                    if (pick == 1 && gold != null) drops.Add(new DropEntry(gold, Dice.Range(1, 3)));
                    else if (pick == 2 && c.wood != null) drops.Add(new DropEntry(c.wood, 1));
                    else if (c.stone != null) drops.Add(new DropEntry(c.stone, 1));
                }
                v.GainXp(StatType.Fishing, s.fishItemXp);
                v.Say(PH.SymStar, 0.4f);
            }
            else
            {
                var fish = v.Stats.Has(StatType.Fishing, 20) && c.cookedFish != null ? c.cookedFish : c.rawFish;
                if (fish != null) drops.Add(new DropEntry(fish, 1));
                v.GainXp(StatType.Fishing, s.fishCatchXp);
                // Bridge Fisherman (10): bones and skulls come up too
                if (v.Stats.Has(StatType.Fishing, 10))
                {
                    int roll = Dice.Range(1, 100);
                    if (roll <= s.fishBoneMax && c.smallBone != null) drops.Add(new DropEntry(c.smallBone, 1));
                    else if (roll <= s.fishSkullMax && c.skull != null) drops.Add(new DropEntry(c.skull, 1));
                }
            }
            if (map != null && drops.Count > 0) ItemDropper.Drop(drops, area, null, map);
        }

        /// <summary>A land cell at the water (or a bridge cell over it) near the villager, at most 30 cells away.</summary>
        static bool FindSpot(Unit unit, out Vector2 spot, out Vector2 water, out bool bridge, out int shoreCells)
        {
            spot = water = Vector2.zero;
            bridge = false;
            shoreCells = 0;
            var map = MapData.Instance;
            if (map == null) return false;
            var v = unit.Villager;
            bool bridges = v != null && v.Stats.Has(StatType.Fishing, 10);
            var from = MapData.WorldToCell(Settlement.Center);
            var me = MapData.WorldToCell(unit.transform.position);
            float best = float.MaxValue;
            for (int r = 1; r <= 30; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    var c = new Vector2Int(me.x + dx, me.y + dy);
                    if (!map.InBounds(c) || !map.IsWalkable(c)) continue;
                    bool isBridge = map.IsBridge(c);
                    if (isBridge && !bridges) continue;
                    if (!isBridge && !map.IsLand(c)) continue;
                    var w = WaterNeighbour(map, c);
                    if (!w.HasValue) continue;
                    float d = (c - me).sqrMagnitude + (c - from).sqrMagnitude * 0.25f;
                    if (d >= best) continue;
                    best = d;
                    spot = MapData.CellCenter(c);
                    water = MapData.CellCenter(w.Value);
                    bridge = isBridge;
                    shoreCells = isBridge ? DistanceToLand(map, c) : 0;
                }
                if (best < float.MaxValue) return true;
            }
            return false;
        }

        static Vector2Int? WaterNeighbour(MapData map, Vector2Int c)
        {
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                var n = c + d;
                if (map.InBounds(n) && map.IsWater(n) && !map.IsBridge(n)) return n;
            }
            return null;
        }

        static int DistanceToLand(MapData map, Vector2Int c)
        {
            for (int r = 1; r <= 6; r++)
                foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    if (map.IsLand(c + d * r)) return r;
            return 6;
        }

        public override void Cancel(Unit unit)
        {
            Approach.Release(unit);
            HandItem.Hide(unit, PH.FishingRod);
        }
    }
}

namespace KingOfNothing.Units
{
    /// <summary>
    /// Fire Carrier (Ateş Taşıyıcı; Zaman: heat sources): the villager lights a torch with one wood from the stores
    /// and stands next to a working villager, warming everybody within 2 cells. He does not work himself. A torch
    /// lasts 6 game hours; then he fetches another wood.
    /// </summary>
    public sealed class FireCarrierJob : UnitJob
    {
        readonly Villager warmed;
        readonly Approach approach = new Approach();
        float torchUntil = -1f;
        KingOfNothing.World.Climate.HeatSource heat;
        LightSource glow;
        Building store;
        Unit carrier;

        public FireCarrierJob(Villager warmed) => this.warmed = warmed;

        public override string Label => warmed != null ? $"{warmed.DisplayName} için ateş taşıyor" : "Ateş taşıyor";
        public override object TargetObject => carrier;
        static SpawnableDefinition Wood => CharacterSettings.Current.wood;

        public override void Begin(Unit unit)
        {
            carrier = unit;
            approach.Reset();
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (warmed == null || warmed.IsDead || warmed == unit.Villager) return End(unit, JobState.Done);
            var r = WorldRules.Current;
            if (GameClock.Now >= torchUntil)
            {
                Light(unit, false);
                // a new torch: one wood from the nearest store
                if (store == null || !store.IsUsable || store.Inventory.Count(Wood) <= 0)
                {
                    store = null;
                    float best = float.MaxValue;
                    foreach (var b in Building.All)
                    {
                        if (b == null || !b.IsPublicStore || Wood == null || b.Inventory.Count(Wood) <= 0) continue;
                        float d = Vector2.Distance(unit.transform.position, b.DoorPoint);
                        if (d < best)
                        {
                            best = d;
                            store = b;
                        }
                    }
                    if (store == null) return End(unit, JobState.Failed);
                    approach.Reset();
                }
                var door = store.DoorPoint;
                if (!approach.Tick(unit, new Rect(door.x - 0.4f, door.y - 0.4f, 0.8f, 0.8f), 0.6f, out bool failedStore, store))
                    return failedStore ? End(unit, JobState.Failed) : JobState.Running;
                if (store.Withdraw(Wood, r.fireCarrierWood) < r.fireCarrierWood) return End(unit, JobState.Failed);
                torchUntil = GameClock.Now + r.fireCarrierHours;
                approach.Reset();
            }
            Light(unit, true);
            var target = (Vector2)warmed.transform.position;
            if (Vector2.Distance(unit.transform.position, target) > 1.4f)
            {
                if (!unit.IsMoving || Vector2.Distance(unit.Destination, target) > 1f) unit.MoveTo(target + new Vector2(0.8f, 0f));
            }
            else if (unit.IsMoving) unit.Stop();
            return JobState.Running;
        }

        void Light(Unit unit, bool on)
        {
            if (on)
            {
                if (heat == null) heat = KingOfNothing.World.Climate.HeatSource.Add(unit.gameObject, WorldRules.Current.fireCarrierRadius);
                if (glow == null) glow = LightSource.Add(unit.gameObject, WorldRules.Current.fireCarrierRadius + 1f, 0.8f);
                heat.lit = glow.lit = true;
                if (!HandItem.IsShowing(unit, PH.Torch)) HandItem.Show(unit, PH.Torch, new Vector2(0.25f, 0.45f));
            }
            else
            {
                if (heat != null) heat.lit = false;
                if (glow != null) glow.lit = false;
                HandItem.Hide(unit, PH.Torch);
            }
        }

        JobState End(Unit unit, JobState state)
        {
            Light(unit, false);
            if (heat != null) Object.Destroy(heat);
            if (glow != null) Object.Destroy(glow);
            heat = null;
            glow = null;
            return state;
        }

        public override void Cancel(Unit unit)
        {
            Approach.Release(unit);
            End(unit, JobState.Done);
        }
    }
}

namespace KingOfNothing.Units
{
    /// <summary>Walks up to a point and does one thing there (pick up a scroll...).</summary>
    public sealed class ReachJob : UnitJob
    {
        readonly Vector2 point;
        readonly string label;
        readonly System.Action<Villager> action;
        float retryAt;
        int retries;

        readonly bool keepLook;

        public ReachJob(Vector2 point, string label, System.Action<Villager> action, bool keepLook = false)
        {
            this.point = point;
            this.label = label;
            this.action = action;
            this.keepLook = keepLook;
        }

        public override string Label => label;
        public override object TargetObject => point;

        public override void Begin(Unit unit)
        {
            // keepLook: the pawn keeps the tool of his last work in his hands (carrying his slots)
            if (!keepLook) unit.ClearWorkAnimation();
            unit.MoveTo(point);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (((Vector2)unit.transform.position - point).sqrMagnitude <= 1.44f)
            {
                unit.Stop();
                if (unit.Villager != null) action?.Invoke(unit.Villager);
                return JobState.Done;
            }
            if (unit.IsMoving) return JobState.Running;
            if (Time.time < retryAt) return JobState.Running;
            if (++retries > 3) return JobState.Failed;
            retryAt = Time.time + 1f;
            unit.MoveTo(point);
            return JobState.Running;
        }
    }
}
