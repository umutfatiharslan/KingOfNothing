using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Units;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// A building on the map (castle, school, army house, church, houses, tower, bridges, furnace, gold mine). It
    /// is a map object with health like a tree or a stone, so it is saved in the edited map, can be selected,
    /// damaged and undone like every other object. It goes through three phases, each with its own health bar:
    ///  - construction: placed from the build menu as a see-through template (1 health) until villagers are
    ///    ordered to build it; every hammer swing adds health; the construction looks are shown until the last
    ///    construction stage is passed, then the finished sprite; complete (usable) at full health;
    ///  - complete: the full health; soldiers can damage it and it loses health every game day;
    ///  - destroyed: when the full health is gone it collapses into its destroyed look with the destroyed health
    ///    (full again). Characters inside come out injured. It can still be repaired: when the destroyed health is
    ///    full the building comes back with 1 health. At 0 destroyed health it is gone (castle: game over).
    /// Also: characters inside (capacity), the character on top of a tower, the inventory (kept out of undo),
    /// the furnace, gold mining and bridges that join end to end. All numbers come from its BuildingDefinition
    /// asset and the GameplaySettings asset.
    /// </summary>
    public class Building : ResourceNode, IUnitHost
    {
        public static readonly List<Building> All = new List<Building>();

        /// <summary>A built building is gone for good (its destroyed health reached 0), not removed by the developer.</summary>
        public static event Action<Building> AnyFell;
        /// <summary>A building lost its full health and is now destroyed.</summary>
        public static event Action<Building> AnyCollapsed;
        /// <summary>Occupants, inventory, phase or look changed (refresh windows).</summary>
        public static event Action<Building> AnyChanged;

        /// <summary>Changes whenever a bridge appears, disappears or becomes walkable (bridges redraw their joints).</summary>
        static int bridgeVersion;

        [SerializeField] BuildingPhase phase = BuildingPhase.Complete;

        readonly BuildingInventory inventory = new BuildingInventory();
        readonly List<Unit> occupants = new List<Unit>();
        readonly List<SpriteRenderer> visuals = new List<SpriteRenderer>();
        /// <summary>Bridges: the pieces laid over a crossing bridge's edge at the start / end (no gap at the joint).</summary>
        readonly SpriteRenderer[] joints = new SpriteRenderer[2];
        Unit percher;
        float perchSince;
        int archeryApplied;
        bool towerBonus;
        bool collapsing;
        bool needsMaterials;
        readonly List<InventorySlot> supplied = new List<InventorySlot>();
        int mineReserve = -1;
        readonly Dictionary<Unit, float> mineTimers = new Dictionary<Unit, float>();
        float furnaceProgress;
        bool furnaceWorking;
        float furnaceOperatedUntil;
        int furnaceRecipe = -1;
        /// <summary>Best building level of the builders who worked on the site (Sturdy Foundation, slower decay).</summary>
        int builderLevel;
        /// <summary>Extra full health from Sturdy Foundation.</summary>
        int foundationBonus;
        /// <summary>Best efficiency level of the suppliers, Thrifty Master, and the material Master's Secret made free.</summary>
        int supplierLevel;
        bool thrifty;
        string freeMaterial;
        readonly List<string> suppliers = new List<string>();
        /// <summary>Pickaxe Blow (Mining 20) on this building: hits so far and when they wear off (game hours).</summary>
        int brokenHits;
        float brokenUntil;
        /// <summary>Items the training of a character waits for (haulers bring them).</summary>
        readonly List<InventorySlot> requests = new List<InventorySlot>();
        SmokeEmitter smoke;
        bool lastWalkable;
        int lastHealth = int.MinValue;
        BuildingPhase lastPhase;
        bool lastActive;
        bool lastTemplate;
        KingOfNothing.Visuals.PlaceholderVisual placeholder;
        float nextRoofDust;
        bool worn;
        int lastBridgeVersion = -1;
        Sprite shownSprite;

        public BuildingDefinition Info => Definition as BuildingDefinition;
        /// <summary>The coloured square of a building without art yet (null when it has its sprite).</summary>
        public KingOfNothing.Visuals.PlaceholderVisual Placeholder => placeholder;
        public BuildingType Type => Info != null ? Info.buildingType : BuildingType.House;
        public BuildingPhase Phase => phase;

        /// <summary>Was finished once (complete or destroyed): it is repaired, not built.</summary>
        public bool IsComplete => phase != BuildingPhase.Construction;
        /// <summary>A placed building nobody has worked on yet (see-through).</summary>
        public bool IsTemplate => phase == BuildingPhase.Construction && Health <= 1;
        /// <summary>Its full health is gone: the destroyed look, unusable until repaired.</summary>
        public bool LooksDestroyed => phase == BuildingPhase.Destroyed;
        /// <summary>Complete and not destroyed: characters can enter, items can be stored.</summary>
        public bool IsUsable => phase == BuildingPhase.Complete && !IsDepleted && !IsAbandoned;

        /// <summary>
        /// A building of an abandoned kingdom that is not the kingdom's yet: drawn in black and nobody can use it, until
        /// every destroyed building of that place is repaired or torn down (see AbandonedKingdoms).
        /// </summary>
        public bool IsAbandoned { get; private set; }

        public const string AbandonedReason = "Terk edilmiş yerleşke: yıkık bulunan binalarının hepsi onarılınca krallığın olur";

        public void SetAbandoned(bool value)
        {
            if (IsAbandoned == value) return;
            IsAbandoned = value;
            RefreshLook(true);
        }
        /// <summary>Needs villagers: still being built, damaged, or destroyed (repairable until it is gone).</summary>
        public bool NeedsWork => !IsDepleted && (phase == BuildingPhase.Destroyed || Health < MaxHealth);
        public BuildingInventory Inventory => inventory;
        public IReadOnlyList<Unit> Occupants => occupants;
        public Unit Percher => percher != null ? percher : null;
        public bool FurnaceWorking => furnaceWorking;
        public float FurnaceProgress => Info != null && Info.furnaceSeconds > 0f ? furnaceProgress / Info.furnaceSeconds : 0f;
        public string HostName => DisplayName;
        public Vector2 DoorPoint => GroundPoint + (Info != null ? Info.doorOffset : new Vector2(0f, -0.35f));
        /// <summary>Gold left in a mine (-1 = unlimited).</summary>
        public int MineReserve => Info == null || Info.mineReserve <= 0 ? -1 : mineReserve < 0 ? Info.mineReserve : mineReserve;
        public bool MineExhausted => Info != null && Info.IsMine && MineReserve == 0;
        /// <summary>
        /// The template waits for its materials (the building cost): villagers carry them here, and construction can
        /// only start once everything has arrived. Developer mode templates need nothing.
        /// </summary>
        public bool RequiresMaterials => phase == BuildingPhase.Construction && needsMaterials && Info != null && Info.buildCost != null && Info.buildCost.Count > 0;
        /// <summary>All materials have arrived (always true when none are needed).</summary>
        public bool MaterialsComplete
        {
            get
            {
                if (!RequiresMaterials || DevInfinite) return true;
                foreach (var c in Info.buildCost)
                    if (c != null && c.item != null && Supplied(c.item) < Required(c.item)) return false;
                return true;
            }
        }
        /// <summary>Materials already delivered (any delivered at all).</summary>
        public bool AnySupplied => supplied.Exists(x => x.count > 0);

        /// <summary>How many of the item have been delivered to the template.</summary>
        public int Supplied(SpawnableDefinition item)
        {
            foreach (var x in supplied) if (x.item == item) return x.count;
            return 0;
        }

        /// <summary>
        /// How many of the item the template needs: the building cost minus the saving of its best supplier
        /// (Efficiency: 1.5% per level, Thrifty Master -10%); the material made free by Master's Secret needs none.
        /// </summary>
        public int Required(SpawnableDefinition item)
        {
            if (Info == null || item == null) return 0;
            if (!string.IsNullOrEmpty(freeMaterial) && item.name == freeMaterial) return 0;
            int needed = 0;
            foreach (var c in Info.buildCost) if (c != null && c.item == item) needed += c.amount;
            if (needed <= 0) return 0;
            var s = KingOfNothing.Characters.StatSettings.Current;
            // Efficiency 1.5% per level of the best supplier, Calculating Master -10% more; at most 40%
            float saving = Mathf.Min(s.materialSavingCap, s.materialSavingPerLevel * supplierLevel + (thrifty ? s.calculatingMasterSaving : 0f));
            return Mathf.Max(1, Mathf.CeilToInt(needed * (1f - Mathf.Clamp01(saving)) - 0.0001f));
        }

        /// <summary>How many of the item are still missing (0 if it is not needed).</summary>
        public int Missing(SpawnableDefinition item)
        {
            if (!RequiresMaterials || item == null) return 0;
            return Mathf.Max(0, Required(item) - Supplied(item));
        }

        /// <summary>Materials still missing (item, amount).</summary>
        public List<DropEntry> MissingMaterials()
        {
            var list = new List<DropEntry>();
            if (!RequiresMaterials) return list;
            foreach (var c in Info.buildCost)
            {
                if (c == null || c.item == null) continue;
                int missing = Missing(c.item);
                if (missing > 0 && !list.Exists(d => d.item == c.item)) list.Add(new DropEntry(c.item, missing));
            }
            return list;
        }

        /// <summary>"Wood 10/30, Rock 0/10" (what was delivered so far).</summary>
        public string MaterialsText()
        {
            if (!RequiresMaterials) return "";
            var parts = new List<string>();
            foreach (var c in Info.buildCost)
                if (c != null && c.item != null && c.amount > 0)
                {
                    int required = Required(c.item);
                    parts.Add(required <= 0 ? $"{c.item.DisplayName} bedava" : $"{c.item.DisplayName} {Mathf.Min(Supplied(c.item), required)}/{required}");
                }
            return string.Join(", ", parts);
        }

        /// <summary>Number of characters inside (or on top).</summary>
        public int OccupantCount => occupants.Count + (percher != null ? 1 : 0);
        /// <summary>-1 = unlimited. Mine Chief (Mining 10) inside a gold mine: one more miner.</summary>
        public int Capacity => Info == null ? 0 : Type == BuildingType.Tower ? 1 : Info.capacity + MineCapacityBonus(null);

        int MineCapacityBonus(Unit entering)
        {
            if (Info == null || !Info.IsMine || Info.capacity < 0) return 0;
            bool chief = entering != null && HasMiningMilestone(entering, 10);
            foreach (var u in occupants) if (HasMiningMilestone(u, 10)) chief = true;
            return chief ? Mathf.Max(0, KingOfNothing.Characters.StatSettings.Current.mineChiefCapacity - Info.capacity) : 0;
        }

        static bool HasMiningMilestone(Unit u, int level) =>
            u != null && u.Villager != null && u.Villager.Stats.Has(KingOfNothing.Characters.StatType.Mining, level);

        /// <summary>
        /// Area villagers work on: the whole footprint for bridges, the hitbox for flat fields, otherwise the hitbox as
        /// wide as the drawn walls, so that a worker stands beside the picture and his tool touches it.
        /// </summary>
        public Rect WorkBox
        {
            get
            {
                if (Info != null && Info.isBridge) return new Rect(Cell.x, Cell.y, Footprint.x, Footprint.y);
                var box = Hitbox;
                if (!HasWalls) return box;
                var span = WallSpan;
                if (span.y - span.x < 0.1f) return box;
                float x = GroundPoint.x;
                return Rect.MinMaxRect(x + span.x, box.yMin, x + span.y, box.yMax);
            }
        }

        /// <summary>Stands upright (not a bridge, not a field): workers keep beside it.</summary>
        public bool HasWalls => Info != null && !Info.isBridge && FlatOffset == 0;

        /// <summary>Left and right edge of the walls as they are drawn now, from the ground point.</summary>
        Vector2 WallSpan
        {
            get
            {
                var info = Info;
                if (info.UsesPlaceholder)
                {
                    var entry = KingOfNothing.Visuals.PlaceholderCatalog.Current.Get(info.PlaceholderId);
                    return entry != null ? new Vector2(-entry.size.x * 0.5f, entry.size.x * 0.5f) : Vector2.zero;
                }
                BuildingStage stage = null;
                if (phase == BuildingPhase.Destroyed) stage = info.DestroyedStageFor(Health);
                else if (phase == BuildingPhase.Construction && !IsTemplate) stage = info.ConstructionStageFor(Health);
                return stage != null ? stage.wallSpan : info.wallSpan;
            }
        }

        /// <summary>Its phase (template, site, finished, ruin) and the crop of a field.</summary>
        public override int LookState
        {
            get
            {
                var field = Type == BuildingType.Field ? BuildingFeatures.Of<FieldPlot>(this) : null;
                return (int)phase + (IsTemplate ? 8 : 0) + (IsAbandoned ? 16 : 0) + (field != null ? 32 * (1 + (int)field.Stage) : 0);
            }
        }

        static GameplaySettings Gameplay => MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;

        public override string DisplayName
        {
            get
            {
                string name = Definition != null ? Definition.DisplayName : this.name;
                if (IsTemplate) return name + " (taslak)";
                if (phase == BuildingPhase.Construction) return name + " (inşaat)";
                if (phase == BuildingPhase.Destroyed) return name + " (yıkık)";
                if (MineExhausted) return name + " (tükendi)";
                return name;
            }
        }

        public override float BaseAlpha => IsTemplate ? Gameplay.templateAlpha : 1f;

        public override TargetKind TargetKind => TargetKind.Building;

        /// <summary>Weapon / tool hits: Pickaxe Blow makes the building take more from every following hit.</summary>
        public override int ReceiveHit(HitInfo hit)
        {
            // training on the dummy never harms it (only teaches, see AttackJob.TrainOnDummy)
            if (Type == BuildingType.Scarecrow && hit.Training) return 0;
            if (hit.Training || IsDepleted) return base.ReceiveHit(hit);
            float now = GameClock.Now;
            if (now > brokenUntil) brokenHits = 0;
            var s = KingOfNothing.Characters.StatSettings.Current;
            // Pickaxe Blow (Mining 20): +1% building damage per hit, at most +10%
            if (hit.ArmorBreak)
            {
                brokenHits = Mathf.Min(Mathf.RoundToInt(s.pickaxeBuildingMax / Mathf.Max(0.001f, s.pickaxeBuildingPerHit)), brokenHits + 1);
                brokenUntil = now + s.armorBreakHours;
            }
            if (brokenHits > 0) hit.Multiplier = hit.TotalMultiplier * (1f + s.pickaxeBuildingPerHit * brokenHits);
            return base.ReceiveHit(hit);
        }

        /// <summary>Best building level of the builders of this building.</summary>
        public int BuilderLevel => builderLevel;
        /// <summary>Sturdy Foundation bonus health.</summary>
        public int FoundationBonus => foundationBonus;

        // ------------------------------------------------------------------ setup

        public override void Initialize(SpawnableDefinition source, Vector2Int originCell, Vector2 cellOffset, MapData map)
        {
            base.Initialize(source, originCell, cellOffset, map);
            var info = Info;
            phase = BuildingPhase.Complete;
            if (info != null)
            {
                inventory.Configure(info.inventorySlots, info.slotCapacity);
                // Ruins found on the map (gold mines) start destroyed
                if (info.spawnDestroyed && info.destroyedHealth > 0)
                {
                    phase = BuildingPhase.Destroyed;
                    ApplyPhaseMax(false);
                    SetHealth(info.destroyedHealth, false);
                }
            }
            inventory.Changed += OnInventoryChanged;
            CreateVisuals();
            if (info != null && info.IsFurnace)
            {
                smoke = gameObject.AddComponent<SmokeEmitter>();
                smoke.Setup(info);
            }
            if (!All.Contains(this)) All.Add(this);
            if (info != null && info.isBridge) bridgeVersion++;
            BuildingFeatures.Attach(this);
            RefreshLook(true);
        }

        /// <summary>The player's colour changed (new game): every building takes the new palette.</summary>
        public static void RefreshAllLooks()
        {
            foreach (var b in All) if (b != null) b.RefreshLook(true);
        }

        /// <summary>A building of an abandoned kingdom, found destroyed (it can be repaired like any destroyed building).</summary>
        public bool SetRuined()
        {
            var info = Info;
            if (info == null || info.destroyedHealth <= 0 || phase != BuildingPhase.Complete) return false;
            string before = SaveState();
            phase = BuildingPhase.Destroyed;
            ApplyPhaseMax(false);
            RaiseStateChanged(before);
            SetHealth(Mathf.Max(1, info.destroyedHealth), false);
            RefreshLook(true);
            return true;
        }

        /// <summary>A feature's saved state changed (the map file is written again soon).</summary>
        public void MarkKeptChanged() => RaiseKeptStateChanged();

        /// <summary>Turns a freshly created building into a template (call from the factory's configure step).</summary>
        public void BeginConstruction(int startHealth, bool materialsNeeded)
        {
            phase = BuildingPhase.Construction;
            needsMaterials = materialsNeeded;
            supplied.Clear();
            ApplyPhaseMax(false);
            SetHealth(Mathf.Clamp(startHealth, 1, MaxHealth), false);
            RefreshLook(true);
        }

        protected override void OnDestroy()
        {
            All.Remove(this);
            inventory.Changed -= OnInventoryChanged;
            if (Info != null && Info.isBridge) bridgeVersion++;
            ReleaseAll();
            base.OnDestroy();
        }

        /// <summary>Maximum health of the current phase (destroyed: the destroyed health; a manned tower is stronger).</summary>
        /// <summary>Health of the finished building before the Sturdy Foundation bonus.</summary>
        int CompletedMaxHealth => Definition != null ? Definition.MaxHealth : 1;

        int PhaseMax
        {
            get
            {
                var info = Info;
                if (info == null || Definition == null) return MaxHealth;
                if (phase == BuildingPhase.Destroyed) return Mathf.Max(1, info.destroyedHealth);
                return Definition.MaxHealth + foundationBonus + (towerBonus ? info.mannedHealthBonus : 0);
            }
        }

        void ApplyPhaseMax(bool keepMissing, bool notify = false) => SetMaxHealth(PhaseMax, keepMissing, notify);

        // ------------------------------------------------------------------ saved state

        /// <summary>Phase etc. (part of the undo history).</summary>
        [Serializable]
        class SavedState
        {
            public int phase = -1;
            public bool complete = true; // older files
            public int reserve = -1;
            public bool paid; // older files
            public bool needsMaterials;
            public List<string> supplyItems = new List<string>();
            public List<int> supplyCounts = new List<int>();
            public List<string> items = new List<string>(); // older files kept the inventory here
            public List<int> counts = new List<int>();
            public int builderLevel;
            public int foundationBonus;
            public int supplierLevel;
            public bool thrifty;
            public string freeMaterial;
            public List<string> suppliers = new List<string>();
        }

        /// <summary>Stored items (kept out of undo).</summary>
        [Serializable]
        class KeptState
        {
            public List<string> items = new List<string>();
            public List<int> counts = new List<int>();
            public List<string> batches = new List<string>();
            public List<string> requestItems = new List<string>();
            public List<int> requestCounts = new List<int>();
            public List<string> featureKeys = new List<string>();
            public List<string> featureStates = new List<string>();
        }

        public override string SaveState()
        {
            bool defaultPhase = phase == (Info != null && Info.spawnDestroyed ? BuildingPhase.Destroyed : BuildingPhase.Complete);
            if (defaultPhase && mineReserve < 0 && !needsMaterials && supplied.Count == 0 && builderLevel == 0 && foundationBonus == 0) return null;
            var state = new SavedState
            {
                phase = (int)phase, complete = phase != BuildingPhase.Construction, reserve = mineReserve, needsMaterials = needsMaterials,
                builderLevel = builderLevel, foundationBonus = foundationBonus, supplierLevel = supplierLevel, thrifty = thrifty,
                freeMaterial = freeMaterial, suppliers = new List<string>(suppliers),
            };
            foreach (var x in supplied)
            {
                if (x.item == null || x.count <= 0) continue;
                state.supplyItems.Add(x.item.name);
                state.supplyCounts.Add(x.count);
            }
            return JsonUtility.ToJson(state);
        }

        public override void LoadState(string json)
        {
            SavedState state = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { state = JsonUtility.FromJson<SavedState>(json); }
                catch (Exception e) { Debug.LogWarning($"[Building] Could not read the state of {name}: {e.Message}", this); }
            }
            var info = Info;
            if (state == null) phase = info != null && info.spawnDestroyed && info.destroyedHealth > 0 ? BuildingPhase.Destroyed : BuildingPhase.Complete;
            else if (state.phase >= 0) phase = (BuildingPhase)state.phase;
            else phase = state.complete ? BuildingPhase.Complete : BuildingPhase.Construction;
            mineReserve = state != null ? state.reserve : -1;
            needsMaterials = state != null && state.needsMaterials;
            builderLevel = state != null ? state.builderLevel : 0;
            foundationBonus = state != null && phase != BuildingPhase.Construction ? state.foundationBonus : 0;
            supplierLevel = state != null ? state.supplierLevel : 0;
            thrifty = state != null && state.thrifty;
            freeMaterial = state != null ? state.freeMaterial : null;
            suppliers.Clear();
            if (state != null && state.suppliers != null) suppliers.AddRange(state.suppliers);
            supplied.Clear();
            if (state != null && state.supplyItems != null)
                for (int i = 0; i < state.supplyItems.Count && i < state.supplyCounts.Count; i++)
                {
                    var item = BuildingInventory.Resolver != null ? BuildingInventory.Resolver(state.supplyItems[i]) : null;
                    if (item != null && state.supplyCounts[i] > 0) supplied.Add(new InventorySlot { item = item, count = state.supplyCounts[i] });
                }
            ApplyPhaseMax(false);
            // Files of the previous version kept the stored items in the history
            if (state != null && state.items != null && state.items.Count > 0 && inventory.UsedSlots == 0)
                inventory.Load(state.items, state.counts);
            RefreshLook(true);
            AnyChanged?.Invoke(this);
        }

        public override string SaveKeptState()
        {
            var features = GetComponents<BuildingFeature>();
            var kept = new KeptState();
            foreach (var f in features)
            {
                string state = f.Save();
                if (string.IsNullOrEmpty(state)) continue;
                kept.featureKeys.Add(f.Key);
                kept.featureStates.Add(state);
            }
            if (inventory.UsedSlots == 0 && requests.Count == 0 && kept.featureKeys.Count == 0) return null;
            inventory.Save(kept.items, kept.counts, kept.batches);
            foreach (var r in requests)
            {
                if (r.item == null || r.count <= 0) continue;
                kept.requestItems.Add(r.item.name);
                kept.requestCounts.Add(r.count);
            }
            return JsonUtility.ToJson(kept);
        }

        public override void LoadKeptState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var kept = JsonUtility.FromJson<KeptState>(json);
                inventory.Load(kept.items, kept.counts, kept.batches);
                requests.Clear();
                if (kept.requestItems != null)
                    for (int i = 0; i < kept.requestItems.Count && i < kept.requestCounts.Count; i++)
                    {
                        var item = BuildingInventory.Resolver != null ? BuildingInventory.Resolver(kept.requestItems[i]) : null;
                        if (item != null && kept.requestCounts[i] > 0) requests.Add(new InventorySlot { item = item, count = kept.requestCounts[i] });
                    }
                if (kept.featureKeys != null)
                    foreach (var f in GetComponents<BuildingFeature>())
                    {
                        int i = kept.featureKeys.IndexOf(f.Key);
                        if (i >= 0 && i < kept.featureStates.Count) f.Load(kept.featureStates[i]);
                    }
            }
            catch (Exception e) { Debug.LogWarning($"[Building] Could not read the stored items of {name}: {e.Message}", this); }
        }

        void OnInventoryChanged()
        {
            RaiseKeptStateChanged();
            AnyChanged?.Invoke(this);
        }

        // ------------------------------------------------------------------ construction, repair, damage

        /// <summary>A villager's hammer swing: adds health (building or repairing). False if there is nothing to do.</summary>
        public bool Build(int amount, KingOfNothing.Characters.Villager builder = null)
        {
            if (IsDepleted || amount <= 0) return false;
            if (!MaterialsComplete) return false; // construction starts once every material has arrived
            if (builder != null && phase == BuildingPhase.Construction)
            {
                // Sturdy Foundation: only the best builder of the site counts (a better one joining later replaces him)
                int level = builder.Stats.Base(KingOfNothing.Characters.StatType.Building);
                if (level > builderLevel)
                {
                    string before = SaveState();
                    builderLevel = level;
                    RaiseStateChanged(before);
                }
            }
            if (phase == BuildingPhase.Destroyed)
            {
                SetHealth(Mathf.Min(MaxHealth, Health + amount));
                HitShake.Play(this);
                HealthBar.Notify(this);
                if (Health >= MaxHealth) Restore(builder != null && builder.Stats.Has(KingOfNothing.Characters.StatType.Building, 15));
                RefreshLook(false);
                return true;
            }
            if (Health >= MaxHealth)
            {
                if (phase == BuildingPhase.Construction) MarkComplete();
                return false;
            }
            SetHealth(Mathf.Min(MaxHealth, Health + amount));
            HitShake.Play(this);
            HealthBar.Notify(this);
            if (Health >= MaxHealth && phase == BuildingPhase.Construction) MarkComplete();
            RefreshLook(false);
            return true;
        }

        /// <summary>Materials each villager brought to this template (Efficiency experience when it is finished).</summary>
        readonly Dictionary<KingOfNothing.Characters.Villager, int> deliveredBy = new Dictionary<KingOfNothing.Characters.Villager, int>();

        void MarkComplete()
        {
            string before = SaveState();
            phase = BuildingPhase.Complete;
            needsMaterials = false;
            supplied.Clear();
            // Efficiency: the template is finished, every supplier learns from the materials he brought (x2.5 each)
            float perMaterial = KingOfNothing.Characters.StatSettings.Current.templateXpPerMaterial;
            foreach (var kv in deliveredBy)
                if (kv.Key != null && !kv.Key.IsDead) kv.Key.GainXp(KingOfNothing.Characters.StatType.Efficiency, perMaterial * kv.Value);
            deliveredBy.Clear();
            // Sturdy Foundation (Building 5): extra health of the best builder, added after the construction
            var s = KingOfNothing.Characters.StatSettings.Current;
            foundationBonus = builderLevel >= 5 ? Mathf.RoundToInt(CompletedMaxHealth * s.foundationPerLevel * builderLevel) : 0;
            RaiseStateChanged(before);
            if (foundationBonus > 0)
            {
                ApplyPhaseMax(false, true);
                SetHealth(MaxHealth);
            }
            RefreshLook(true);
            Debug.Log($"[Buildings] {DisplayName} is complete" + (foundationBonus > 0 ? $" (+{foundationBonus} health from a sturdy foundation)." : "."), this);
            AnyChanged?.Invoke(this);
        }

        /// <summary>
        /// The destroyed building is repaired: it comes back with 1 health (a Foreman, Building 15: 10% of its health)
        /// and the repair goes on.
        /// </summary>
        void Restore(bool foreman = false)
        {
            string before = SaveState();
            phase = BuildingPhase.Complete;
            ApplyPhaseMax(false);
            RaiseStateChanged(before);
            int start = foreman ? Mathf.Max(1, Mathf.RoundToInt(MaxHealth * KingOfNothing.Characters.StatSettings.Current.foremanWreckShare)) : 1;
            SetHealth(start);
            RefreshLook(true);
            Debug.Log($"[Buildings] {Definition?.DisplayName} stands again ({start} health), keep repairing it.", this);
            AnyChanged?.Invoke(this);
        }

        /// <summary>Stands again at once with full health (the dummy an hour after it fell).</summary>
        public void RebuildAtOnce()
        {
            string before = SaveState();
            phase = BuildingPhase.Complete;
            ApplyPhaseMax(false);
            RaiseStateChanged(before);
            SetHealth(MaxHealth);
            RefreshLook(true);
            AnyChanged?.Invoke(this);
        }

        /// <summary>Its full health is gone: destroyed look with the destroyed health; characters inside come out injured.</summary>
        void Collapse()
        {
            collapsing = true;
            InjureOccupants();
            ReleaseAll();
            string before = SaveState();
            phase = BuildingPhase.Destroyed;
            ApplyPhaseMax(false);
            RaiseStateChanged(before);
            SetHealth(MaxHealth);
            collapsing = false;
            HealthBar.Notify(this);
            RefreshLook(true);
            Debug.Log($"[Buildings] {Definition?.DisplayName} collapsed (destroyed: {Health} health left, repairable).", this);
            AnyCollapsed?.Invoke(this);
            AnyChanged?.Invoke(this);
        }

        /// <summary>Characters inside a collapsing building drop to 1-25 health (always lower than before).</summary>
        void InjureOccupants()
        {
            var all = new List<Unit>(occupants);
            if (percher != null) all.Add(percher);
            foreach (var u in all)
            {
                var health = u != null && u.Villager != null ? u.Villager.Needs.Health : null;
                if (health == null) continue;
                // 1-25; a character who already has 25 or less always ends up lower than now (at least 1)
                int now = Mathf.FloorToInt(health.current);
                float wanted = now > 25 ? UnityEngine.Random.Range(1, 26) : now > 1 ? UnityEngine.Random.Range(1, now) : 1;
                health.Change(wanted - health.current);
                u.Villager.AddJournal(KingOfNothing.Characters.JournalLines.CollapseInside);
                Debug.Log($"[Buildings] {u.Villager.DisplayName} was hurt in the collapse ({Mathf.RoundToInt(health.current)} health).", u);
            }
        }

        public override void ApplyHit(int power, GameObject instigator)
        {
            base.ApplyHit(power, instigator);
            if (this == null || IsDepleted) return;
            RefreshLook(false);
        }

        protected override void OnDepleted(GameObject instigator)
        {
            var info = Info;
            if (phase == BuildingPhase.Complete && info != null && info.destroyedHealth > 0)
            {
                Collapse();
                return;
            }
            bool built = phase != BuildingPhase.Construction;
            InjureOccupants();
            ReleaseAll();
            // A construction site torn down leaves part of its materials on the ground (more with War Hammer / Recycling)
            if (!built) DropSalvage(SalvageShareOf(instigator));
            Debug.Log($"[Buildings] {Definition?.DisplayName} is gone.", this);
            if (built) AnyFell?.Invoke(this);
            Remove();
        }

        static float SalvageShareOf(GameObject instigator)
        {
            float share = Gameplay.constructionSalvageShare;
            var v = instigator != null ? instigator.GetComponent<KingOfNothing.Characters.Villager>() : null;
            if (v == null) return share;
            var s = KingOfNothing.Characters.StatSettings.Current;
            // War Hammer (Building 20) or Flowing Load (Efficiency 15): 70% (not stacked)
            if (v.Stats.Has(KingOfNothing.Characters.StatType.Building, 20) || v.Stats.Has(KingOfNothing.Characters.StatType.Efficiency, 15))
                share = Mathf.Max(share, s.salvageShareMilestone);
            return share;
        }

        /// <summary>Share of the building cost (GameplaySettings: 50%) as loot piles around the site.</summary>
        void DropSalvage(float share)
        {
            var info = Info;
            var map = MapData.Instance;
            if (info == null || map == null || info.buildCost == null) return;
            var drops = new List<DropEntry>();
            foreach (var c in info.buildCost)
            {
                if (c == null || c.item == null) continue;
                int amount = Mathf.FloorToInt(c.amount * share);
                if (amount > 0) drops.Add(new DropEntry(c.item, amount));
            }
            if (drops.Count == 0) return;
            ItemDropper.Drop(drops, Area, transform.parent, map);
            Debug.Log($"[Buildings] {Definition?.DisplayName} site torn down: {Mathf.RoundToInt(share * 100f)}% of its materials dropped.", this);
        }

        /// <summary>
        /// Removes a template; the materials delivered so far are put back on the ground as loot. Started sites are
        /// torn down with Destroy instead.
        /// </summary>
        public void CancelConstruction()
        {
            if (!IsTemplate) return;
            var map = MapData.Instance;
            if (supplied.Count > 0 && map != null)
            {
                var drops = new List<DropEntry>();
                foreach (var x in supplied) if (x.item != null && x.count > 0) drops.Add(new DropEntry(x.item, x.count));
                ItemDropper.Drop(drops, Area, transform.parent, map);
            }
            supplied.Clear();
            ReleaseAll();
            Remove();
        }

        /// <summary>Ruin Digger (Mining 5): only ruins (destroyed look) and never the castle.</summary>
        public bool CanBeDug => phase == BuildingPhase.Destroyed && !IsDepleted && Info != null && !Info.gameOverWhenDestroyed;

        /// <summary>
        /// Digs the ruin (Ruin Digger): every pickaxe hit takes away destroyed health; when it is gone, 25% of the
        /// building cost lies on the ground and the ruin is gone for good (it cannot be repaired any more).
        /// </summary>
        public void Dig(int power, GameObject digger)
        {
            if (!CanBeDug || power <= 0) return;
            int left = Health - power;
            HitShake.Play(this);
            HealthBar.Notify(this);
            if (left > 0)
            {
                SetHealth(left);
                RefreshLook(false);
                return;
            }
            // Vein Eye (Mining 5): 25% of the cost back as scrap
            DropSalvage(KingOfNothing.Characters.StatSettings.Current.scrapShare);
            Debug.Log($"[Buildings] The ruin of {Definition?.DisplayName} was dug away.", this);
            ReleaseAll();
            Remove();
        }

        // ------------------------------------------------------------------ look

        protected override int SortingOrderAt(Vector2 basePoint)
        {
            var info = Info;
            if (info != null && info.drawUnderCharacters) return Gameplay.underCharactersSortingOrder;
            return base.SortingOrderAt(basePoint);
        }

        public override bool MakesGroundWalkable
        {
            get
            {
                var info = Info;
                return info != null && info.isBridge && !IsDepleted && phase != BuildingPhase.Destroyed && !IsTemplate &&
                       (phase == BuildingPhase.Complete || info.ConstructionStageFor(Health) == null);
            }
        }

        void CreateVisuals()
        {
            var info = Info;
            // Buildings without art yet: the coloured square with its name
            if (info != null && info.UsesPlaceholder && placeholder == null)
                placeholder = KingOfNothing.Visuals.PlaceholderVisual.Attach(gameObject, info.PlaceholderId, 1f, Vector2.zero, false, FlatOffset);
            int count = info != null && info.isBridge ? Mathf.Max(1, info.CellsAlongLength) : 1;
            for (int i = visuals.Count; i < count; i++)
            {
                var go = new GameObject(i == 0 ? "Sprite" : $"Sprite {i}");
                go.transform.SetParent(transform, false);
                visuals.Add(go.AddComponent<SpriteRenderer>());
            }
            if (info != null && info.isBridge)
                for (int e = 0; e < 2; e++)
                {
                    if (joints[e] != null) continue;
                    var go = new GameObject(e == 0 ? "Joint Start" : "Joint End");
                    go.transform.SetParent(transform, false);
                    joints[e] = go.AddComponent<SpriteRenderer>();
                    joints[e].enabled = false;
                }
            InvalidateRenderers();
        }

        void Update()
        {
            bool active = MineActive;
            if (Health != lastHealth || phase != lastPhase || active != lastActive || IsTemplate != lastTemplate || (Info != null && Info.isBridge && lastBridgeVersion != bridgeVersion))
                RefreshLook(false);
            occupants.RemoveAll(u => u == null);
            if (percher == null && towerBonus) RemoveTowerBonus(null);
            UpdateTower();
            UpdateFurnace(Time.deltaTime);
            UpdateMine(Time.deltaTime);
            // Below a quarter of its health dust falls from the roof now and then
            if (phase == BuildingPhase.Complete && Health < MaxHealth * 0.25f && Time.time >= nextRoofDust)
            {
                nextRoofDust = Time.time + UnityEngine.Random.Range(5f, 12f);
                var top = VisualBounds;
                KingOfNothing.Visuals.Effects.Play(KingOfNothing.Visuals.FxKind.Dust, new Vector2(top.center.x + UnityEngine.Random.Range(-0.4f, 0.4f), top.max.y - 0.2f), 0.5f);
            }
        }

        bool MineActive => Info != null && Info.IsMine && IsUsable && occupants.Count > 0 && !MineExhausted;

        /// <summary>
        /// A field lies on the ground: it is sorted at its upper edge, so whoever works on it (with his hoe) is drawn over
        /// it and not under it. 0 for everything that stands up.
        /// </summary>
        public int FlatOffset => Type != BuildingType.Field ? 0
            : MapSorting.Order(transform.position.x, transform.position.y + Footprint.y) - MapSorting.Order(transform.position.x, transform.position.y);

        /// <summary>Shows the template / construction / finished / active / destroyed look.</summary>
        void RefreshLook(bool force)
        {
            var info = Info;
            bool active = MineActive;
            bool stateChanged = phase != lastPhase || active != lastActive;
            lastHealth = Health;
            lastPhase = phase;
            lastActive = active;
            lastBridgeVersion = bridgeVersion;
            bool walkable = MakesGroundWalkable;
            if (walkable != lastWalkable)
            {
                lastWalkable = walkable;
                bridgeVersion++;
                lastBridgeVersion = bridgeVersion;
            }
            if (info == null || visuals.Count == 0) return;
            // Wear: below half health one tone darker (Asset Listesi)
            worn = phase == BuildingPhase.Complete && Health < MaxHealth * 0.5f;
            var wearTint = worn ? new Color(0.82f, 0.82f, 0.82f) : Color.white;
            if (placeholder != null)
            {
                float a = IsTemplate ? BaseAlpha : phase == BuildingPhase.Construction ? 0.65f : 1f;
                placeholder.SetAlpha(a);
                placeholder.SetTint(phase == BuildingPhase.Destroyed ? new Color(0.45f, 0.42f, 0.4f) : wearTint);
                placeholder.UpdateSorting();
            }

            BuildingStage stage = null;
            if (phase == BuildingPhase.Destroyed) stage = info.DestroyedStageFor(Health);
            else if (phase == BuildingPhase.Construction && !IsTemplate) stage = info.ConstructionStageFor(Health);

            var sprite = stage != null ? stage.sprite : IsAbandoned ? info.AbandonedSprite : active && info.activeSprite != null ? info.activeSprite : info.FinishedSprite;
            float scale = stage != null ? stage.scale : info.finishedScale;
            float inset = stage != null ? stage.groundInset : info.GroundInset;
            bool repeat = stage != null && stage.repeatPerCell;
            bool tiles = stage == null && info.isBridge && info.HasBridgeTiles;
            var ground = GroundPoint;
            int order = SortingOrderAt(ground);
            float alpha = BaseAlpha;
            // Only touch the opacity when the template state changes (the proximity fade owns it otherwise)
            bool template = IsTemplate;
            bool setAlpha = force || template != lastTemplate;
            lastTemplate = template;

            for (int i = 0; i < visuals.Count; i++)
            {
                var r = visuals[i];
                bool used = sprite != null && (i == 0 || repeat || tiles);
                r.enabled = used;
                if (!used) continue;
                var cellSprite = tiles ? TileFor(i, visuals.Count) : sprite;
                r.sprite = cellSprite;
                r.sortingOrder = order;
                r.transform.localScale = new Vector3(scale, scale, 1f);
                {
                    var c = r.color;
                    r.color = new Color(wearTint.r, wearTint.g, wearTint.b, setAlpha ? alpha : c.a);
                }
                Vector2 local;
                if (repeat || tiles)
                {
                    var cellCenter = CellCenterAlong(i);
                    local = cellCenter - ground - (Vector2)cellSprite.bounds.center * scale;
                }
                else if (info.centerOnFootprint)
                {
                    var center = new Vector2(Cell.x + Footprint.x * 0.5f, Cell.y + Footprint.y * 0.5f);
                    local = center - ground - (Vector2)cellSprite.bounds.center * scale;
                }
                else
                {
                    // Stand the sprite's visible base on the ground point
                    local = new Vector2(-cellSprite.bounds.center.x * scale, (cellSprite.bounds.extents.y - cellSprite.bounds.center.y - inset) * scale);
                }
                r.transform.localPosition = new Vector3(local.x, local.y, 0f);
            }
            UpdateJoints(tiles, ground, order, setAlpha ? alpha : -1f);
            if (percher != null) percher.SetPerchSortingOrder(order + 1);
            if (force || stateChanged || sprite != shownSprite) AnyChanged?.Invoke(this);
            shownSprite = sprite;
        }

        /// <summary>
        /// Where this bridge's end meets a bridge running the other way, a middle tile is laid under both bridges from
        /// this end into the other bridge's cell, so the two join without a gap and the other bridge keeps its posts.
        /// </summary>
        void UpdateJoints(bool tiles, Vector2 ground, int order, float alpha)
        {
            var info = Info;
            var map = MapData.Instance;
            for (int e = 0; e < 2; e++)
            {
                var joint = joints[e];
                if (joint == null) continue;
                bool show = false;
                if (tiles && map != null && info.tileMiddle != null)
                {
                    var endCell = e == 0 ? BridgeRules.StartCell(Area) : BridgeRules.EndCell(Area);
                    var outward = e == 0 ? BridgeRules.StartOutward(Area) : BridgeRules.EndOutward(Area);
                    var ahead = BridgeRules.AheadOf(map, endCell, outward, this);
                    if (ahead != null && BridgeRules.IsHorizontal(ahead.Area) != BridgeRules.IsHorizontal(Area))
                    {
                        show = true;
                        var sprite = info.tileMiddle;
                        joint.sprite = sprite;
                        joint.sortingOrder = order - 1; // under both bridges: their posts and planks stay on top
                        joint.transform.localScale = Vector3.one;
                        // From this end's centre to the middle of the other bridge's cell, so the planks meet without a gap
                        var center = (Vector2)MapData.CellCenter(endCell) + (Vector2)outward * 0.5f;
                        var local = center - ground - (Vector2)sprite.bounds.center;
                        joint.transform.localPosition = new Vector3(local.x, local.y, 0f);
                        if (alpha >= 0f)
                        {
                            var c = joint.color;
                            joint.color = new Color(c.r, c.g, c.b, alpha);
                        }
                    }
                }
                joint.enabled = show;
            }
        }

        Vector2 CellCenterAlong(int i)
        {
            bool horizontal = Footprint.x >= Footprint.y;
            return horizontal ? new Vector2(Cell.x + i + 0.5f, Cell.y + 0.5f) : new Vector2(Cell.x + 0.5f, Cell.y + i + 0.5f);
        }

        /// <summary>Bridge tile of cell i: the ends have their posts, unless another bridge joins there.</summary>
        Sprite TileFor(int i, int count)
        {
            var info = Info;
            if (count <= 1) return info.tileMiddle;
            var map = MapData.Instance;
            if (i == 0) return map != null && BridgeRules.JoinedAt(map, Area, BridgeRules.StartCell(Area), BridgeRules.StartOutward(Area), this) ? info.tileMiddle : info.tileStart;
            if (i == count - 1) return map != null && BridgeRules.JoinedAt(map, Area, BridgeRules.EndCell(Area), BridgeRules.EndOutward(Area), this) ? info.tileMiddle : info.tileEnd;
            return info.tileMiddle;
        }

        // ------------------------------------------------------------------ characters inside

        /// <summary>Start of the "full" refusal reason (housing checks it).</summary>
        public const string FullReason = "Dolu";

        public bool Accepts(Unit unit, out string reason)
        {
            reason = null;
            var info = Info;
            if (info == null || unit == null) { reason = "Kimse giremez"; return false; }
            if (phase == BuildingPhase.Construction) { reason = "Henüz bitmedi"; return false; }
            if (phase == BuildingPhase.Destroyed) { reason = "Yıkık: önce onarılmalı"; return false; }
            if (IsAbandoned) { reason = AbandonedReason; return false; }
            if (Capacity == 0 || Type == BuildingType.Tower || Type == BuildingType.Bridge || Type == BuildingType.Furnace) { reason = "Kimse giremez"; return false; }
            if (MineExhausted) { reason = "Tükendi"; return false; }
            var role = unit.Villager != null ? unit.Villager.Role : VillagerRole.Villager;
            bool allowed = VillagerRoles.IsSoldier(role) ? info.soldiersCanEnter
                         : role == VillagerRole.Priest ? info.priestsCanEnter
                         : info.villagersCanEnter;
            if (!allowed) { reason = $"{VillagerRoles.Name(role)} giremez"; return false; }
            if (occupants.Contains(unit)) { reason = "Zaten içeride"; return false; }
            if (info.IsMine && unit.Villager != null && !unit.Villager.Stats.CanDo(KingOfNothing.Characters.StatType.Mining)) { reason = "Kazamaz (Madencilik 0)"; return false; }
            int capacity = Info.capacity < 0 ? -1 : (Type == BuildingType.Tower ? 1 : Info.capacity + MineCapacityBonus(unit));
            if (capacity > 0 && OccupantCount >= capacity) { reason = $"{FullReason} ({OccupantCount}/{capacity})"; return false; }
            return true;
        }

        public bool Enter(Unit unit)
        {
            if (!Accepts(unit, out _)) return false;
            occupants.Add(unit);
            unit.EnterHost(this, true, Vector2.zero, 0);
            AnyChanged?.Invoke(this);
            return true;
        }

        public void Release(Unit unit)
        {
            if (unit == null) return;
            if (unit == percher)
            {
                ComeDown();
                return;
            }
            if (!occupants.Remove(unit)) return;
            mineTimers.Remove(unit);
            unit.LeaveHost(ExitPoint());
            AnyChanged?.Invoke(this);
        }

        /// <summary>Everybody out (destroyed, removed).</summary>
        public void ReleaseAll()
        {
            if (percher != null) ComeDown();
            for (int i = occupants.Count - 1; i >= 0; i--)
            {
                var u = occupants[i];
                occupants.RemoveAt(i);
                if (u != null) u.LeaveHost(ExitPoint());
            }
            AnyChanged?.Invoke(this);
        }

        Vector2 ExitPoint() => DoorPoint + new Vector2(UnityEngine.Random.Range(-0.35f, 0.35f), -UnityEngine.Random.Range(0f, 0.3f));

        // ------------------------------------------------------------------ tower

        Vector2 PerchPoint => GroundPoint + (Info != null ? Info.perchOffset : new Vector2(0f, 2.3f));

        public bool CanClimb(Unit unit, out string reason)
        {
            reason = null;
            if (Type != BuildingType.Tower) { reason = "Kule değil"; return false; }
            if (phase == BuildingPhase.Construction) { reason = "Henüz bitmedi"; return false; }
            if (phase == BuildingPhase.Destroyed) { reason = "Yıkık: önce onarılmalı"; return false; }
            if (IsAbandoned) { reason = AbandonedReason; return false; }
            if (percher != null && percher != unit) { reason = $"Tepede {NameOf(percher)} var (1/1)"; return false; }
            if (percher == unit) { reason = "Zaten tepede"; return false; }
            return true;
        }

        public bool Climb(Unit unit)
        {
            if (!CanClimb(unit, out _)) return false;
            percher = unit;
            perchSince = Time.time;
            archeryApplied = 0;
            unit.EnterHost(this, false, PerchPoint, SortingOrderAt(GroundPoint) + 1);
            unit.Face(Vector2.right);
            if (IsUsefulArcher(unit)) ApplyTowerBonus();
            AnyChanged?.Invoke(this);
            return true;
        }

        public void ComeDown()
        {
            var unit = percher;
            if (unit == null) return;
            RemoveTowerBonus(unit);
            percher = null;
            unit.LeaveHost(DoorPoint);
            AnyChanged?.Invoke(this);
        }

        /// <summary>An archer on the tower: shoots from it and gets its bonuses.</summary>
        public static bool IsUsefulArcher(Unit unit)
        {
            var villager = unit != null ? unit.Villager : null;
            return villager != null && villager.Role == VillagerRole.Archer;
        }

        /// <summary>Range multiplier of a unit (an archer on this tower shoots twice as far).</summary>
        public float RangeMultiplierFor(Unit unit) =>
            unit != null && unit == percher && IsUsefulArcher(unit) && Info != null ? Info.archerRangeMultiplier : 1f;

        /// <summary>Eagle Eye (Archery 20): extra cells of range on top of a tower.</summary>
        public float RangeBonusFor(Unit unit) =>
            unit != null && unit == percher && IsUsefulArcher(unit) && unit.Villager.Stats.Has(StatType.Archery, 10)
                ? KingOfNothing.Characters.StatSettings.Current.windReaderTowerRange : 0f;

        /// <summary>Archery points the archer on top got from the tower so far.</summary>
        public int ArcheryBonus => archeryApplied;

        void ApplyTowerBonus()
        {
            if (towerBonus || Info == null || Definition == null || phase != BuildingPhase.Complete) return;
            towerBonus = true;
            ApplyPhaseMax(true, true);
        }

        void RemoveTowerBonus(Unit unit)
        {
            if (unit != null && unit.Villager != null && archeryApplied != 0)
                unit.Villager.Stats.SetBonus(StatType.Archery, 0);
            archeryApplied = 0;
            if (!towerBonus || Definition == null) return;
            towerBonus = false;
            if (phase != BuildingPhase.Complete) return;
            ApplyPhaseMax(true, true);
            if (Health < 1 && !collapsing) SetHealth(1);
        }

        /// <summary>Tower: an archer on top gets Archery +5 at once (temporary; opens the milestones while up there).</summary>
        void UpdateTower()
        {
            if (percher == null || Info == null || !IsUsefulArcher(percher)) return;
            int wanted = KingOfNothing.Characters.StatSettings.Current.towerArcheryBonus;
            if (wanted == archeryApplied) return;
            archeryApplied = wanted;
            percher.Villager.Stats.SetBonus(StatType.Archery, archeryApplied);
            AnyChanged?.Invoke(this);
        }

        static string NameOf(Unit unit) => unit != null && unit.Villager != null ? unit.Villager.DisplayName : unit != null ? unit.name : "?";

        // ------------------------------------------------------------------ inventory

        /// <summary>Can this item be stored here (furnace: only its inputs)?</summary>
        public bool AcceptsItem(SpawnableDefinition item)
        {
            var info = Info;
            if (info == null || !info.HasInventory || item == null || IsAbandoned) return false;
            if (info.IsFurnace)
            {
                foreach (var r in info.Recipes)
                {
                    if (r.output == item) return true;
                    foreach (var i in r.inputs) if (i != null && i.item == item) return true;
                }
                return false;
            }
            return true;
        }

        /// <summary>
        /// Stores items (only in usable buildings) or delivers materials to a template. Returns how many were taken.
        /// </summary>
        public int Stock(SpawnableDefinition item, int amount, KingOfNothing.Characters.Villager supplier = null, float daysLeft = -1f)
        {
            if (RequiresMaterials)
            {
                if (supplier != null) NoteSupplier(supplier);
                int take = Mathf.Min(amount, Missing(item));
                if (take <= 0) return 0;
                string before = SaveState();
                var slot = supplied.Find(x => x.item == item);
                if (slot == null) supplied.Add(slot = new InventorySlot { item = item });
                slot.count += take;
                if (supplier != null)
                {
                    deliveredBy.TryGetValue(supplier, out int had);
                    deliveredBy[supplier] = had + take;
                }
                RaiseStateChanged(before);
                AnyChanged?.Invoke(this);
                if (MaterialsComplete) Debug.Log($"[Buildings] All materials of {Definition?.DisplayName} have arrived: construction can start.", this);
                return take;
            }
            if (!IsUsable || !AcceptsItem(item)) return 0;
            int added = inventory.Add(item, amount, daysLeft: daysLeft);
            if (added > 0) FulfilRequest(item, added);
            return added;
        }

        /// <summary>
        /// A character delivers to this template: the best supplier's efficiency lowers the needs (Thrifty Master
        /// adds 10%), and Master's Secret (Efficiency 20) makes the most expensive material of every 5th template free.
        /// </summary>
        void NoteSupplier(KingOfNothing.Characters.Villager supplier)
        {
            var stats = supplier.Stats;
            int level = stats.Base(KingOfNothing.Characters.StatType.Efficiency);
            bool first = !suppliers.Contains(supplier.Id);
            bool changed = level > supplierLevel || (!thrifty && stats.Has(KingOfNothing.Characters.StatType.Efficiency, 10)) || first;
            if (!changed) return;
            string before = SaveState();
            supplierLevel = Mathf.Max(supplierLevel, level);
            if (stats.Has(KingOfNothing.Characters.StatType.Efficiency, 10)) thrifty = true;
            if (first)
            {
                suppliers.Add(supplier.Id);
                if (stats.Has(KingOfNothing.Characters.StatType.Efficiency, 20) && string.IsNullOrEmpty(freeMaterial))
                {
                    supplier.Memory.suppliedTemplates++;
                    if (supplier.Memory.suppliedTemplates % Mathf.Max(1, KingOfNothing.Characters.StatSettings.Current.masterSecretEvery) == 0)
                    {
                        DropEntry best = null;
                        foreach (var c in Info.buildCost) if (c != null && c.item != null && (best == null || c.amount > best.amount)) best = c;
                        if (best != null)
                        {
                            freeMaterial = best.item.name;

                        }
                    }
                }
            }
            RaiseStateChanged(before);
            AnyChanged?.Invoke(this);
        }

        // ------------------------------------------------------------------ delivery requests (training materials)

        /// <summary>Items haulers should bring here (what a training still needs).</summary>
        public IReadOnlyList<InventorySlot> Requests => requests;

        /// <summary>Asks the haulers to bring items (replaces the earlier request for the item).</summary>
        public void Request(SpawnableDefinition item, int amount)
        {
            if (item == null) return;
            requests.RemoveAll(r => r.item == item);
            if (amount > 0) requests.Add(new InventorySlot { item = item, count = amount });
            RaiseKeptStateChanged();
            AnyChanged?.Invoke(this);
        }

        public void ClearRequests()
        {
            if (requests.Count == 0) return;
            requests.Clear();
            RaiseKeptStateChanged();
        }

        void FulfilRequest(SpawnableDefinition item, int amount)
        {
            var r = requests.Find(x => x.item == item);
            if (r == null) return;
            r.count -= amount;
            if (r.count <= 0) requests.Remove(r);
            RaiseKeptStateChanged();
        }

        /// <summary>How many of the item haulers should still bring.</summary>
        public int Requested(SpawnableDefinition item)
        {
            var r = requests.Find(x => x.item == item);
            return r != null ? Mathf.Min(r.count, inventory.SpaceFor(item)) : 0;
        }

        /// <summary>Takes items out. Returns how many were taken.</summary>
        public int Withdraw(SpawnableDefinition item, int amount)
        {
            if (!IsUsable) return 0;
            return inventory.Take(item, amount);
        }

        /// <summary>Space left for the item here (0 if it is not accepted).</summary>
        public int SpaceFor(SpawnableDefinition item) =>
            RequiresMaterials ? Missing(item) : IsUsable && AcceptsItem(item) ? inventory.SpaceFor(item) : 0;

        // ------------------------------------------------------------------ treasury (stores of castle and houses)

        static bool IsStore(Building b) => b != null && b.IsUsable && b.Info != null && b.Info.HasInventory && !b.Info.IsFurnace && !b.Info.privateStorage;

        /// <summary>A store of the kingdom (castle, houses): not the furnace, not the training storages.</summary>
        public bool IsPublicStore => IsStore(this);

        /// <summary>True if the kingdom has at least one finished store (castle or house).</summary>
        public static bool AnyStore() => All.Exists(IsStore);

        /// <summary>
        /// Developer mode: every resource of the kingdom is endless (costs are passed, nothing is taken from the
        /// stores). The real amounts stay untouched in the stores, so they are there again when the mode is turned off.
        /// </summary>
        public static bool DevInfinite => KingOfNothing.Core.GameModeManager.IsDeveloperMode;

        /// <summary>The amount every resource shows while it is endless (developer mode).</summary>
        public const int DevAmount = 9999;

        /// <summary>Items of a kind in all stores (castle first, then houses...).</summary>
        public static int TreasuryCount(SpawnableDefinition item)
        {
            int total = 0;
            foreach (var b in All) if (IsStore(b)) total += b.inventory.Count(item);
            if (DevInfinite && item != null) return Mathf.Max(total, DevAmount);
            return total;
        }

        /// <summary>Every item kind in the stores with its total (resource bar).</summary>
        public static Dictionary<SpawnableDefinition, int> TreasuryContents()
        {
            var result = new Dictionary<SpawnableDefinition, int>();
            foreach (var b in All)
            {
                if (!IsStore(b)) continue;
                foreach (var slot in b.inventory.Slots)
                {
                    if (slot.item == null) continue;
                    result.TryGetValue(slot.item, out int n);
                    result[slot.item] = n + slot.count;
                }
            }
            if (DevInfinite)
            {
                var map = MapData.Instance;
                if (map != null && map.Gameplay != null)
                    foreach (var item in map.Gameplay.resourceBarItems)
                        if (item != null) result[item] = DevAmount;
                foreach (var key in new List<SpawnableDefinition>(result.Keys)) result[key] = Mathf.Max(result[key], DevAmount);
            }
            return result;
        }

        static List<Building> StoresCastleFirst()
        {
            var stores = All.FindAll(IsStore);
            stores.Sort((a, b) => (a.Type == BuildingType.Castle ? 0 : 1).CompareTo(b.Type == BuildingType.Castle ? 0 : 1));
            return stores;
        }

        /// <summary>Takes items from the stores (castle first). False (nothing taken) if there are not enough.</summary>
        public static bool SpendFromTreasury(SpawnableDefinition item, int amount)
        {
            if (amount <= 0) return true;
            // developer mode: endless, nothing is taken (the stores keep their real amounts)
            if (DevInfinite && item != null) return true;
            if (item == null || TreasuryCount(item) < amount) return false;
            foreach (var b in StoresCastleFirst())
            {
                if (amount <= 0) break;
                amount -= b.Withdraw(item, amount);
            }
            return true;
        }

        /// <summary>Puts items into the stores (castle first). Returns how many did not fit.</summary>
        public static int Deposit(SpawnableDefinition item, int amount)
        {
            foreach (var b in StoresCastleFirst())
            {
                if (amount <= 0) break;
                amount -= b.Stock(item, amount);
            }
            return Mathf.Max(0, amount);
        }

        public static bool CanAfford(IReadOnlyList<DropEntry> cost)
        {
            if (cost == null) return true;
            foreach (var c in cost)
                if (c != null && c.item != null && c.amount > 0 && TreasuryCount(c.item) < c.amount) return false;
            return true;
        }

        public static bool Pay(IReadOnlyList<DropEntry> cost)
        {
            if (!CanAfford(cost)) return false;
            if (cost != null)
                foreach (var c in cost)
                    if (c != null && c.item != null && c.amount > 0) SpendFromTreasury(c.item, c.amount);
            return true;
        }

        /// <summary>Number of buildings of a definition (sites included, abandoned kingdoms' buildings not).</summary>
        public static int CountOf(BuildingDefinition definition)
        {
            int n = 0;
            foreach (var b in All) if (b != null && b.Definition == definition && !b.IsDepleted && !b.IsAbandoned) n++;
            return n;
        }

        /// <summary>Number of buildings of a type (sites included).</summary>
        public static int CountOf(BuildingType type, bool onlyUsable = false)
        {
            int n = 0;
            foreach (var b in All)
                if (b != null && b.Type == type && !b.IsDepleted && (!onlyUsable || b.IsUsable)) n++;
            return n;
        }

        // ------------------------------------------------------------------ furnace

        /// <summary>Recipe the furnace works on (-1 = none).</summary>
        public FurnaceRecipe CurrentRecipe => Info != null && furnaceRecipe >= 0 && furnaceRecipe < Info.Recipes.Count ? Info.Recipes[furnaceRecipe] : null;

        /// <summary>Inputs of a recipe for a baker (Fire Keeper, Baking 5: one wood less).</summary>
        public static int InputAmount(FurnaceRecipe recipe, DropEntry input, KingOfNothing.Characters.Villager baker)
        {
            int amount = input.amount;
            if (baker != null && input.item != null && input.item.ResourceType == ResourceType.Wood &&
                baker.Stats.Has(KingOfNothing.Characters.StatType.Baking, 5))
                amount = Mathf.Max(1, amount - (KingOfNothing.Characters.StatSettings.Current.cycleWood - KingOfNothing.Characters.StatSettings.Current.cycleWoodFireKeeper));
            return amount;
        }

        /// <summary>Has the furnace everything for one cycle of the recipe (inputs inside, room for the output)?</summary>
        public bool CanRun(FurnaceRecipe recipe, KingOfNothing.Characters.Villager baker)
        {
            if (recipe == null || recipe.output == null || !IsUsable) return false;
            foreach (var i in recipe.inputs)
                if (i != null && i.item != null && inventory.Count(i.item) < InputAmount(recipe, i, baker)) return false;
            return inventory.SpaceFor(OutputFor(recipe, baker)) >= recipe.outputAmount + 1;
        }

        /// <summary>
        /// What a cycle makes: cooking bakers with Feast Meal (15) make feast meat, Hearth Master (20) a few master
        /// meals a day.
        /// </summary>
        public SpawnableDefinition OutputFor(FurnaceRecipe recipe, KingOfNothing.Characters.Villager baker)
        {
            if (recipe == null) return null;
            if (!recipe.cooking || baker == null) return recipe.output;
            var c = KingOfNothing.Characters.CharacterSettings.Current;
            var stats = baker.Stats;
            if (stats.Has(KingOfNothing.Characters.StatType.Baking, 20) && c.masterMeat != null)
            {
                var m = baker.Memory;
                if (m.masterMealDay != GameClock.Today) { m.masterMealDay = GameClock.Today; m.masterMealsToday = 0; }
                if (m.masterMealsToday < KingOfNothing.Characters.StatSettings.Current.hearthMeatsPerDay && recipe.output == c.cookedMeat) return c.masterMeat;
            }
            return recipe.output;
        }

        /// <summary>
        /// A baker works the furnace for a frame (called by the baker's job while standing at it). The furnace only
        /// works with a baker: speed x (0.7 + 0.03 x baking), wood can be saved (1.5% per level), Perfect Cast (10)
        /// adds a coin now and then, cooking can give an extra portion. Returns true when a cycle was finished.
        /// </summary>
        public bool OperateFurnace(int recipeIndex, KingOfNothing.Characters.Villager baker, float deltaTime)
        {
            var info = Info;
            if (info == null || !info.IsFurnace || baker == null) return false;
            var recipes = info.Recipes;
            if (recipeIndex < 0 || recipeIndex >= recipes.Count) return false;
            var recipe = recipes[recipeIndex];
            if (!CanRun(recipe, baker))
            {
                furnaceProgress = 0f;
                return false;
            }
            if (furnaceRecipe != recipeIndex) furnaceProgress = 0f;
            furnaceRecipe = recipeIndex;
            furnaceOperatedUntil = Time.time + 0.3f;
            furnaceProgress += deltaTime * KingOfNothing.Characters.StatEffects.BakingSpeed(baker);
            if (furnaceProgress < recipe.seconds) return false;
            furnaceProgress = 0f;

            var s = KingOfNothing.Characters.StatSettings.Current;
            int level = baker.Stats.Get(KingOfNothing.Characters.StatType.Baking);
            foreach (var i in recipe.inputs)
            {
                if (i == null || i.item == null) continue;
                int amount = InputAmount(recipe, i, baker);
                if (i.item.ResourceType == ResourceType.Wood)
                {
                    int saved = 0;
                    for (int n = 0; n < amount; n++) if (UnityEngine.Random.value < s.fuelSavingPerLevel * level) saved++;
                    amount = Mathf.Max(amount > 0 ? 1 : 0, amount - saved);
                }
                inventory.Take(i.item, amount);
            }
            var output = OutputFor(recipe, baker);
            int made = recipe.outputAmount;
            var coin = Gameplay.goldCoin;
            // Perfect Cast (Baking 10): sometimes one more coin
            if (output == coin && baker.Stats.Has(KingOfNothing.Characters.StatType.Baking, 10) && UnityEngine.Random.value < s.perfectCastChance) made++;
            if (output == KingOfNothing.Characters.CharacterSettings.Current.masterMeat && output != null) baker.Memory.masterMealsToday++;
            inventory.Add(output, made);
            inventory.MarkQuality(output, KingOfNothing.Characters.StatEffects.SatietyBonus(baker), KingOfNothing.Characters.StatEffects.FreshnessBonus(baker),
                baker.Stats.Has(KingOfNothing.Characters.StatType.Baking, 15));
            // XP: every cycle, every produced food 2 x its satiety, every gold coin
            float xp = s.bakeCycleXp;
            if (output == coin) xp += s.bakeCoinXp * made;
            else if (output != null && output.IsFood) xp += s.bakeSatietyXp * output.FoodValue * made;
            baker.GainXp(KingOfNothing.Characters.StatType.Baking, xp);
            CountMeal(baker, output, made);
            return true;
        }

        void UpdateFurnace(float deltaTime)
        {
            var info = Info;
            if (info == null || !info.IsFurnace) return;
            // Works only while a baker operates it
            bool working = IsUsable && Time.time < furnaceOperatedUntil;
            furnaceWorking = working;
            if (smoke != null) smoke.Emitting = working;
            if (!working && Time.time > furnaceOperatedUntil + 1f) furnaceProgress = 0f;
        }

        /// <summary>Progress of the current cycle (0..1).</summary>
        public float FurnaceCycleProgress
        {
            get
            {
                var r = CurrentRecipe;
                return r != null && r.seconds > 0f ? Mathf.Clamp01(furnaceProgress / r.seconds) : 0f;
            }
        }

        // ------------------------------------------------------------------ gold mine

        /// <summary>
        /// Every miner inside brings a gold out after 125 - 5 x mining seconds (stat table: 120 s at 1, 25 s at 20)
        /// and learns from it; Reserve Keeper (15) leaves the reserve untouched now and then.
        /// </summary>
        void UpdateMine(float deltaTime)
        {
            var info = Info;
            if (info == null || !info.IsMine || occupants.Count == 0 || !IsUsable) return;
            if (MineExhausted)
            {
                Debug.Log($"[Buildings] {Definition.DisplayName} is exhausted.", this);
                ReleaseAll();
                return;
            }
            var s = KingOfNothing.Characters.StatSettings.Current;
            foreach (var miner in occupants)
            {
                if (miner == null || MineExhausted) continue;
                var v = miner.Villager;
                mineTimers.TryGetValue(miner, out float timer);
                timer += deltaTime;
                float interval = v != null ? KingOfNothing.Characters.StatEffects.MineSeconds(v) : Mathf.Max(0.1f, info.mineInterval);
                if (timer >= interval)
                {
                    timer -= interval;
                    bool keep = v != null && v.Stats.Has(KingOfNothing.Characters.StatType.Mining, 15) && UnityEngine.Random.value < s.reserveKeeperShare;
                    if (info.mineReserve > 0 && !keep)
                    {
                        string before = SaveState();
                        mineReserve = MineReserve - 1;
                        RaiseStateChanged(before);
                    }
                    DropAtDoor(info.mineOutput, 1);
                    if (v != null)
                    {
                        v.GainXp(KingOfNothing.Characters.StatType.Mining, s.goldOreXp);
                        DeepMineFind(v);
                    }
                }
                mineTimers[miner] = timer;
            }
        }

        /// <summary>Seconds until this miner's next gold.</summary>
        public float MineTimeLeft(Unit miner)
        {
            if (miner == null || Info == null || !Info.IsMine) return 0f;
            mineTimers.TryGetValue(miner, out float timer);
            float interval = miner.Villager != null ? KingOfNothing.Characters.StatEffects.MineSeconds(miner.Villager) : Info.mineInterval;
            return Mathf.Max(0f, interval - timer);
        }

        // ------------------------------------------------------------------ church

        /// <summary>
        /// Vein Eye (Mining 5) deep in the gold mine: every gold ore rolls 1d100: 1-8 a small bone, 9-11 a skull,
        /// 12 a scroll (Mining below 5 cannot go deep).
        /// </summary>
        void DeepMineFind(KingOfNothing.Characters.Villager v)
        {
            if (v == null || !v.Stats.Has(KingOfNothing.Characters.StatType.Mining, 5)) return;
            var s = KingOfNothing.Characters.StatSettings.Current;
            var c = KingOfNothing.Characters.CharacterSettings.Current;
            int d100 = KingOfNothing.Core.Dice.Range(1, 100);
            if (d100 <= s.deepBoneMax) DropAtDoor(c.smallBone, 1);
            else if (d100 <= s.deepSkullMax) DropAtDoor(c.skull, 1);
            else if (d100 <= s.deepScrollMax) KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.DeepMine, DoorPoint, 1000f, v);
        }

        /// <summary>Counts cooked meals for the King of Breads and Pastries title.</summary>
        static void CountMeal(KingOfNothing.Characters.Villager baker, SpawnableDefinition output, int made)
        {
            var c = KingOfNothing.Characters.CharacterSettings.Current;
            if (output == null) return;
            if (output == c.bread) baker.CountTitle(KingOfNothing.Characters.TitleCounter.BreadBaked, made);
            else if (output == c.cookedMeat) baker.CountTitle(KingOfNothing.Characters.TitleCounter.MeatCooked, made);
            else if (output == c.cookedFish) baker.CountTitle(KingOfNothing.Characters.TitleCounter.FishCooked, made);
            else if (output == c.masterMeat) baker.CountTitle(KingOfNothing.Characters.TitleCounter.HearthMeatCooked, made);
        }

        /// <summary>Puts items on the pile at the door (a new pile when it is full: piles of the item's stack size).</summary>
        void DropAtDoor(SpawnableDefinition item, int amount)
        {
            var map = MapData.Instance;
            if (map == null || item == null) return;
            var door = MapData.WorldToCell(DoorPoint);
            var nearby = new List<WorldObject>();
            map.CollectObjects(new RectInt(door.x - 1, door.y - 1, 3, 3), nearby);
            foreach (var o in nearby)
            {
                if (o == null || o.IsCarried || o.Definition != item || o.Amount >= item.StackSize) continue;
                int add = Mathf.Min(amount, item.StackSize - o.Amount);
                o.AddAmount(add);
                amount -= add;
                if (amount <= 0) return;
            }
            while (amount > 0)
            {
                if (!ItemDropper.FindFreeCell(map, new RectInt(door, Vector2Int.one), 2, out var cell)) return;
                int pile = Mathf.Min(amount, item.StackSize);
                var offset = new Vector2(UnityEngine.Random.Range(-0.15f, 0.15f), UnityEngine.Random.Range(-0.08f, 0.08f));
                WorldObjectFactory.Create(item, cell, offset, transform.parent, map, configure: o => o.Amount = pile);
                amount -= pile;
            }
        }
    }
}
