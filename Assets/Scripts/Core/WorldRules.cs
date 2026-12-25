using System;
using UnityEngine;

namespace KingOfNothing.Core
{
    public enum Season
    {
        Autumn,
        Winter,
        Spring,
        Summer,
    }

    public enum DayPhase
    {
        Dawn,
        /// <summary>Morning (Sabah): from dawn to noon.</summary>
        Day,
        Dusk,
        Night,
        /// <summary>Noon (Öğle).</summary>
        Noon,
        /// <summary>Afternoon (Öğleden sonra): from noon to dusk.</summary>
        Afternoon,
    }

    /// <summary>The hours of the parts of the day (only names on the clock; night has no effect on the game).</summary>
    /// <summary>One line of the merchants' price list: what he asks, what he pays, how many make a bundle, his stock.</summary>
    [Serializable]
    public class PriceLine
    {
        [Tooltip("Gold coins the merchant asks for one bundle.")]
        [Min(0f)] public float sell;
        [Tooltip("Gold coins the merchant pays for one bundle (0 = he does not buy it).")]
        [Min(0f)] public float buy;
        [Min(1)] public int bundle = 1;
        [Tooltip("Bundles he brings on a visit.")]
        public DiceSpec stock;

        public PriceLine(float sell, float buy, int bundle, DiceSpec stock)
        {
            this.sell = sell;
            this.buy = buy;
            this.bundle = bundle;
            this.stock = stock;
        }
    }

    /// <summary>
    /// The hours of the parts of the day for one season: dawn, morning, noon, afternoon, dusk, night (clock names;
    /// night has no effect on the game except the few night stories).
    /// </summary>
    [Serializable]
    public class DayPhaseTable
    {
        [Range(0f, 24f)] public float dawnStart = 5f;
        [Tooltip("Morning (Sabah) starts.")]
        [Range(0f, 24f)] public float dayStart = 6f;
        [Tooltip("Noon (Öğle) starts.")]
        [Range(0f, 24f)] public float noonStart = 12f;
        [Tooltip("Afternoon (Öğleden sonra) starts.")]
        [Range(0f, 24f)] public float afternoonStart = 14f;
        [Range(0f, 24f)] public float duskStart = 18f;
        [Range(0f, 24f)] public float nightStart = 19f;

        public DayPhaseTable() { }

        public DayPhaseTable(float dawn, float day, float dusk, float night)
        {
            dawnStart = dawn;
            dayStart = day;
            duskStart = dusk;
            nightStart = night;
        }

        public DayPhaseTable(float dawn, float day, float noon, float afternoon, float dusk, float night)
        {
            dawnStart = dawn;
            dayStart = day;
            noonStart = noon;
            afternoonStart = afternoon;
            duskStart = dusk;
            nightStart = night;
        }

        public DayPhase PhaseAt(float hour)
        {
            if (hour >= nightStart || hour < dawnStart) return DayPhase.Night;
            if (hour < dayStart) return DayPhase.Dawn;
            // an older table without noon hours (both 0): noon and afternoon are left out
            bool hasNoon = noonStart > dayStart && afternoonStart >= noonStart;
            if (!hasNoon) return hour < duskStart ? DayPhase.Day : DayPhase.Dusk;
            if (hour < noonStart) return DayPhase.Day;
            if (hour < afternoonStart) return DayPhase.Noon;
            if (hour < duskStart) return DayPhase.Afternoon;
            return DayPhase.Dusk;
        }

        public float NightHours => 24f - nightStart + dawnStart;

        /// <summary>Morning, noon and afternoon: the light part of the day.</summary>
        public static bool IsDaylight(DayPhase phase) => phase == DayPhase.Day || phase == DayPhase.Noon || phase == DayPhase.Afternoon;
    }

    /// <summary>
    /// The numbers of the Zaman document that remain (clock, calendar, fire, spoilage, crops, event calendar) plus
    /// migration. Seasons and the parts of the day are only names: there is no weather, cold, heat, night or season
    /// effect in the game. One asset
    /// (Assets/Data/World/WorldRules.asset); every value can be tuned in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "WorldRules", menuName = "King of Nothing/World/World Rules")]
    public class WorldRules : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/World/WorldRules.asset";

        [Header("Calendar")]
        [Tooltip("Days of Autumn, Winter, Spring, Summer (a year = their sum, 70).")]
        public int autumnDays = 20;
        public int winterDays = 15;
        public int springDays = 20;
        public int summerDays = 15;
        [Tooltip("Days of a week (weekly rights renew at 06:00 of every 7th day).")]
        [Min(1)] public int weekDays = 7;
        [Tooltip("Hour the work day starts and the daily events arrive.")]
        [Range(0, 23)] public int morningHour = 6;

