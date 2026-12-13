using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>Class of a villager (numbers fixed for the save files).</summary>
    public enum VillagerRole
    {
        Villager = 0,
        Archer = 1,
        Warrior = 2,
        Priest = 3,
        Lancer = 5,
        /// <summary>Ozan: plays the small harp, does no other work.</summary>
        Bard = 6,
    }

    public static class VillagerRoles
    {
        public static bool IsSoldier(VillagerRole role) => role == VillagerRole.Warrior || role == VillagerRole.Lancer || role == VillagerRole.Archer;

        public static bool IsWorker(VillagerRole role) => role == VillagerRole.Villager;

        public static KingOfNothing.World.Objects.InteractionTool WeaponFor(VillagerRole role)
        {
            switch (role)
            {
                case VillagerRole.Warrior: return KingOfNothing.World.Objects.InteractionTool.Sword;
                case VillagerRole.Lancer: return KingOfNothing.World.Objects.InteractionTool.Spear;
                case VillagerRole.Archer: return KingOfNothing.World.Objects.InteractionTool.Bow;
                case VillagerRole.Priest: return KingOfNothing.World.Objects.InteractionTool.Heal;
                default: return KingOfNothing.World.Objects.InteractionTool.Auto;
            }
        }

        public static StatType? WeaponStat(VillagerRole role)
        {
            switch (role)
            {
                case VillagerRole.Warrior: return StatType.Sword;
                case VillagerRole.Lancer: return StatType.Spear;
                case VillagerRole.Archer: return StatType.Archery;
                default: return null;
            }
        }

        public static string Name(VillagerRole role)
        {
            switch (role)
            {
                case VillagerRole.Archer: return "Okçu";
                case VillagerRole.Warrior: return "Kılıç Askeri";
                case VillagerRole.Lancer: return "Mızrak Askeri";
                case VillagerRole.Priest: return "Rahip";
                case VillagerRole.Bard: return "Ozan";
                default: return "Köylü";
            }
        }
    }

    /// <summary>Who the character belongs to and what kind of member of the kingdom it is.</summary>
    public enum VillagerOrigin
    {
        /// <summary>A free villager of the kingdom.</summary>
        Free,
        /// <summary>Bought from the Red Merchant (Bondage until freed).</summary>
        Slave,
        /// <summary>A member of a stray warrior community that joined (shared loyalty).</summary>
        StrayWarrior,
        /// <summary>A hired mercenary (fights and patrols only, contract days).</summary>
        Mercenary,
    }

    [Serializable]
    public class VillagerIdentity
    {
        public string displayName = "Köylü";
        [Min(0)] public int age = 20;
        [Tooltip("Body height (everyone 1).")]
        public float height = 1f;
    }

    [Serializable]
    public class NeedValue
    {
        [Min(1f)] public float max = 100f;
        public float current = 100f;

        public float Normalized => max > 0f ? current / max : 0f;
        public bool IsEmpty => current <= 0f;

        public event Action<NeedValue> ValueChanged;

        public NeedValue() { }

        public NeedValue(float max)
        {
            this.max = max;
            current = max;
        }

        public void Change(float amount)
        {
            float old = current;
            current = Mathf.Clamp(current + amount, 0f, max);
            if (!Mathf.Approximately(old, current)) ValueChanged?.Invoke(this);
        }

        public void Set(float value) => Change(value - current);
    }

    /// <summary>Health (no natural regeneration) and satiety (0 - 100).</summary>
    [Serializable]
    public class VillagerNeeds
    {
        public NeedValue Health = new NeedValue(50f);
        [Tooltip("Satiety: 100 = full, 0 = starving.")]
        public NeedValue Satiety = new NeedValue(100f);
    }

    /// <summary>One small item in the two-slot inventory (seed, gold, scroll, bone, skull, inscription, nectar...).</summary>
    [Serializable]
    public class InventoryItem
    {
        [Tooltip("Asset name of the item (SpawnableDefinition) or a special id: scroll, inscription, nectar, water.")]
        public string id;
        [Tooltip("Scroll number (scrolls and Ancient Inscriptions).")]
        public int scroll;
        [Tooltip("Nectar kind (Night Lantern essence) or other small detail.")]
        public int kind;
        [Tooltip("Game hour it was taken (Night Lantern essence wilts in 12 hours).")]
        public float takenAt;
        [Tooltip("How many of it lie in this slot (a stack of the same item, at most Villager.StackMax).")]
        public int count = 1;

        public int Count => Mathf.Max(1, count);
        /// <summary>A plain item definition (wood, bread, coin, bone...) that can be stacked.</summary>
        public bool Stackable => !string.IsNullOrEmpty(id) && id != ItemIds.Scroll && id != ItemIds.Inscription && id != ItemIds.Nectar && id != ItemIds.WaterBucket;

        public InventoryItem Clone() => (InventoryItem)MemberwiseClone();
    }

    [Serializable]
    public class WorkPriority
    {
        public StatType stat;
        [Range(0, 5)] public int priority = 3;
    }

    /// <summary>Work types of the work window (priority 1 = first, 0 = never).</summary>
    public static class WorkTypes
    {
        public static readonly StatType[] All =
        {
            StatType.Building, StatType.Woodcutting, StatType.Mining, StatType.Farming, StatType.Hunting,
            StatType.Fishing, StatType.Baking, StatType.Efficiency, StatType.Healing,
        };

        public static string Describe(StatType stat)
        {
            switch (stat)
            {
                case StatType.Building: return "Malzemesi gelen şablonları inşa eder, hasarlı binaları ve enkazları onarır.";
                case StatType.Woodcutting: return "İşaretli ağaçları ve kütükleri keser.";
                case StatType.Mining: return "İşaretli taşları kırar, altın madeninde cevher çıkarır, kemik kırar.";
                case StatType.Farming: return "Tarla eker, sular, hasat eder; yabani sebze ve meyve toplar.";
                case StatType.Hunting: return "Avlanmak için işaretlenen koyunları avlar.";
                case StatType.Fishing: return "Kıyıdan ya da köprüden balık tutar.";
                case StatType.Baking: return "Fırında ekmek yapar, et ve balık pişirir, altın cevherini paraya çevirir.";
                case StatType.Efficiency: return "Taşır: şablonlara malzeme, yerdeki yığınları depoya, evlere yakacak.";
                case StatType.Healing: return "Rahipler yaralıları iyileştirir.";
                default: return "";
            }
        }

        public static bool CanDo(Villager v, StatType stat)
        {
            if (v == null || v.IsCaptive) return false;
            if (stat == StatType.Healing) return v.Role == VillagerRole.Priest && v.Stats.CanDo(StatType.Healing);
            if (!VillagerRoles.IsWorker(v.Role)) return false;
            // Stray warriors only fight and hunt; mercenaries never produce
            if (v.Origin == VillagerOrigin.Mercenary) return false;
            if (v.Origin == VillagerOrigin.StrayWarrior && stat != StatType.Hunting) return false;
            return v.Stats.CanDo(stat);
        }
    }

    [Serializable]
    public class JournalEntry
    {
        public int day;
        public int hour;
        public string text;
    }

    /// <summary>The school training a villager goes to (Barracks.png = Okul).</summary>
    [Serializable]
    public class TrainingAssignment
    {
        [Tooltip("Uid of the school (map object id).")]
        public int buildingUid;
        public StatType stat;
        public bool active;
        [Tooltip("Interrupted by a meal: goes straight back afterwards.")]
        public bool resumeAfterMeal;
        [Tooltip("The first work hour after coming back the villager works slowly and carefully.")]
        public float carefulUntil = -1f;

        public void Start(int uid, StatType trainedStat)
        {
            buildingUid = uid;
            stat = trainedStat;
            active = true;
            resumeAfterMeal = false;
        }

        public void Stop()
        {
            active = false;
            resumeAfterMeal = false;
        }
    }

    /// <summary>Counters and once-per-day / per-week rights of one villager (saved).</summary>
    [Serializable]
    public class VillagerMemory
    {
        [Tooltip("Scrolls this villager has read (the scroll page of his own book).")]
        public List<int> readScrolls = new List<int>();
        [Tooltip("Stats of the Ancient Inscriptions he has read (each a permanent XP multiplier bonus).")]
        public List<int> inscriptionStats = new List<int>();
        [Tooltip("Read the First Silence (XP multiplier on every improvable stat, mood cap -20).")]
        public bool firstSilence;
        [Tooltip("Hired warriors: the gold they were paid (dropped where they fall).")]
        public int carriedGold;
        [Tooltip("Stray warriors: the camp they came from.")]
        public int strayCamp = -1;
        public int homeUid;
        public bool manualHold;
        public float commandBoostUntil;
        // Health milestones and rights
        public int secondWindDay = -99;
        public int lastWordDay = -99;
        public int immortalDay = -99;
        public float invulnerableUntil;
        public float shieldAmount;
        public float shieldUntil;
        public bool inFight;
        public float lastCombatTime = -999f;
        public bool firstHitTaken;
        public bool firstStrikeDone;
        public int fullBellyDefense;
        // Meals
        public int masterMealDay = -99;
        public int masterMealsToday;
        public List<int> boostedStats = new List<int>();
        public float boostedUntil;
        public float essenceUntil;
        public int essenceKind = -1;
        public float drunkUntil;
        public float prayedUntil;
        public float purifiedUntil;
        public float hillBonusUntil;
        // Sleep
        public float sleptHours;
        public int sleepDay = -1;
        public bool sleptUnderLantern;
        public bool sleptOnHill;
        public bool sleptInPlain;
        public float deepSleepUntil;
        // Work
        public int felledDay = -99;
        public int suppliedTemplates;
        public int buildingsSupplied;
        public float lastWorkStatHour = -1f;
        public int fertileAreasMade;
        public int motherEarthDay = -99;
        public int ripenDay = -99;
        // Giant bones joined (+0.20 Health XP multiplier each, max 3)
        public int giantBones;
        public List<int> giantBoneUids = new List<int>();
        // Places
        public float screamHours;
        public bool screamCapPenalty;
        public int springRestDay = -99;
        public float springRestHours;
        public float pipedImmuneUntil;
        public bool pipeImmune;
        public float captiveSince = -1f;
        public int captiveKind;
        // Combat state
        public float stunnedUntil;
        public float stunCooldownUntil;
        public float lungeReadyAt;
        public float whirlwindReadyAt;
        public float arrowRainReadyAt;
        public float harvestBowReadyAt;
        public float rodHookReadyAt;
        public int comboTarget;
        public int comboCount;
        public bool afterBlock;
        public float equipUntil;
        [Tooltip("A bucket of water in hand (watering, putting out a fire).")]
        public bool carryingWater;
        [Tooltip("Day of a slave revolt he takes part in (no work that day).")]
        public int revoltDay = -1;
        [Tooltip("Mercenary: the contract runs until this day; the fee of a renewal.")]
        public int contractUntilDay = -1;
        public int contractFee;
        public bool renewalOffered;
        public int hungryDays;
        [Tooltip("Scroll No.21 read: 10% less cold in the White Winter.")]
        public bool yetiRead;
        [Tooltip("Scroll No.23 read: the Forest Piper's melody never captures him.")]
        public bool fluteImmune;
        [Tooltip("Scroll No.24 read: +1 in the next bargaining.")]
        public int bargainBonus;
        [NonSerialized] public float patientRodUntil;
        public int equipRole = -1;
        public int fleeCount;
        public int miracleDay = -99;
        // Slaves and loyalty
        public float bondageSince = -1f;
    }
}
