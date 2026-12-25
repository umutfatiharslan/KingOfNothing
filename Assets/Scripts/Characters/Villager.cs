using System;
using System.Collections.Generic;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// A member of the kingdom (Köylüler): identity, class, the 19 stats with experience, mood, health (no natural
    /// regeneration), satiety, a two-slot inventory and the heavy load, titles,
    /// aptitudes, the day plan, work priorities, the journal and school trainings. Movement is the Unit's job,
    /// the daily routine the CharacterBrain's. Split into partial files: Life (needs, mood flows, death),
    /// Progress (experience, milestones, titles), Combat (being hit) and Feedback (bubbles, body language, tints).
    /// </summary>
    [RequireComponent(typeof(Unit))]
    [DisallowMultipleComponent]
    public partial class Villager : MonoBehaviour, ICombatTarget, IStatusHost, IHealthDisplay
    {
        public static readonly List<Villager> All = new List<Villager>();

        [SerializeField] string id;
        [SerializeField] VillagerIdentity identity = new VillagerIdentity();
        [SerializeField] VillagerRole role = VillagerRole.Villager;
        [SerializeField] VillagerOrigin origin = VillagerOrigin.Free;
        [SerializeField] StatBlock stats = new StatBlock();
        [SerializeField] VillagerNeeds needs = new VillagerNeeds();
        [SerializeField] MoodState mood = new MoodState();
        [SerializeField] List<InventoryItem> inventory = new List<InventoryItem>();
        [SerializeField] TitleState titles = new TitleState();
        [SerializeField] List<StatType> aptitudes = new List<StatType>();
        [SerializeField] int[] schedule = new int[0];
        [SerializeField] List<WorkPriority> priorities = new List<WorkPriority>();
        [SerializeField] List<JournalEntry> journal = new List<JournalEntry>();
        [SerializeField] VillagerMemory memory = new VillagerMemory();
        [SerializeField] TrainingAssignment training = new TrainingAssignment();
        [Tooltip("Wound of Transformation: max HP lowered by this much (0-20); walk and work x0.8; some stat caps.")]
        [SerializeField] bool wound;
        [SerializeField] int woundHealth;

        [Header("Name tag")]
        [SerializeField] bool showNameTag = true;
        [SerializeField] Vector3 nameTagOffset = new Vector3(0f, 1.35f, 0f);
        [Min(0.01f)] [SerializeField] float nameTagCharacterSize = 0.08f;
        [SerializeField] Color nameTagColor = Color.white;

        /// <summary>(villager, stat, new level).</summary>
        public static event Action<Villager, StatType, int> LevelUp;
        /// <summary>A villager of the kingdom died (kingdom death).</summary>
        public static event Action<Villager> Died;
        /// <summary>Any villager joined the kingdom (new game, migrants, slaves bought, warriors invited...).</summary>
        public static event Action<Villager> Joined;
        public event Action<Villager, VillagerRole> RoleChanged;

        public const int InventorySlots = 2;
        const int MaxJournalEntries = 300;

        Unit unit;
        TextMesh nameTag;
        StatusEffects status;
        bool dead;

        public string Id => id;
        public VillagerIdentity Identity => identity;
        /// <summary>The name alone.</summary>
        public string DisplayName => identity.displayName;
        /// <summary>The worn title and the name ("Baltaların Hükümdarı Ayşe").</summary>
        public string FullName => titles.Active != TitleType.None ? Characters.Titles.Name(titles.Active) + " " + identity.displayName : identity.displayName;
        public VillagerRole Role => role;
        public VillagerOrigin Origin => origin;
        public StatBlock Stats => stats;
        public VillagerNeeds Needs => needs;
        public MoodState Mood => mood;
        public IReadOnlyList<InventoryItem> Inventory => inventory;
        public TitleState Titles => titles;
        public IReadOnlyList<StatType> Aptitudes => aptitudes;
        public Unit Movement => unit;
        public VillagerMemory Memory => memory;
        public TrainingAssignment Training => training;
        public IReadOnlyList<JournalEntry> Journal => journal;
        public IReadOnlyList<WorkPriority> Priorities => priorities;
        public StatusEffects Status => status != null ? status : status = StatusEffects.Of(this);
        public Sprite Avatar => CharacterSettings.Current.AvatarFor(role);
        public CharacterBrain Brain { get; private set; }
        public bool HasWound => wound;
        public int WoundHealth => woundHealth;
        public bool IsSlave => origin == VillagerOrigin.Slave;
        public bool IsSoldier => VillagerRoles.IsSoldier(role);
        public bool IsPriest => role == VillagerRole.Priest;
        public bool IsBard => role == VillagerRole.Bard;
        public bool IsDead => dead;
        /// <summary>Lost control: the Flute's Captive or the Captive of the Scream.</summary>
        public bool IsCaptive => memory.captiveSince >= 0f;
        /// <summary>Changing clothes in the barracks (cannot fight, cannot be targeted).</summary>
        public bool IsEquipping => Time.time < memory.equipUntil;

        static StatSettings S => StatSettings.Current;
        static CharacterSettings C => CharacterSettings.Current;

        void Awake()
        {
            unit = GetComponent<Unit>();
            if (string.IsNullOrEmpty(id)) id = Guid.NewGuid().ToString("N");
            stats.Roller = S.RollLevel;
            stats.Clean();
            EnsureSchedule();
            EnsurePriorities();
            stats.Changed += OnStatChanged;
            stats.LevelGained += OnLevelGained;
            if (showNameTag) CreateNameTag();
            Brain = GetComponent<CharacterBrain>();
            if (Brain == null) Brain = gameObject.AddComponent<CharacterBrain>();
            AwakeFeedback();
        }

        void Start()
        {
            ApplyRoleLook();
            stats.EnsureRolled();
            UpdateMaxHealth(false);
            ApplyHeight();
        }

        void OnEnable()
        {
            All.Add(this);
            GameClock.DayPassed += OnDayPassed;
            KingOfNothing.Core.GameCalendar.MorningStarted += OnMorning;
        }

        void OnDisable()
        {
            All.Remove(this);
            GameClock.DayPassed -= OnDayPassed;
            KingOfNothing.Core.GameCalendar.MorningStarted -= OnMorning;
        }

        void OnDestroy()
        {
            stats.Changed -= OnStatChanged;
            stats.LevelGained -= OnLevelGained;
        }

        // ------------------------------------------------------------------ setup

        /// <summary>Sets up a freshly created villager (stats already rolled by StatRoller).</summary>
        public void Setup(string displayName, int age, VillagerRole newRole, VillagerOrigin newOrigin = VillagerOrigin.Free)
        {
            identity.displayName = displayName;
            identity.age = age;
            gameObject.name = displayName;
            origin = newOrigin;
            SetRole(newRole, false);
            if (nameTag != null) WorldText.SetText(nameTag, displayName);
            UpdateMaxHealth(false);
            needs.Health.current = needs.Health.max;
            needs.Satiety.current = needs.Satiety.max;
            mood.value = MoodCap * (origin == VillagerOrigin.Slave ? C.slaveStartMood : C.startMood);
            if (origin == VillagerOrigin.Slave) memory.bondageSince = KingOfNothing.World.Buildings.GameClock.Now;
            AddJournal(origin == VillagerOrigin.Slave ? JournalLines.JoinedSlave : newRole == VillagerRole.Bard ? JournalLines.OzanJoined : JournalLines.Joined);
            Joined?.Invoke(this);
        }

        /// <summary>Restores a saved character (CharacterSave).</summary>
        public void LoadFrom(string savedId, string displayName, int age, VillagerRole savedRole, VillagerOrigin savedOrigin)
        {
            id = string.IsNullOrEmpty(savedId) ? id : savedId;
            identity.displayName = displayName;
            identity.age = age;
            gameObject.name = displayName;
            role = savedRole;
            origin = savedOrigin;
            ApplyRoleLook();
            RefreshNameTag();
        }

        public void LoadParts(VillagerIdentity savedIdentity, MoodState savedMood, List<InventoryItem> savedInventory,
            TitleState savedTitles, List<StatType> savedAptitudes, bool savedWound, int savedWoundHealth)
        {
            if (savedIdentity != null)
            {
                identity.height = savedIdentity.height > 0f ? savedIdentity.height : 1f;
                ApplyHeight();
            }
            if (savedMood != null) mood = savedMood;
            inventory.Clear();
            if (savedInventory != null) foreach (var i in savedInventory) if (i != null && !string.IsNullOrEmpty(i.id)) inventory.Add(i.Clone());
            RefreshInventoryCarry();
            if (savedTitles != null) titles = savedTitles;
            aptitudes.Clear();
            if (savedAptitudes != null) aptitudes.AddRange(savedAptitudes);
            wound = savedWound;
            woundHealth = savedWoundHealth;
            RefreshNameTag();
        }

        /// <summary>Rolled once when created: aptitudes (StatRoller) and height.</summary>
        public void SetBirth(List<StatType> rolledAptitudes, float height)
        {
            aptitudes.Clear();
            if (rolledAptitudes != null) aptitudes.AddRange(rolledAptitudes);
            identity.height = height;
            ApplyHeight();
        }

        public void SetOrigin(VillagerOrigin newOrigin)
        {
            origin = newOrigin;
        }

        public bool HasAptitude(StatType stat) => aptitudes.Contains(stat);

        public void AddAptitude(StatType stat)
        {
            if (!aptitudes.Contains(stat)) aptitudes.Add(stat);
        }

        /// <summary>Wound of Transformation (half-transformed villagers who joined): rolled once when joining.</summary>
        public void ApplyWound(int healthLoss, Dictionary<StatType, int> caps)
        {
            wound = true;
            woundHealth = Mathf.Clamp(healthLoss, 0, 20);
            if (caps != null) foreach (var c in caps) stats.SetCap(c.Key, c.Value);
            UpdateMaxHealth(true);
        }

        // ------------------------------------------------------------------ class

        public void SetRole(VillagerRole newRole) => SetRole(newRole, true);

        void SetRole(VillagerRole newRole, bool log)
        {
            if (role == newRole && log) return;
            var old = role;
            role = newRole;
            if (newRole == VillagerRole.Priest) ApplyPriestStats();
            if (newRole == VillagerRole.Bard && stats.Base(StatType.MusicMastery) < 1) stats.Set(StatType.MusicMastery, 1);
            ApplyRoleLook();
            if (log)
            {
                if (newRole == VillagerRole.Priest) AddJournal(JournalLines.BecamePriest);
                else if (VillagerRoles.IsSoldier(newRole)) AddJournal(JournalLines.Equipped);
                else if (VillagerRoles.IsSoldier(old)) AddJournal(JournalLines.Unequipped);
            }
            RoleChanged?.Invoke(this, role);
        }

        /// <summary>
        /// A priest heals and does nothing else: every work and weapon stat goes to 0 for good; Defense, Walk and the
        /// innate stats stay; Healing starts at 1. The choice cannot be undone.
        /// </summary>
        void ApplyPriestStats()
        {
            if (stats.Base(StatType.Healing) < 1) stats.Set(StatType.Healing, 1);
            foreach (var s in StatInfo.Work) stats.Set(s, 0);
            foreach (var s in StatInfo.War) stats.Set(s, 0);
            training.Stop();
        }

        /// <summary>Temporary Defense of the soldier armor (AC and damage reduction only).</summary>
        public int ArmorDefense
        {
            get
            {
                switch (role)
                {
                    case VillagerRole.Warrior: return S.armorSword;
                    case VillagerRole.Lancer: return S.armorSpear;
                    case VillagerRole.Archer: return S.armorArcher;
                    default: return 0;
                }
            }
        }

        // ------------------------------------------------------------------ schedule and work priorities

        void EnsureSchedule()
        {
            if (schedule != null && schedule.Length == 24) return;
            schedule = new int[24];
            var c = C;
            for (int h = 0; h < 24; h++) schedule[h] = (int)c.DefaultBlock(h);
        }

        void EnsurePriorities()
        {
            foreach (var stat in WorkTypes.All)
                if (!priorities.Exists(p => p.stat == stat)) priorities.Add(new WorkPriority { stat = stat, priority = 3 });
        }

        public ScheduleBlock BlockAt(int hour)
        {
            EnsureSchedule();
            return (ScheduleBlock)Mathf.Clamp(schedule[Mathf.Clamp(hour, 0, 23)], 0, 2);
        }

        public void SetBlock(int hour, ScheduleBlock block)
        {
            EnsureSchedule();
            schedule[Mathf.Clamp(hour, 0, 23)] = (int)block;
        }

        public int[] ScheduleCopy()
        {
            EnsureSchedule();
            return (int[])schedule.Clone();
        }

        public void SetSchedule(int[] blocks)
        {
            if (blocks == null || blocks.Length != 24) return;
            schedule = (int[])blocks.Clone();
        }

        /// <summary>Priority of a work type: 1 (first) .. 5, 0 = never.</summary>
        public int PriorityOf(StatType stat)
        {
            var p = priorities.Find(x => x.stat == stat);
            return p != null ? p.priority : 0;
        }

        public void SetPriority(StatType stat, int priority)
        {
            var p = priorities.Find(x => x.stat == stat);
            if (p == null) priorities.Add(p = new WorkPriority { stat = stat });
            p.priority = Mathf.Clamp(priority, 0, 5);
        }

        public void LoadPriorities(List<WorkPriority> saved)
        {
            priorities.Clear();
            if (saved != null) foreach (var p in saved) if (p != null) priorities.Add(new WorkPriority { stat = p.stat, priority = p.priority });
            EnsurePriorities();
        }

        public List<WorkPriority> PrioritiesCopy()
        {
            var list = new List<WorkPriority>();
            foreach (var p in priorities) list.Add(new WorkPriority { stat = p.stat, priority = p.priority });
            return list;
        }

        /// <summary>The work of the highest work stat ("favourite work": +0.25 mood per hour while doing it).</summary>
        public StatType FavouriteWork
        {
            get
            {
                StatType best = StatType.Building;
                int level = -1;
                foreach (var s in StatInfo.Work)
                {
                    int l = stats.Base(s);
                    if (l > level) { level = l; best = s; }
                }
                return best;
            }
        }

        // ------------------------------------------------------------------ journal

        /// <summary>
        /// The journal is written later (second term), when each villager writes in his own way: for now nothing is
        /// recorded and the journal page of the book stays empty. The calls stay where the moments happen.
        /// </summary>
        public static bool JournalsWritten = false;

        public void AddJournal(string text)
        {
            if (!JournalsWritten || string.IsNullOrEmpty(text)) return;
            journal.Add(new JournalEntry { day = GameClock.Today, hour = GameClock.CurrentHour, text = text });
            if (journal.Count > MaxJournalEntries) journal.RemoveRange(0, journal.Count - MaxJournalEntries);
            OnJournalWritten();
        }

        public void LoadJournal(List<JournalEntry> entries)
        {
            journal.Clear();
            if (entries != null) journal.AddRange(entries);
        }

        public void LoadMemory(VillagerMemory saved)
        {
            if (saved != null) memory = saved;
        }

        public void LoadTraining(TrainingAssignment saved)
        {
            if (saved != null) training = saved;
        }

        // ------------------------------------------------------------------ inventory (two slots)

        public bool HasFreeSlot => inventory.Count < InventorySlots;
        /// <summary>Most of one item a slot holds.</summary>
        public const int StackMax = 10;

        public bool AddItem(InventoryItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return false;
            if (item.Stackable && AddStack(item.id, item.Count, true) == item.Count) return true;
            if (!HasFreeSlot) return false;
            inventory.Add(item);
            RefreshInventoryCarry();
            return true;
        }

        public bool RemoveItem(InventoryItem item)
        {
            bool removed = inventory.Remove(item);
            if (removed) RefreshInventoryCarry();
            return removed;
        }

        /// <summary>How many of an item still fit (filling stacks of it, then free slots).</summary>
        public int RoomFor(string id)
        {
            int room = (InventorySlots - inventory.Count) * StackMax;
            foreach (var it in inventory) if (it != null && it.id == id && it.Stackable) room += Mathf.Max(0, StackMax - it.Count);
            return room;
        }

        /// <summary>Puts up to this many of an item in the slots (its stacks first); returns how many fit.</summary>
        public int AddStack(string id, int amount, bool onlyIfAll = false)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return 0;
            if (onlyIfAll && RoomFor(id) < amount) return 0;
            int left = amount;
            foreach (var it in inventory)
            {
                if (left <= 0) break;
                if (it == null || it.id != id || !it.Stackable) continue;
                int put = Mathf.Min(StackMax - it.Count, left);
                if (put <= 0) continue;
                it.count = it.Count + put;
                left -= put;
            }
            while (left > 0 && HasFreeSlot)
            {
                int put = Mathf.Min(StackMax, left);
                inventory.Add(new InventoryItem { id = id, count = put, takenAt = GameClock.Now });
                left -= put;
            }
            RefreshInventoryCarry();
            return amount - left;
        }

        /// <summary>Takes this many from a slot (the slot empties at zero); returns how many were taken.</summary>
        public int TakeFrom(InventoryItem item, int amount)
        {
            if (item == null || amount <= 0 || !inventory.Contains(item)) return 0;
            int taken = Mathf.Min(item.Count, amount);
            item.count = item.Count - taken;
            if (item.count <= 0) inventory.Remove(item);
            RefreshInventoryCarry();
            return taken;
        }

        /// <summary>The pawn carries what is in the slots like the last work's load (wood, gold, meat).</summary>
        public void RefreshInventoryCarry()
        {
            if (unit == null) unit = GetComponent<Unit>();
            if (unit == null) return;
            // Wood or gold: the Tiny Swords carrying sheets; a lit torch: in the hand with its light; anything else
            // with a picture: held above the head
            var carry = ResourceType.None;
            Sprite held = null;
            SpawnableDefinition torch = null;
            foreach (var it in inventory)
            {
                if (it == null || !it.Stackable) continue;
                var def = ItemNames.Definition(it.id);
                if (def == null) continue;
                if (def.LightRadius > 0f)
                {
                    if (torch == null) torch = def;
                    continue;
                }
                var r = def.ResourceType;
                if ((r == ResourceType.Wood || r == ResourceType.Gold) && unit.ShowsCarried(r))
                {
                    carry = r;
                    held = null;
                    break;
                }
                if (held == null) held = ItemNames.HeldPicture(def);
            }
            unit.InventoryCarry = carry;
            unit.HeldItemSprite = held;
            if (torch != null) KingOfNothing.Visuals.HeldTorch.Show(this, torch, C.torchHandOffset, C.torchHeight);
            else KingOfNothing.Visuals.HeldTorch.Hide(this);
        }

        public InventoryItem FindItem(string itemId) => inventory.Find(i => i != null && i.id == itemId);

        public InventoryItem FindItem(Predicate<InventoryItem> match) => inventory.Find(match);

        // ------------------------------------------------------------------ look

        /// <summary>Animations of the class in the player's colour (GameplaySettings palettes).</summary>
        public void ApplyRoleLook()
        {
            if (unit == null) unit = GetComponent<Unit>();
            var map = MapData.Instance;
            if (unit == null || map == null) return;
            // the stray warriors keep their black colours, also while they serve the kingdom
            var color = origin == VillagerOrigin.StrayWarrior ? KingOfNothing.Game.PlayerColor.Black : KingOfNothing.Game.GameSession.PlayerColor;
            var set = map.Gameplay.AnimationsFor(role, color);
            if (set != null) unit.Animations = set;
            unit.ClearWorkAnimation();
        }

        /// <summary>
        /// Everyone has the same size, x1 (older saves with other heights or a body left stretched by a sign are
        /// evened out: the body sprite goes back to its own scale).
        /// </summary>
        void ApplyHeight()
        {
            identity.height = 1f;
            var bl = BodyLanguage.Of(this);
            bl.BaseScale = 1f;
            if (unit == null) unit = GetComponent<Unit>();
            if (unit != null && unit.Body != null)
            {
                bl.Rebind();
                unit.Body.transform.localScale = Vector3.one;
                unit.Body.transform.localRotation = Quaternion.identity;
            }
        }

        void CreateNameTag()
        {
            nameTag = WorldText.Create(transform, "Name Tag", identity.displayName, nameTagOffset, nameTagCharacterSize, nameTagColor,
                short.MaxValue - 10, TextAnchor.LowerCenter);
        }

        /// <summary>Over the head only the name; the title stands before it in the book (FullName).</summary>
        public void RefreshNameTag()
        {
            if (nameTag != null) WorldText.SetText(nameTag, DisplayName);
        }
    }
}