        [Header("Parts of the day (hours: dawn, morning, noon, afternoon, dusk, night start; clock names only)")]
        [Tooltip("Used when a season has no table below.")]
        public DayPhaseTable dayParts = new DayPhaseTable(5f, 6f, 12f, 14f, 19f, 21f);
        [Tooltip("The hours change with the season: Autumn, Winter, Spring, Summer.")]
        public DayPhaseTable autumnDayParts = new DayPhaseTable(6f, 7f, 12f, 14f, 18f, 19.5f);
        public DayPhaseTable winterDayParts = new DayPhaseTable(7f, 8f, 12f, 13.5f, 16.5f, 18f);
        public DayPhaseTable springDayParts = new DayPhaseTable(5.5f, 6.5f, 12f, 14f, 19f, 20.5f);
        public DayPhaseTable summerDayParts = new DayPhaseTable(4.5f, 5.5f, 12f, 15f, 20f, 21.5f);

        /// <summary>The day's hours of a season.</summary>
        public DayPhaseTable DayPartsOf(Season season)
        {
            DayPhaseTable t;
            switch (season)
            {
                case Season.Autumn: t = autumnDayParts; break;
                case Season.Winter: t = winterDayParts; break;
                case Season.Spring: t = springDayParts; break;
                default: t = summerDayParts; break;
            }
            return t != null && t.nightStart > t.dawnStart ? t : dayParts;
        }

        [Header("Fire")]
        [Tooltip("Game hours an object smoulders before it bursts into flames.")]
        public float smolderHours = 1f;
        [Tooltip("Game minutes between two spread rolls of a burning object.")]
        public float spreadIntervalMinutes = 10f;
        [Tooltip("d20 needed to spread to a neighbouring flammable.")]
        public int spreadThreshold = 11;
        [Tooltip("Share of max HP a burning object loses every spread interval (buildings, trees).")]
        [Range(0.01f, 1f)] public float burnDamageShare = 0.05f;
        [Tooltip("Game hours the flames of a building last before they die out by themselves (no one pours water).")]
        [Min(0.1f)] public float buildingBurnHours = 0.75f;
        [Tooltip("Water buckets needed to put out a burning bush / tree / building (a smouldering one needs one).")]
        public int bucketsBush = 1;
        public int bucketsTree = 2;
        public int bucketsBuilding = 3;

        [Header("Food spoilage (fresh days)")]
        public float freshRawFish = 2f;
        public float freshRawMeat = 3f;
        public float freshCookedFish = 4f;
        public float freshCookedMeat = 5f;
        public float freshHarvest = 6f;
        public float freshBread = 8f;
        [Tooltip("Freshness lost per day.")]
        public float spoilPerDay = 1f;
        [Tooltip("Rotten food fills this share of its satiety (only Iron Stomach eats it).")]
        [Range(0f, 1f)] public float rottenSatietyShare = 0.5f;

        [Header("Crops and gatherables")]
        [Tooltip("Game hours a base crop needs to ripen (before the farmer's stat).")]
        public float cropGrowthHours = 48f;
        [Tooltip("Tilling work points of a field (Farming hits fill it).")]
        public int fieldTillPoints = 40;
        [Tooltip("Products of a ripe field (average; the fraction by chance).")]
        public float fieldProducts = 10f;
        [Tooltip("A crop planted by a farmer below Farming 10 must be watered every this many hours.")]
        public float waterEveryHours = 48f;
        [Tooltip("Abundant Ear (Farming 15): fields grow this much faster.")]
        public float abundantEarGrowth = 1.25f;
        [Tooltip("Wild vegetables: days to grow back after picking.")]
        public float gatherRegrowDays = 3f;
        [Tooltip("Chance of one seed when a wild vegetable is gathered.")]
        [Range(0f, 1f)] public float wildSeedChance = 0.2f;
        [Tooltip("Harvest Calendar (Farming 5): chance a harvest gives the seed back.")]
        [Range(0f, 1f)] public float seedRecoveryChance = 0.1f;
        [Tooltip("Products of one wild vegetable when picked.")]
        public DiceSpec gatherProducts = new DiceSpec(1, 2, 1);

        [Tooltip("Planting needs this many seeds; sowing / tilling / harvesting work points of a field.")]
        public int seedsPerField = 1;
        public int fieldHarvestPoints = 30;
        [Tooltip("Mother Earth fertile soil: growth bonus.")]
        public float fertileBonus = 0.2f;
        [Tooltip("Soil Feeder: a field he harvested grows this much faster next time.")]
        public float soilFeederBonus = 0.25f;
        [Header("Event calendar (first arrival / repeat)")]
        public DiceSpec smilingKnightFirst = new DiceSpec(3, 10, 5);
        public DiceSpec smilingKnightRepeat = new DiceSpec(2, 6, 12);
        public DiceSpec merchantFirst = new DiceSpec(2, 4, 3);
        public DiceSpec merchantRepeat = new DiceSpec(2, 4, 3);
        public DiceSpec redMerchantFirst = new DiceSpec(2, 6, 8);
        public DiceSpec redMerchantRepeat = new DiceSpec(2, 6, 6);
        [Tooltip("The slave merchants (many of them, unlike the one Red Merchant).")]
        public DiceSpec slaveMerchantFirst = new DiceSpec(3, 6, 6);
        public DiceSpec slaveMerchantRepeat = new DiceSpec(2, 6, 8);
        public DiceSpec roadsideTrustFirst = new DiceSpec(6, 8, 8);
        public DiceSpec roadsideTrustRepeat = new DiceSpec(3, 10, 11);
        [Tooltip("The Oldest Tale: from this day every morning d20 = 20 brings it (once per world).")]
        public int oldestTaleFromDay = 21;
        [Tooltip("Night Lantern essence grows back this many days after picking.")]
        public DiceSpec lanternRegrow = new DiceSpec(2, 6, 3);
        [Tooltip("Sheep's Pleas: one winter night out of 1d10 (rolled every winter).")]
        public DiceSpec sheepPleasNight = new DiceSpec(1, 10, 0);

