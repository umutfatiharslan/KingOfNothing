using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// Where food can be taken from. Cooked, fresh food first; raw meat and fish only when nothing cooked is left (they
    /// cost health); rotten food is the very last resort (it costs even more health).
    /// </summary>
    public static class FoodSources
    {
        static readonly List<WorldObject> Nearby = new List<WorldObject>();

        /// <summary>Anything that is food can be eaten (raw and rotten food hurt).</summary>
        public static bool CanEat(Villager v, SpawnableDefinition item) => item != null && item.IsFood;

        static bool IsRottenPile(WorldObject o)
        {
            var f = o != null ? o.GetComponent<KingOfNothing.World.Nature.ItemFreshness>() : null;
            return f != null && f.Rotten;
        }

        /// <summary>0 cooked and fresh, 1 raw, 2 rotten.</summary>
        static int Tier(SpawnableDefinition item, bool rotten) => rotten ? 2 : item.IsRawFood ? 1 : 0;

        /// <summary>The best food within reach: the lowest tier first (stores before piles), then the nearest.</summary>
        public static bool Find(Villager v, out Building store, out SpawnableDefinition storeItem, out WorldObject pile)
        {
            store = null;
            storeItem = null;
            pile = null;
            Vector2 from = v.transform.position;
            int bestTier = int.MaxValue;
            float best = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || !b.IsPublicStore) continue;
                foreach (var slot in b.Inventory.Slots)
                {
                    if (slot == null || slot.count <= 0 || !CanEat(v, slot.item)) continue;
                    bool onlyRotten = slot.item.Spoils && b.Inventory.FreshCount(slot.item) <= 0;
                    int tier = Tier(slot.item, onlyRotten);
                    float d = Vector2.Distance(from, b.GroundPoint);
                    if (tier < bestTier || (tier == bestTier && d < best))
                    {
                        bestTier = tier;
                        best = d;
                        store = b;
                        storeItem = slot.item;
                    }
                }
            }
            var map = MapData.Instance;
            if (map == null) return store != null;
            int r = CharacterSettings.Current.foodSearchRadius;
            var cell = MapData.WorldToCell(from);
            Nearby.Clear();
            map.CollectObjects(new RectInt(cell.x - r, cell.y - r, r * 2, r * 2), Nearby);
            foreach (var o in Nearby)
            {
                if (o == null || o.IsCarried || !(o is ResourceNode node) || !node.IsCollectable) continue;
                var item = StockLootJob.StoredItemOf(o.Definition);
                if (!CanEat(v, item)) continue;
                int tier = Tier(item, IsRottenPile(o));
                float d = Vector2.Distance(from, o.GroundPoint);
                // a store of the same tier stays first
                if (tier < bestTier || (tier == bestTier && store == null && d < best))
                {
                    bestTier = tier;
                    best = d;
                    pile = o;
                    store = null;
                    storeItem = null;
                }
            }
            return store != null || pile != null;
        }

        public static bool PileIsRotten(WorldObject o) => IsRottenPile(o);

        /// <summary>The best food in the villager's own slots (cooked before raw), or null.</summary>
        public static InventoryItem Pocket(Villager v, out SpawnableDefinition food, out int tier)
        {
            food = null;
            tier = int.MaxValue;
            InventoryItem best = null;
            if (v == null) return null;
            foreach (var it in v.Inventory)
            {
                if (it == null || !it.Stackable) continue;
                var def = StockLootJob.StoredItemOf(ItemNames.Definition(it.id));
                if (!CanEat(v, def)) continue;
                int t = Tier(def, false);
                if (t >= tier) continue;
                tier = t;
                best = it;
                food = def;
            }
            return best;
        }

        /// <summary>The best food: the villager's own slots when they are as good as the nearest store or pile.</summary>
        public static bool Find(Villager v, out Building store, out SpawnableDefinition storeItem, out WorldObject pile, out InventoryItem pocket)
        {
            bool found = FindAny(v, out store, out storeItem, out pile, out pocket);
            if (!found) return false;
            int tier = pocket != null ? Tier(StockLootJob.StoredItemOf(ItemNames.Definition(pocket.id)), false)
                : store != null && storeItem != null ? Tier(storeItem, storeItem.Spoils && store.Inventory.FreshCount(storeItem) <= 0)
                : pile != null ? Tier(StockLootJob.StoredItemOf(pile.Definition), IsRottenPile(pile)) : 0;
            if (SafeToEat(v, tier)) return true;
            store = null;
            storeItem = null;
            pile = null;
            pocket = null;
            return false;
        }

        /// <summary>
        /// Raw and rotten food cost health: a villager never eats a portion that would kill him, and eats rotten food
        /// only as the last resort, when his belly is empty.
        /// </summary>
        public static bool SafeToEat(Villager v, int tier)
        {
            if (v == null || tier <= 0) return true;
            var c = CharacterSettings.Current;
            bool iron = v.Stats.Has(StatType.Hunger, 10);
            float cost = tier >= 2 ? c.rottenHealthLoss * (iron ? 0.5f : 1f) : iron ? 0f : c.rawFoodHealthLoss;
            if (v.CurrentHealth - cost <= 1f) return false;
            if (tier >= 2 && v.Needs.Satiety.current > 0f) return false;
            return true;
        }

        /// <summary>Whether there is any food the villager would eat now (the brain asks this before an EatJob).</summary>
        public static bool HasSafeFood(Villager v) => Find(v, out _, out _, out _, out _);

        static bool FindAny(Villager v, out Building store, out SpawnableDefinition storeItem, out WorldObject pile, out InventoryItem pocket)
        {
            bool found = Find(v, out store, out storeItem, out pile);
            pocket = Pocket(v, out var food, out int pocketTier);
            if (pocket == null) return found;
            int other = int.MaxValue;
            if (store != null && storeItem != null)
                other = Tier(storeItem, storeItem.Spoils && store.Inventory.FreshCount(storeItem) <= 0);
            else if (pile != null)
                other = Tier(StockLootJob.StoredItemOf(pile.Definition), IsRottenPile(pile));
            if (pocketTier <= other)
            {
                store = null;
                storeItem = null;
                pile = null;
                return true;
            }
            pocket = null;
            return found;
        }
    }

    /// <summary>Goes to a store (or a food pile), takes one meal and eats it. Fine Dine (Hunger 20) eats one more when full.</summary>
    public sealed class EatJob : UnitJob
    {
        readonly Approach approach = new Approach { FrontAllowed = true };
        Building store;
        SpawnableDefinition storeItem;
        WorldObject pile;
        InventoryItem pocket;
        SpawnableDefinition eating;
        bool eatingRotten;
        int portions;
        const int MaxPortions = 4;
        float eatTime = -1f;
        bool extraMeal;

        public override string Label => eating != null ? $"{eating.DisplayName} yiyor" : "Yemeğe gidiyor";
        public override object TargetObject => pile;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            unit.ClearWorkAnimation();
            var v = unit.Villager;
            if (v != null) FoodSources.Find(v, out store, out storeItem, out pile, out pocket);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var v = unit.Villager;
            if (v == null) return JobState.Failed;
            if (eating != null)
            {
                eatTime -= deltaTime;
                if (eatTime > 0f) return JobState.Running;
                v.Eat(eating, eatingRotten);
                eating = null;
                eatingRotten = false;
                portions++;
                // portions are small: he eats on until he is comfortably fed (at most a few portions)
                if (portions < MaxPortions && v.Needs.Satiety.current < CharacterSettings.Current.eatThreshold + 25f
                    && FoodSources.Find(v, out store, out storeItem, out pile, out pocket))
                {
                    // topping up never with raw food: every raw portion costs health, so one is enough per meal
                    if (NextIsRaw()) return JobState.Done;
                    if (pocket != null) return TakeFood(v) ? JobState.Running : JobState.Done;
                    // topping up never with rotten food
                    bool rottenOnly = (pile != null && FoodSources.PileIsRotten(pile))
                        || (store != null && storeItem != null && storeItem.Spoils && store.Inventory.FreshCount(storeItem) <= 0);
                    if (rottenOnly) return JobState.Done;
                    approach.Reset();
                    return JobState.Running;
                }
                // Fine Dine: one more meal when the belly is full
                if (!extraMeal && v.Stats.Has(StatType.Hunger, 20) && v.Needs.Satiety.current >= v.Needs.Satiety.max - 0.5f)
                {
                    extraMeal = true;
                    if (TakeFood(v)) return JobState.Running;
                }
                return JobState.Done;
            }
            if (pocket != null) return TakeFood(v) ? JobState.Running : JobState.Failed;
            if (store == null && pile == null) return JobState.Failed;
            if (store != null)
            {
                if (!store.IsUsable || storeItem == null || store.Inventory.Count(storeItem) <= 0) return JobState.Failed;
                if (!approach.TickWork(unit, store.WorkBox, out bool failed, store)) return failed ? JobState.Failed : JobState.Running;
                Approach.Release(unit);
            }
            else
            {
                if (pile == null || pile.IsCarried) return JobState.Failed;
                var area = new Rect(pile.Area.position, pile.Area.size);
                if (!approach.Tick(unit, area, Approach.Reach(unit), out bool failed, pile)) return failed ? JobState.Failed : JobState.Running;
            }
            return TakeFood(v) ? JobState.Running : JobState.Failed;
        }

        bool TakeFood(Villager v)
        {
            if (pocket != null)
            {
                // from his own slots, where he stands
                var food = StockLootJob.StoredItemOf(ItemNames.Definition(pocket.id));
                if (food == null || v.TakeFrom(pocket, 1) == 0)
                {
                    pocket = null;
                    return false;
                }
                if (pocket.Count <= 0 || !ContainsPocket(v, pocket)) pocket = null;
                eating = food;
                eatingRotten = false;
            }
            else if (store != null)
            {
                if (storeItem == null || !store.Inventory.TakePortion(storeItem, true, out var portion)) return false;
                eating = storeItem;
                eatingRotten = portion != null && portion.rotten;
            }
            else
            {
                if (pile == null || pile.IsCarried) return false;
                eating = StockLootJob.StoredItemOf(pile.Definition);
                eatingRotten = FoodSources.PileIsRotten(pile);
                if (pile.Amount > 1) pile.AddAmount(-1);
                else
                {
                    pile.Remove();
                    pile = null;
                }
            }
            // the body may have weakened on the way (starving): a portion that would kill him now is put back
            if (eating != null && !FoodSources.SafeToEat(v, eating.IsRawFood ? (eatingRotten ? 2 : 1) : eatingRotten ? 2 : 0))
            {
                PutBack(v);
                eating = null;
                eatingRotten = false;
                return false;
            }
            eatTime = CharacterSettings.Current.mealSeconds;
            return eating != null;
        }

        /// <summary>A portion taken but not eaten goes back: into the store it came from, else on the ground at his feet.</summary>
        void PutBack(Villager v)
        {
            if (eating == null) return;
            if (store != null && store.IsUsable && store.Stock(eating, 1) > 0) return;
            var map = MapData.Instance;
            if (map == null) return;
            var cell = MapData.WorldToCell(v.transform.position);
            ItemDropper.Drop(new List<DropEntry> { new DropEntry(eating, 1) }, new RectInt(cell, Vector2Int.one), null, map);
        }

        bool NextIsRaw()
        {
            SpawnableDefinition next = null;
            if (pocket != null) next = StockLootJob.StoredItemOf(ItemNames.Definition(pocket.id));
            else if (store != null) next = storeItem;
            else if (pile != null) next = StockLootJob.StoredItemOf(pile.Definition);
            return next != null && next.IsRawFood;
        }

        static bool ContainsPocket(Villager v, InventoryItem item)
        {
            foreach (var it in v.Inventory) if (it == item) return true;
            return false;
        }

        public override void Cancel(Unit unit) => Approach.Release(unit);
    }

    /// <summary>Goes home (house, army house for soldiers, church for priests, else the castle) and sleeps inside; without a bed on the ground.</summary>
    public sealed class SleepJob : UnitJob
    {
        readonly Building bed;
        readonly Approach approach = new Approach();
        Vector2 spot;
        bool asleep;

        public SleepJob(Building bed, Vector2 groundSpot)
        {
            this.bed = bed;
            spot = groundSpot;
        }

        public override string Label => asleep ? "Yerde uyuyor" : bed != null ? $"{bed.DisplayName} içinde uyumaya gidiyor" : "Uyumaya gidiyor";
        public override object TargetObject => bed;
        public bool AsleepOnGround => asleep;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            unit.ClearWorkAnimation();
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (asleep) return JobState.Running;
            if (bed != null)
            {
                if (!bed.Accepts(unit, out _)) return JobState.Failed;
                var door = bed.DoorPoint;
                if (!approach.Tick(unit, new Rect(door.x - 0.3f, door.y - 0.3f, 0.6f, 0.6f), 0.35f, out bool failed))
                    return failed ? JobState.Failed : JobState.Running;
                // Entering clears the jobs: the brain sees the character sleeping inside
                bed.Enter(unit);
                return JobState.Done;
            }
            if (!approach.Tick(unit, new Rect(spot.x - 0.2f, spot.y - 0.2f, 0.4f, 0.4f), 0.4f, out bool lost))
            {
                if (!lost) return JobState.Running;
            }
            asleep = true;
            unit.Stop();
            return JobState.Running;
        }

        public override void Cancel(Unit unit) => asleep = false;
    }

    /// <summary>Recreation: wanders around the castle / church and chats with others who are free.</summary>
    public sealed class RecreationJob : UnitJob
    {
        readonly Vector2 center;
        readonly float radius;
        readonly bool idle;
        float pauseUntil;
        float chatUntil;
        Unit chatPartner;
        bool walking;

        public RecreationJob(Vector2 center, float radius, bool idle = false)
        {
            this.center = center;
            this.radius = radius;
            this.idle = idle;
        }

        public override string Label => idle ? "Boşta" : chatPartner != null && Time.time < chatUntil ? "Sohbet ediyor" : "Dinleniyor";
        public bool Chatting => chatPartner != null && Time.time < chatUntil;

        public override void Begin(Unit unit) => unit.ClearWorkAnimation();

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (Chatting)
            {
                if (chatPartner != null) unit.Face(chatPartner.transform.position - unit.transform.position);
                return JobState.Running;
            }
            chatPartner = null;
            if (walking)
            {
                if (unit.IsMoving) return JobState.Running;
                walking = false;
                pauseUntil = Time.time + Random.Range(2f, 5f);
                if (!idle) TryChat(unit);
                return JobState.Running;
            }
            if (Time.time < pauseUntil) return JobState.Running;
            var map = MapData.Instance;
            for (int i = 0; i < 6; i++)
            {
                var p = center + Random.insideUnitCircle * radius;
                if (map != null && map.IsReady && !map.IsWalkable(MapData.WorldToCell(p))) continue;
                unit.MoveTo(p);
                walking = true;
                break;
            }
            if (!walking) pauseUntil = Time.time + 2f;
            return JobState.Running;
        }

        void TryChat(Unit unit)
        {
            foreach (var other in Unit.All)
            {
                if (other == null || other == unit || other.IsHidden || other.Worker == null) continue;
                if (!(other.Worker.Current is RecreationJob job) || job.idle || job.Chatting) continue;
                if (Vector2.Distance(other.transform.position, unit.transform.position) > 3f) continue;
                float seconds = CharacterSettings.Current.chatSeconds;
                chatPartner = other;
                chatUntil = Time.time + seconds;
                job.chatPartner = unit;
                job.chatUntil = chatUntil;
                job.walking = false;
                other.Stop();
                // Chatting: they turn to each other; a joke now and then lifts the mood a little
                unit.Face(other.transform.position - unit.transform.position);
                other.Face(unit.transform.position - other.transform.position);
                if (unit.Villager != null && Random.value < 0.2f) unit.Villager.AddMood(CharacterSettings.Current.eventSmall);
                if (other.Villager != null && Random.value < 0.2f) other.Villager.AddMood(CharacterSettings.Current.eventSmall);
                return;
            }
        }
    }

    /// <summary>
    /// Soldiers walk a ring around the settlement and watch out for enemies (attacking any hostile within the
    /// detection radius; there are no enemies in the game yet).
    /// </summary>
    public sealed class PatrolJob : UnitJob
    {
        readonly Vector2 center;
        float pauseUntil;
        bool walking;
        AttackJob fight;

        /// <summary>Hostile things soldiers attack on sight (filled when enemies exist).</summary>
        public static readonly List<ICombatTarget> Hostiles = new List<ICombatTarget>();

        public PatrolJob(Vector2 center) => this.center = center;

        public override string Label => fight != null ? fight.Label : "Devriye geziyor";

        public override void Begin(Unit unit) => unit.ClearWorkAnimation();

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (fight != null)
            {
                var state = fight.Tick(unit, deltaTime);
                if (state == JobState.Running) return JobState.Running;
                fight = null;
            }
            var c = CharacterSettings.Current;
            var enemy = NearestHostile(unit, c.detectRadius);
            if (enemy != null)
            {
                fight = new AttackJob(new List<ICombatTarget> { enemy });
                fight.Begin(unit);
                return JobState.Running;
            }
            if (walking)
            {
                if (unit.IsMoving) return JobState.Running;
                walking = false;
                pauseUntil = Time.time + c.patrolPause;
            }
            if (Time.time < pauseUntil) return JobState.Running;
            var map = MapData.Instance;
            for (int i = 0; i < 8; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(c.patrolRadiusMin, c.patrolRadiusMax);
                if (map != null && map.IsReady && !map.IsWalkable(MapData.WorldToCell(p))) continue;
                unit.MoveTo(p);
                walking = true;
                break;
            }
            return JobState.Running;
        }

        static ICombatTarget NearestHostile(Unit unit, float radius)
        {
            Hostiles.RemoveAll(h => !CombatTargets.Valid(h));
            ICombatTarget best = null;
            float bestDistance = radius;
            foreach (var h in Hostiles)
            {
                float d = Vector2.Distance(h.GroundPoint, unit.transform.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = h;
                }
            }
            return best;
        }

        public override void Cancel(Unit unit) => fight?.Cancel(unit);
    }

    /// <summary>
    /// A priest heals a wounded villager (Stat Tablosu: Healing): a wave every 3 seconds of 1d4 + Healing (rolled once
    /// per level). Prayer (5) adds a long prayer, Sacrifice (10) heals everyone around and costs the priest his own HP
    /// (he can no longer heal himself), Purification (15) washes away every status effect.
    /// </summary>
    public sealed class PriestHealJob : UnitJob
    {
        readonly Villager patient;
        readonly Approach approach = new Approach();
        float nextWave;
        float giveUpAt;

        public PriestHealJob(Villager patient) => this.patient = patient;

        public override string Label => $"{(patient != null ? patient.DisplayName : "?")} iyileştiriyor";
        public override object TargetObject => patient;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            giveUpAt = Time.time + 40f;
            unit.SetWorkAnimation(InteractionTool.Heal, false);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var priest = unit.Villager;
            if (priest == null || patient == null || patient.Movement == null || patient.Movement.IsHidden) return JobState.Failed;
            if (patient.Needs.Health.current >= patient.Needs.Health.max - 0.5f) return Finish(unit);
            if (Time.time > giveUpAt) return Finish(unit);
            float reach = Mathf.Max(1f, StatEffects.HealingRadius(priest));
            float distance = Vector2.Distance(unit.transform.position, patient.transform.position);
            if (distance > reach)
            {
                unit.SetWorkAnimation(InteractionTool.Heal, false);
                if (!unit.IsMoving || Time.time > nextWave) unit.MoveTo(patient.transform.position);
                nextWave = Time.time + 0.5f;
                return JobState.Running;
            }
            if (unit.IsMoving) unit.Stop();
            unit.SetWorkAnimation(InteractionTool.Heal, true);
            unit.Face(patient.transform.position - unit.transform.position);
            if (Time.time < nextWave) return JobState.Running;
            var s = StatSettings.Current;
            nextWave = Time.time + s.healWaveSeconds;
            unit.PlaySwing(Mathf.Min(1f, s.healWaveSeconds * 0.8f));
            float amount = StatEffects.HealWave(priest);
            if (priest.Titles.Wears(TitleType.KeeperOfLife)) amount *= 1f + priest.Config.keeperHealBonus;
            var healed = new List<Villager> { patient };
            // Sacrifice (Healing 10): the healing becomes an area; every wave costs the priest his own HP
            bool sacrifice = priest.Stats.Has(StatType.Healing, 10);
            if (sacrifice)
            {
                int cost = StatEffects.SacrificeCost(priest);
                if (priest.Needs.Health.current <= cost) return Finish(unit);
                float radius = StatEffects.HealingRadius(priest);
                foreach (var other in Villager.All)
                    if (other != null && other != patient && other != priest && !other.Movement.IsHidden &&
                        Vector2.Distance(other.transform.position, patient.transform.position) <= radius)
                        healed.Add(other);
                priest.LoseHealth(cost, "feda");
            }
            healed.Remove(priest);
            foreach (var h in healed)
            {
                h.Heal(amount, priest);
                // Prayer (Healing 5): the prayed one's heart is lighter for an hour
                if (priest.Stats.Has(StatType.Healing, 5) && h == patient)
                {
                    h.AddHealOverTime(priest.Stats.Get(StatType.Healing) * 2f * s.healWaveSeconds / s.prayerSeconds, s.healWaveSeconds);
                    h.Memory.prayedUntil = GameClock.Now + 1f;
                    BodyLanguage.Play(priest, BodyCue.Kneel, s.healWaveSeconds, true);
                }
                // Purification (Healing 15): every status effect is washed away; saves are easier for an hour
                if (priest.Stats.Has(StatType.Healing, 15))
                {
                    h.Status.ClearAll();
                    h.Memory.purifiedUntil = GameClock.Now + s.purificationAdvantageHours;
                }
                KingOfNothing.Visuals.Effects.HealRing(h.transform, 0.8f);
            }
            return JobState.Running;
        }

        JobState Finish(Unit unit)
        {
            unit.SetWorkAnimation(InteractionTool.Heal, false);
            // Keeper of Life: counts the villagers brought back to health
            if (patient != null && unit.Villager != null && patient.Needs.Health.Normalized >= 0.99f) unit.Villager.CountTitle(TitleCounter.Heals);
            return JobState.Done;
        }
    }

    /// <summary>Holy Halo (Healing 10): a priest makes a stump grow back (100%).</summary>
    public sealed class RegrowStumpJob : UnitJob
    {
        readonly StumpObject stump;
        readonly Approach approach = new Approach();

        public RegrowStumpJob(StumpObject stump) => this.stump = stump;

        public override string Label => "Kütüğü filizlendiriyor";
        public override object TargetObject => stump;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            unit.SetWorkAnimation(InteractionTool.Heal, false);
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (stump == null || stump.IsRegrowing) return JobState.Done;
            if (!approach.Tick(unit, stump.Hitbox, 1.2f, out bool failed, stump)) return failed ? JobState.Failed : JobState.Running;
            unit.SetWorkAnimation(InteractionTool.Heal, true);
            unit.PlaySwing(1f);
            // Sacrifice (Healing 10): a touched stump sprouts for sure within a day
            stump.BeginRegrow(24f, 0f);
            HealSparkles.Burst(new Rect(stump.GroundPoint.x - 0.5f, stump.GroundPoint.y - 0.1f, 1f, 0.8f), new Color(0.45f, 1f, 0.5f));
            return JobState.Done;
        }
    }

    /// <summary>
    /// A baker runs the furnace: brings the inputs of a recipe from the stores, works the furnace (it only runs with
    /// a baker), and carries the gold coins / meals to a store when the furnace is full or nothing is left to make.
    /// Cooks when the stores hold fewer meals than CharacterSettings.foodStockTarget, otherwise makes coins.
    /// </summary>
    public sealed class FurnaceJob : UnitJob
    {
        readonly Building furnace;
        readonly Approach approach = new Approach();
        UnitJob step;
        int recipe = -1;
        int failures;
        float idleSince = -1f;

        public FurnaceJob(Building furnace) => this.furnace = furnace;

        public override string Label => recipe >= 0 && furnace != null && furnace.Info != null && recipe < furnace.Info.Recipes.Count
            ? $"Fırın: {furnace.Info.Recipes[recipe].name}" : "Fırında çalışıyor";
        public override object TargetObject => furnace;
        public override bool KeepsLoot => true;

        public override void Begin(Unit unit)
        {
            approach.Reset();
            unit.SetWorkAnimation(InteractionTool.Hammer, false);
        }

        /// <summary>Recipe to make next (-1 = nothing possible).</summary>
        public static int ChooseRecipe(Building furnace, Villager baker)
        {
            if (furnace == null || furnace.Info == null || !furnace.IsUsable) return -1;
            var recipes = furnace.Info.Recipes;
            int meals = 0;
            foreach (var pair in Building.TreasuryContents()) if (pair.Key != null && pair.Key.IsFood && !pair.Key.IsRawFood) meals += pair.Value;
            bool wantFood = meals < CharacterSettings.Current.foodStockTarget;
            int fallback = -1;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (!Available(furnace, recipes[i], baker)) continue;
                if (recipes[i].cooking == wantFood) return i;
                if (fallback < 0) fallback = i;
            }
            return fallback;
        }

        /// <summary>The inputs are in the furnace or in the stores.</summary>
        static bool Available(Building furnace, FurnaceRecipe r, Villager baker)
        {
            if (r == null || r.output == null) return false;
            foreach (var i in r.inputs)
            {
                if (i == null || i.item == null) continue;
                int need = Building.InputAmount(r, i, baker);
                if (furnace.Inventory.Count(i.item) + Building.TreasuryCount(i.item) < need) return false;
            }
            return true;
        }

        public override JobState Tick(Unit unit, float deltaTime)
        {
            var v = unit.Villager;
            if (furnace == null || !furnace.IsUsable || v == null) return JobState.Failed;
            if (step != null)
            {
                var state = step.Tick(unit, deltaTime);
                if (state == JobState.Running) return JobState.Running;
                step = null;
                if (state == JobState.Failed && ++failures > 6) return JobState.Failed;
            }
            if (recipe < 0 || !Available(furnace, furnace.Info.Recipes[recipe], v)) recipe = ChooseRecipe(furnace, v);
            var info = furnace.Info;
            // Full of outputs or nothing more to make: carry the outputs out
            bool nothing = recipe < 0;
            var outputs = OutputsInside();
            if (outputs != null && (nothing || furnace.Inventory.SpaceFor(outputs) <= 1 || furnace.Inventory.Count(outputs) >= outputs.StackSize))
            {
                var store = NearestStore(unit, outputs);
                if (store == null) return JobState.Failed;
                step = new DeliverJob(furnace, store, outputs, outputs.StackSize);
                step.Begin(unit);
                return JobState.Running;
            }
            if (nothing) return JobState.Done;
            var r = info.Recipes[recipe];
            // Bring a missing input from the stores
            foreach (var i in r.inputs)
            {
                if (i == null || i.item == null) continue;
                int need = Building.InputAmount(r, i, v);
                if (furnace.Inventory.Count(i.item) >= need) continue;
                var source = NearestStoreWith(unit, i.item);
                if (source == null) return JobState.Failed;
                step = new DeliverJob(source, furnace, i.item, Mathf.Max(need * 4, need));
                step.Begin(unit);
                return JobState.Running;
            }
            // Work the furnace
            if (!approach.TickWork(unit, furnace.WorkBox, out bool failed, furnace))
            {
                unit.SetWorkAnimation(InteractionTool.Hammer, false);
                return failed ? JobState.Failed : JobState.Running;
            }
            unit.SetWorkAnimation(InteractionTool.Hammer, true);
            unit.Face(furnace.WorkBox.center - (Vector2)unit.transform.position);
            if (idleSince < 0f || Time.time - idleSince > 1.2f)
            {
                idleSince = Time.time;
                unit.PlaySwing(1f);
            }
            if (!furnace.CanRun(r, v))
            {
                recipe = -1;
                return JobState.Running;
            }
            furnace.OperateFurnace(recipe, v, deltaTime);
            return JobState.Running;
        }

        SpawnableDefinition OutputsInside()
        {
            foreach (var r in furnace.Info.Recipes)
            {
                if (r == null) continue;
                var c = CharacterSettings.Current;
                foreach (var item in new[] { r.output, r.cooking ? c.masterMeat : null })
                    if (item != null && furnace.Inventory.Count(item) > 0) return item;
            }
            return null;
        }

        static Building NearestStore(Unit unit, SpawnableDefinition item)
        {
            Building best = null;
            float bestDistance = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || !b.IsPublicStore || b.SpaceFor(item) <= 0) continue;
                float d = Vector2.Distance(unit.transform.position, b.GroundPoint);
                if (d < bestDistance) { bestDistance = d; best = b; }
            }
            return best;
        }

        static Building NearestStoreWith(Unit unit, SpawnableDefinition item)
        {
            Building best = null;
            float bestDistance = float.MaxValue;
            foreach (var b in Building.All)
            {
                if (b == null || !b.IsPublicStore || b.Inventory.Count(item) <= 0) continue;
                float d = Vector2.Distance(unit.transform.position, b.GroundPoint);
                if (d < bestDistance) { bestDistance = d; best = b; }
            }
            return best;
        }

        public override void Cancel(Unit unit)
        {
            step?.Cancel(unit);
            Approach.Release(unit);
            unit.SetWorkAnimation(unit.WorkTool, false);
        }
    }

    /// <summary>Carries items from one building to another (store -> furnace, furnace -> store, store -> training storage).</summary>
    public sealed class DeliverJob : UnitJob
    {
        readonly Building from, to;
        readonly SpawnableDefinition item;
        readonly int amount;
        UnitJob step;
        int phase;

        public DeliverJob(Building from, Building to, SpawnableDefinition item, int amount)
        {
            this.from = from;
            this.to = to;
            this.item = item;
            this.amount = amount;
        }

        public override string Label => $"{(item != null ? item.DisplayName : "?")} → {(to != null ? to.DisplayName : "?")} taşıyor";
        public override object TargetObject => to;
        public override bool KeepsLoot => true;

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (from == null || to == null || item == null) return JobState.Failed;
            if (step == null)
            {
                var held = unit.Carrier != null ? unit.Carrier.Held : null;
                if (phase == 0 && held != null && StockLootJob.StoredItemOf(held.Definition) == item) phase = 1;
                if (phase == 0)
                {
                    if (held != null) unit.Carrier.DropHere();
                    step = new WithdrawJob(from, item, amount);
                }
                else step = new StockLootJob(to);
                step.Begin(unit);
            }
            var state = step.Tick(unit, deltaTime);
            if (state == JobState.Running) return JobState.Running;
            step = null;
            if (state == JobState.Failed) return JobState.Failed;
            if (phase == 0)
            {
                phase = 1;
                return JobState.Running;
            }
            return JobState.Done;
        }

        public override void Cancel(Unit unit) => step?.Cancel(unit);
    }

    /// <summary>Hauling: takes a pile from the ground and stocks it in the nearest store with room.</summary>
    public sealed class HaulJob : UnitJob
    {
        readonly WorldObject pile;
        UnitJob step;
        bool carrying;

        public HaulJob(WorldObject pile) => this.pile = pile;

        public override string Label => $"{(pile != null ? pile.DisplayName : "?")} taşıyor";
        public override object TargetObject => pile;
        public override bool KeepsLoot => true;

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (step == null)
            {
                if (!carrying)
                {
                    if (pile == null || pile.IsCarried) return JobState.Failed;
                    step = new CarryLootJob(pile);
                }
                else
                {
                    var held = unit.Carrier != null ? unit.Carrier.Held : null;
                    if (held == null) return JobState.Done;
                    var item = StockLootJob.StoredItemOf(held.Definition);
                    Building best = null;
                    float bestDistance = float.MaxValue;
                    foreach (var b in Building.All)
                    {
                        if (b == null || !b.IsPublicStore || b.SpaceFor(item) <= 0) continue;
                        float d = Vector2.Distance(unit.transform.position, b.GroundPoint);
                        if (d < bestDistance) { bestDistance = d; best = b; }
                    }
                    if (best == null)
                    {
                        unit.Carrier.DropHere();
                        return JobState.Failed;
                    }
                    step = new StockLootJob(best);
                }
                step.Begin(unit);
            }
            var state = step.Tick(unit, deltaTime);
            if (state == JobState.Running) return JobState.Running;
            step = null;
            if (state == JobState.Failed)
            {
                if (carrying && unit.Carrier != null && unit.Carrier.IsHolding) unit.Carrier.DropHere();
                return JobState.Failed;
            }
            if (!carrying)
            {
                carrying = true;
                return JobState.Running;
            }
            return JobState.Done;
        }

        public override void Cancel(Unit unit)
        {
            step?.Cancel(unit);
            if (unit.Carrier != null && unit.Carrier.IsHolding) unit.Carrier.DropHere();
        }
    }

    /// <summary>Shepherd (Hunting 10): walks to a herd, then to a spot; up to six sheep around follow and stay there.</summary>
    public sealed class HerdJob : UnitJob
    {
        readonly Sheep sheep;
        readonly Vector2 destination;
        bool leading;

        public HerdJob(Sheep sheep, Vector2 destination)
        {
            this.sheep = sheep;
            this.destination = destination;
        }

        public override string Label => "Koyun güdüyor";

        public override void Begin(Unit unit) => unit.ClearWorkAnimation();

        public override JobState Tick(Unit unit, float deltaTime)
        {
            if (sheep == null) return JobState.Failed;
            if (!leading)
            {
                if (Vector2.Distance(unit.transform.position, sheep.transform.position) > 1.5f)
                {
                    if (!unit.IsMoving) unit.MoveTo(sheep.transform.position);
                    return JobState.Running;
                }
                leading = true;
                // Shepherd (Hunting 10): the clicked sheep and the nearest of its herd, at most six
                int max = Mathf.Max(1, StatSettings.Current.shepherdMax);
                var flock = new List<Sheep>();
                foreach (var s in Sheep.All)
                    if (s != null && s.Herd == sheep.Herd && Vector2.Distance(s.transform.position, sheep.transform.position) < 5f)
                        flock.Add(s);
                flock.Sort((a, b) => (a == sheep ? -1f : Vector2.Distance(a.transform.position, sheep.transform.position))
                    .CompareTo(b == sheep ? -1f : Vector2.Distance(b.transform.position, sheep.transform.position)));
                for (int i = 0; i < flock.Count && i < max; i++) flock[i].Follow(unit, destination);
                unit.MoveTo(destination);
                return JobState.Running;
            }
            return unit.IsMoving ? JobState.Running : JobState.Done;
        }
    }
}
