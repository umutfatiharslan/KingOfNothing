using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>The 19 stats of the stat table (Stat Tablosu). Numbers stay fixed for the save files.</summary>
    public enum StatType
    {
        Building = 0,
        Woodcutting = 1,
        Mining = 2,
        Farming = 3,
        Efficiency = 4,
        Archery = 7,
        Defense = 9,
        Hunting = 11,
        Fishing = 12,
        Baking = 13,
        Sword = 14,
        Spear = 15,
        Health = 16,
        Healing = 17,
        WalkSpeed = 18,
        Hunger = 19,
        MusicMastery = 20,
        MoodCap = 21,
        MoodFactor = 22,
    }

    /// <summary>Families of the stat table.</summary>
    public enum StatGroup
    {
        /// <summary>Improvable work (0 = can never do or improve it).</summary>
        Work,
        /// <summary>Improvable war (0 = cannot hold the weapon).</summary>
        War,
        /// <summary>Improvable body: Defense, Walk Speed (never 0).</summary>
        Body,
        /// <summary>Class stats: Healing (priests), Music Mastery (Ozan).</summary>
        Class,
        /// <summary>Hard to improve: Health (XP only from breaking bones).</summary>
        Hard,
        /// <summary>Innate: Hunger, Mood Cap, Mood Factor (never change except special events).</summary>
        Innate,
    }

    /// <summary>Lists and Turkish names of the stats.</summary>
    public static class StatInfo
    {
        public static readonly StatType[] Work =
        {
            StatType.Building, StatType.Woodcutting, StatType.Mining, StatType.Farming,
            StatType.Hunting, StatType.Fishing, StatType.Baking, StatType.Efficiency,
        };
        public static readonly StatType[] War = { StatType.Archery, StatType.Sword, StatType.Spear };
        public static readonly StatType[] Body = { StatType.Defense, StatType.WalkSpeed };
        public static readonly StatType[] Class = { StatType.Healing, StatType.MusicMastery };
        public static readonly StatType[] Innate = { StatType.Hunger, StatType.MoodCap, StatType.MoodFactor };

        /// <summary>Every stat in the order of the character book.</summary>
        public static readonly StatType[] All =
        {
            StatType.Building, StatType.Woodcutting, StatType.Mining, StatType.Farming, StatType.Hunting, StatType.Fishing,
            StatType.Baking, StatType.Efficiency, StatType.Archery, StatType.Sword, StatType.Spear, StatType.Defense,
            StatType.WalkSpeed, StatType.Healing, StatType.MusicMastery, StatType.Health, StatType.Hunger, StatType.MoodCap,
            StatType.MoodFactor,
        };

        /// <summary>Stats that grow with experience and can be aptitudes / school subjects (not Health, not innate).</summary>
        public static readonly StatType[] Improvable =
        {
            StatType.Building, StatType.Woodcutting, StatType.Mining, StatType.Farming, StatType.Hunting, StatType.Fishing,
            StatType.Baking, StatType.Efficiency, StatType.Archery, StatType.Sword, StatType.Spear, StatType.Defense,
            StatType.WalkSpeed,
        };

        /// <summary>Heavy work (slaves work it x1.1): Mining, Builder, Woodcutting and hauling.</summary>
        public static bool IsHeavyWork(StatType s) =>
            s == StatType.Mining || s == StatType.Building || s == StatType.Woodcutting || s == StatType.Efficiency;

        public static StatGroup GroupOf(StatType type)
        {
            if (Array.IndexOf(Work, type) >= 0) return StatGroup.Work;
            if (Array.IndexOf(War, type) >= 0) return StatGroup.War;
            if (Array.IndexOf(Body, type) >= 0) return StatGroup.Body;
            if (Array.IndexOf(Class, type) >= 0) return StatGroup.Class;
            if (type == StatType.Health) return StatGroup.Hard;
            return StatGroup.Innate;
        }

        public static bool IsInnate(StatType type) => GroupOf(type) == StatGroup.Innate;

        /// <summary>Stats that are never 0 (body, health, innate).</summary>
        public static bool NeverZero(StatType type)
        {
            var g = GroupOf(type);
            return g == StatGroup.Body || g == StatGroup.Hard || g == StatGroup.Innate;
        }

        /// <summary>Stats with milestone abilities (Mood Cap and Mood Factor have none).</summary>
        public static bool HasMilestones(StatType type) => type != StatType.MoodCap && type != StatType.MoodFactor;

        /// <summary>Stats that grow with experience (Health only from bones; innate never).</summary>
        public static bool GainsXp(StatType type) => !IsInnate(type);

        public static string Name(StatType type)
        {
            switch (type)
            {
                case StatType.Building: return "İnşaatçı";
                case StatType.Woodcutting: return "Odunculuk";
                case StatType.Mining: return "Madencilik";
                case StatType.Farming: return "Çiftçilik";
                case StatType.Hunting: return "Avcılık";
                case StatType.Fishing: return "Balıkçılık";
                case StatType.Baking: return "Fırıncılık";
                case StatType.Efficiency: return "Verimlilik";
                case StatType.Archery: return "Okçuluk";
                case StatType.Sword: return "Kılıçla Dövüş";
                case StatType.Spear: return "Mızrakla Dövüş";
                case StatType.Defense: return "Savunma";
                case StatType.WalkSpeed: return "Yürüme Hızı";
                case StatType.Healing: return "Şifa";
                case StatType.MusicMastery: return "Müzik Ustalığı";
                case StatType.Health: return "Can";
                case StatType.Hunger: return "Açlık";
                case StatType.MoodCap: return "Ruh Hali Tavanı";
                case StatType.MoodFactor: return "Ruh Hali Etkeni";
                default: return type.ToString();
            }
        }

        public static string GroupName(StatGroup group)
        {
            switch (group)
            {
                case StatGroup.Work: return "Çalışma";
                case StatGroup.War: return "Savaş";
                case StatGroup.Body: return "Beden";
                case StatGroup.Class: return "Sınıf";
                case StatGroup.Hard: return "Zor Gelişen";
                default: return "Doğuştan";
            }
        }

        public static bool IsKnown(StatType type) => Array.IndexOf(All, type) >= 0;
    }

    /// <summary>One stat of one character: level, experience, school trainings, fixed rolled values, cap.</summary>
    [Serializable]
    public class StatProgress
    {
        public StatType type;
        [Range(0, StatBlock.MaxLevel)] public int level;
        [Tooltip("Experience collected towards the next level.")]
        public float xp;
        [Tooltip("Completed school trainings of this stat (0-4; each +0.20 XP multiplier for good).")]
        public int trainings;
        [Tooltip("Game hours of the running school training.")]
        public float trainingHours;
        [Tooltip("The cost of the running training was paid.")]
        public bool trainingPaid;
        [Tooltip("Value rolled once for this level (hit power, damage, healing wave...). Re-rolled when the level changes.")]
        public int rolled;
        [Tooltip("Second rolled value (Sacrifice cost of priests).")]
        public int rolled2;
        [Tooltip("Level the rolled values belong to (-1 = not rolled yet).")]
        public int rolledLevel = -1;
        [Tooltip("Highest level this stat can reach (Wound of Transformation lowers it).")]
        [Range(0, StatBlock.MaxLevel)] public int cap = StatBlock.MaxLevel;

        public StatProgress() { }

        public StatProgress(StatType type, int level)
        {
            this.type = type;
            this.level = level;
        }

        public StatProgress Clone() => (StatProgress)MemberwiseClone();
    }

    /// <summary>
    /// The stats of one character. Stats go from 0 to 20 (cap); improvable stats grow with experience; milestones
    /// open at 5 / 10 / 15 / 20. Temporary bonuses (tower +5 Archery, Spear Wall...) count for the level effects and
    /// open milestones while they last; the soldier armor is separate (AC and damage reduction only). A stat at 0
    /// gets no bonus at all. Every value that is rolled for a level is rolled once and kept until the level changes.
    /// </summary>
    [Serializable]
    public class StatBlock
    {
        public const int MaxLevel = 20;
        public const int MilestoneInterval = 5;

        [SerializeField] List<StatProgress> values = new List<StatProgress>();

        readonly Dictionary<StatType, int> bonuses = new Dictionary<StatType, int>();

        /// <summary>Rolls the fixed values of a stat level (set by the villager: dice from the stat settings).</summary>
        [NonSerialized] public Action<StatProgress> Roller;

        /// <summary>(stat, old level, new level) of the real level.</summary>
        public event Action<StatType, int, int> Changed;
        /// <summary>(stat, old level, new level) when experience raised the level.</summary>
        public event Action<StatType, int, int> LevelGained;
        /// <summary>(stat, experience added after the multiplier).</summary>
        public event Action<StatType, float> XpGained;

        public IReadOnlyList<StatProgress> All => values;

        StatProgress Find(StatType type)
        {
            for (int i = 0; i < values.Count; i++)
                if (values[i].type == type) return values[i];
            return null;
        }

        StatProgress Entry(StatType type)
        {
            var e = Find(type);
            if (e == null)
            {
                e = new StatProgress(type, 0);
                values.Add(e);
            }
            return e;
        }

        /// <summary>The progress record of a stat (created at level 0 if missing).</summary>
        public StatProgress Progress(StatType type) => Entry(type);

        /// <summary>Real level (milestones, experience, school).</summary>
        public int Base(StatType type)
        {
            var e = Find(type);
            return e != null ? e.level : 0;
        }

        public int Cap(StatType type)
        {
            var e = Find(type);
            return e != null ? e.cap : MaxLevel;
        }

        /// <summary>Level used by the level effects: the real level plus temporary bonuses (0 stays 0).</summary>
        public int Get(StatType type)
        {
            int level = Base(type);
            if (level <= 0) return 0;
            return bonuses.TryGetValue(type, out int b) ? Mathf.Clamp(level + b, 1, MaxLevel) : level;
        }

        public int Bonus(StatType type) => bonuses.TryGetValue(type, out int b) ? b : 0;

        /// <summary>Sets a temporary bonus (0 removes it).</summary>
        public void SetBonus(StatType type, int amount)
        {
            if (amount == 0) bonuses.Remove(type);
            else bonuses[type] = amount;
        }

        /// <summary>Sets the real level (experience starts from 0 again; the cap holds).</summary>
        public void Set(StatType type, int level)
        {
            var e = Entry(type);
            level = Mathf.Clamp(level, 0, Mathf.Min(MaxLevel, e.cap));
            if (StatInfo.NeverZero(type)) level = Mathf.Max(1, level);
            int old = e.level;
            e.level = level;
            if (old != level)
            {
                e.xp = 0f;
                Roll(e);
                Changed?.Invoke(type, old, level);
            }
            else if (e.rolledLevel != level) Roll(e);
        }

        public void Add(StatType type, int amount) => Set(type, Base(type) + amount);

        /// <summary>Lowers the cap of a stat (Wound of Transformation); a level above it is clipped.</summary>
        public void SetCap(StatType type, int cap)
        {
            var e = Entry(type);
            e.cap = Mathf.Clamp(cap, 0, MaxLevel);
            if (e.level > e.cap) Set(type, e.cap);
        }

        void Roll(StatProgress e)
        {
            e.rolledLevel = e.level;
            Roller?.Invoke(e);
        }

        /// <summary>Makes sure every stat has its rolled values for its current level (loading, new villager).</summary>
        public void EnsureRolled()
        {
            foreach (var e in values)
                if (e != null && e.rolledLevel != e.level) Roll(e);
        }

        public int Rolled(StatType type)
        {
            var e = Find(type);
            if (e == null) return 0;
            if (e.rolledLevel != e.level) Roll(e);
            return e.rolled;
        }

        public int Rolled2(StatType type)
        {
            var e = Find(type);
            if (e == null) return 0;
            if (e.rolledLevel != e.level) Roll(e);
            return e.rolled2;
        }

        /// <summary>Can the character do this at all (0 = never)?</summary>
        public bool CanDo(StatType type) => Base(type) > 0;

        /// <summary>
        /// The milestone of this level (5, 10, 15, 20) is open: the level with temporary bonuses reaches it, the stat
        /// is not 0 and the cap of the stat is not below it (a capped stat never opens the milestones above its cap).
        /// </summary>
        public bool Has(StatType type, int milestoneLevel)
        {
            if (!StatInfo.HasMilestones(type)) return false;
            var e = Find(type);
            if (e == null || e.level <= 0 || e.cap < milestoneLevel) return false;
            return Get(type) >= milestoneLevel;
        }

        public float Xp(StatType type)
        {
            var e = Find(type);
            return e != null ? e.xp : 0f;
        }

        public int Trainings(StatType type)
        {
            var e = Find(type);
            return e != null ? e.trainings : 0;
        }

        /// <summary>
        /// Adds experience (already multiplied by the caller). Stats at 0, innate stats and stats at their cap learn
        /// nothing. Returns the number of levels gained.
        /// </summary>
        public int AddXp(StatType type, float amount, Func<int, float> xpToNext)
        {
            if (amount <= 0f || !StatInfo.GainsXp(type)) return 0;
            var e = Find(type);
            if (e == null || e.level <= 0) return 0;
            int top = Mathf.Min(MaxLevel, e.cap);
            if (e.level >= top) return 0;
            e.xp += amount;
            XpGained?.Invoke(type, amount);
            int gained = 0;
            while (e.level < top)
            {
                float need = Mathf.Max(1f, xpToNext(e.level));
                if (e.xp < need) break;
                e.xp -= need;
                int old = e.level;
                e.level++;
                gained++;
                Roll(e);
                Changed?.Invoke(type, old, e.level);
                LevelGained?.Invoke(type, old, e.level);
            }
            if (e.level >= top) e.xp = 0f;
            return gained;
        }

        /// <summary>Replaces everything (loading a save). Saved rolled values are kept, never rolled again.</summary>
        public void Load(IEnumerable<StatProgress> saved)
        {
            values.Clear();
            if (saved == null) return;
            foreach (var s in saved)
                if (s != null && StatInfo.IsKnown(s.type) && Find(s.type) == null) values.Add(s.Clone());
        }

        /// <summary>A copy of every stat record (saving).</summary>
        public List<StatProgress> Snapshot()
        {
            var list = new List<StatProgress>();
            foreach (var v in values) if (v != null && StatInfo.IsKnown(v.type)) list.Add(v.Clone());
            return list;
        }

        /// <summary>Removes stats that no longer exist and adds the missing ones at their minimum.</summary>
        public void Clean()
        {
            values.RemoveAll(v => v == null || !StatInfo.IsKnown(v.type));
            foreach (var s in StatInfo.All)
            {
                var e = Entry(s);
                if (StatInfo.NeverZero(s) && e.level < 1) e.level = 1;
            }
        }

        /// <summary>Sum of the improvable stats (Forest Piper: below 40 a villager becomes the Flute's Captive).</summary>
        public int ImprovableSum
        {
            get
            {
                int sum = 0;
                foreach (var s in StatInfo.Improvable) sum += Base(s);
                return sum;
            }
        }
    }
}