        [Header("Merchants: the wandering merchant's price list (gold coins per bundle)")]
        public PriceLine bread = new PriceLine(3f, 1f, 1, new DiceSpec(2, 6, 2));
        public PriceLine rawMeat = new PriceLine(2f, 1f, 1, new DiceSpec(1, 6, 1));
        public PriceLine rawFish = new PriceLine(2f, 1f, 1, new DiceSpec(1, 6, 1));
        public PriceLine cookedMeat = new PriceLine(5f, 2f, 1, new DiceSpec(1, 4, 1));
        public PriceLine cookedFish = new PriceLine(4f, 2f, 1, new DiceSpec(1, 4, 1));
        public PriceLine vegetable = new PriceLine(3f, 1f, 5, new DiceSpec(1, 4, 1));
        public PriceLine seed = new PriceLine(4f, 2f, 5, new DiceSpec(1, 3, 0));
        [Tooltip("Unlit torches (Sönük Meşale).")]
        public PriceLine torch = new PriceLine(4f, 1f, 1, new DiceSpec(1, 4, 1));
        public PriceLine wood = new PriceLine(6f, 3f, 10, new DiceSpec(1, 4, 1));
        public PriceLine stone = new PriceLine(9f, 4f, 10, new DiceSpec(1, 4, 0));
        public PriceLine smallBone = new PriceLine(4f, 2f, 1, new DiceSpec(1, 4, 0));
        public PriceLine skull = new PriceLine(14f, 7f, 1, new DiceSpec(1, 2, -1));
        public PriceLine sheep = new PriceLine(12f, 6f, 1, new DiceSpec(1, 2, 0));
        [Tooltip("Chance (d20 at or above) that he brings sheep.")]
        public int sheepMin = 15;
        [Tooltip("The merchant's purse: what he can pay for the kingdom's goods.")]
        public DiceSpec merchantPurse = new DiceSpec(4, 100, 0);
        public DiceSpec merchantPatience = new DiceSpec(1, 4, 2);
        public DiceSpec sealedScrollPrice = new DiceSpec(4, 10, 18);
        public DiceSpec inscriptionPrice = new DiceSpec(6, 10, 40);
        public DiceSpec inscriptionBuy = new DiceSpec(3, 10, 20);
        public DiceSpec mercenaryPrice = new DiceSpec(3, 20, 30);

        [Header("Merchants: slaves")]
        [Tooltip("Slaves a slave merchant brings, and the price of each.")]
        public DiceSpec slaveCount = new DiceSpec(1, 3, 1);
        public DiceSpec slavePrice = new DiceSpec(4, 20, 40);
        [Tooltip("The Red Merchant's convoy and prices (his prices ignore the reputation).")]
        public DiceSpec redSlaveCount = new DiceSpec(1, 4, 1);
        public DiceSpec redSlavePrice = new DiceSpec(3, 20, 30);

        [Header("Migration (my rule: occasional newcomers)")]
        [Tooltip("Days between two migration checks.")]
        public DiceSpec migrationEvery = new DiceSpec(2, 6, 4);
        [Tooltip("Migrants come only if the village mood average is at least this share of the caps and a bed is free.")]
        [Range(0f, 1f)] public float migrationMinMood = 0.5f;
        public DiceSpec migrants = new DiceSpec(1, 2, 0);
        [Tooltip("No migrants while a goblin raid is going on.")]
        public bool migrationNeedsPeace = true;

        [SerializeField, HideInInspector] int dataVersion;

        static WorldRules fallback;

        public static WorldRules Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<WorldRules>();
                    fallback.name = "WorldRules (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        /// <summary>The rules of the current map (GameplaySettings.worldRules) or the defaults.</summary>
        public static WorldRules Current
        {
            get
            {
                var map = KingOfNothing.World.MapData.Instance;
                var s = map != null ? map.Gameplay.worldRules : null;
                return s != null ? s : Fallback;
            }
        }

        public int YearDays => Mathf.Max(4, autumnDays + winterDays + springDays + summerDays);

#if UNITY_EDITOR
        public int EditorDataVersion
        {
            get => dataVersion;
            set => dataVersion = value;
        }

        public static WorldRules LoadOrCreateDefault()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<WorldRules>(DefaultPath);
            if (asset != null) return asset;
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Data");
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data/World")) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "World");
            asset = CreateInstance<WorldRules>();
            UnityEditor.AssetDatabase.CreateAsset(asset, DefaultPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return asset;
        }
#endif
    }
}
