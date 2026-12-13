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
        WhiteWinter,
    }

    public enum DayPhase
    {
        Dawn,
        Day,
        Dusk,
        Night,
    }

    /// <summary>Hours of the day phases of one season (Zaman: day/night table).</summary>
    [Serializable]
    public class DayPhaseTable
    {
        [Range(0f, 24f)] public float dawnStart = 5f;
        [Range(0f, 24f)] public float dayStart = 6f;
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

        public DayPhase PhaseAt(float hour)
        {
            if (hour >= nightStart || hour < dawnStart) return DayPhase.Night;
            if (hour < dayStart) return DayPhase.Dawn;
            if (hour < duskStart) return DayPhase.Day;
            return DayPhase.Dusk;
        }

        public float NightHours => 24f - nightStart + dawnStart;
    }

    /// <summary>Cold gain per game hour outdoors in one season kind (Winter / White Winter).</summary>
    [Serializable]
    public class ColdRates
    {
        public float openDawnDay = 6f;
        public float openDusk = 8f;
        public float openNight = 10f;
        [Tooltip("Share of max HP lost per hour outdoors at dusk / at night (White Winter), no save.")]
        [Range(0f, 1f)] public float duskHealthLoss = 0f;
        [Range(0f, 1f)] public float nightHealthLoss = 0f;
        [Tooltip("Extra cold per hour outdoors on a snowy day.")]
        public float snowyDayExtra = 2f;
        public float indoorsNoFire = -15f;
        public float nextToHeat = -20f;
        public float warmHouse = -30f;
        [Tooltip("Share of max HP lost per hour while Freezing (cold 85+).")]
        [Range(0f, 1f)] public float freezingHealthLoss = 0.03f;
    }

    /// <summary>
    /// Every number of the Zaman document (clock, calendar, seasons, weather, cold, heat, fire and drought, spoilage,
    /// crops, building wear, White Winter, creature seasons, event calendar) plus migration. One asset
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
        [Tooltip("Hour the daily weather roll happens.")]
        [Range(0, 23)] public int weatherHour = 5;

        [Header("Day and night (hours: dawn, day, dusk, night start)")]
        public DayPhaseTable autumnPhases = new DayPhaseTable(4f, 5f, 19f, 21f);
        public DayPhaseTable winterPhases = new DayPhaseTable(7f, 8f, 16f, 17f);
        public DayPhaseTable springPhases = new DayPhaseTable(5f, 6f, 18f, 19f);
        public DayPhaseTable summerPhases = new DayPhaseTable(4.5f, 5f, 20f, 20.5f);
        public DayPhaseTable whiteWinterPhases = new DayPhaseTable(8f, 9f, 15f, 16f);
        [Tooltip("Cells around a light source that count as 'under light'.")]
        public float lightRadius = 3f;
        [Tooltip("Open-air work in the dark (not under light).")]
        [Range(0.1f, 1f)] public float darkWorkMultiplier = 0.8f;
        [Tooltip("Night Weight: mood per night hour = (base + proximity * peak) * N; proximity 1 at the middle of the night.")]
        public float nightWeightBase = 0.1f;
        public float nightWeightPeak = 0.4f;
        [Range(0f, 1f)] public float nightWeightUnderLight = 0.5f;

        [Header("Precipitation (daily d20 at the weather hour)")]
        [Tooltip("Rain if d20 <= value (Autumn 25%).")]
        [Range(0, 20)] public int autumnRainMax = 5;
        [Tooltip("Snow if d20 <= value (Winter 30%).")]
        [Range(0, 20)] public int winterSnowMax = 6;
        [Range(0, 20)] public int springRainMax = 12;
        [Tooltip("Snowstorm if d20 <= value (White Winter 70%).")]
        [Range(0, 20)] public int whiteWinterStormMax = 14;
        [Tooltip("Summer: short rains rolled at the season start (1d3-1 = 0..2).")]
        public DiceSpec summerRainCount = new DiceSpec(1, 3, -1);
        public DiceSpec rainHours = new DiceSpec(1, 6, 6);
        public DiceSpec summerRainHours = new DiceSpec(1, 4, 2);
        [Tooltip("Rainy day: open walk / open work multipliers, passive mood of the whole village.")]
        [Range(0.1f, 1f)] public float rainWalk = 0.85f;
        [Range(0.1f, 1f)] public float rainWork = 0.9f;
        public float rainMoodPassive = -2f;
        [Tooltip("Snowy winter day: open walk multiplier.")]
        [Range(0.1f, 1f)] public float snowWalk = 0.9f;
        [Tooltip("Rain weariness: from this consecutive rainy day on, every rainy day adds the step (max total).")]
        public int rainWearinessFromDay = 3;
        public float rainWearinessStep = -1f;
        public float rainWearinessMax = -6f;
        [Tooltip("Wet / Frost passes after this many game hours indoors or next to a fire.")]
        public float wetDryHours = 2f;
        [Tooltip("Cold gain multiplier while wet / frosty.")]
        public float wetColdMultiplier = 1.5f;

        [Header("Cold (Üşüme 0-100; Winter and White Winter, else falls)")]
        public ColdRates winterCold = new ColdRates();
        public ColdRates whiteWinterCold = new ColdRates
        {
            openDawnDay = 12f, openDusk = 25f, openNight = 60f, duskHealthLoss = 0.05f, nightHealthLoss = 0.75f, snowyDayExtra = 0f,
            indoorsNoFire = -10f, nextToHeat = -15f, warmHouse = -25f, freezingHealthLoss = 0.06f,
        };
        [Tooltip("Cold / heat change per hour in the other seasons.")]
        public float offSeasonFall = -20f;
        public float shiveringAt = 50f;
        [Range(0.1f, 1f)] public float shiveringWork = 0.85f;
        public float freezingAt = 85f;
        public float iceColdAt = 100f;
        public float iceColdHealthMultiplier = 2f;
        [Range(0.1f, 1f)] public float iceColdSpeed = 0.5f;
        [Tooltip("Each Defense point lowers cold / heat / wet build-up by this share.")]
        [Range(0f, 0.05f)] public float defenseWeatherReduction = 0.015f;
        [Tooltip("Under a Night Lantern's light the cold gain is multiplied by this.")]
        [Range(0f, 1f)] public float lanternColdMultiplier = 0.5f;

        [Header("Heat (Bunaltı 0-100; Summer only)")]
        [Range(0, 23)] public int heatPeakStart = 11;
        [Range(0, 24)] public int heatPeakEnd = 16;
        public float heatPeakOpen = 12f;
        public float heatDayOpen = 5f;
        public float heatShade = -15f;
        public float heatWet = -15f;
        public float heatInWater = -60f;
        public float heatNight = -20f;
        public float swelteringAt = 50f;
        [Range(0.1f, 1f)] public float swelteringWork = 0.9f;
        public float heatStrokeAt = 100f;
        [Range(0.1f, 1f)] public float heatStrokeSpeed = 0.7f;
        public float heatStrokeMoodPerHour = -2f;

        [Header("Heat sources")]
        [Tooltip("House hearth: wood per night in Winter / White Winter.")]
        public int hearthWoodWinter = 2;
        public int hearthWoodWhiteWinter = 4;
        [Tooltip("Campfire: wood to build, game hours per wood, heat radius (cells); rain/snow burns fuel this much faster.")]
        public int campfireBuildWood = 3;
        public float campfireHoursPerWood = 4f;
        public float campfireRadius = 3f;
        public float wetFuelMultiplier = 2f;
        [Tooltip("Torch pole: wood to build, hours per wood, heat radius, light radius.")]
        public int torchPoleBuildWood = 1;
        public float torchPoleHoursPerWood = 8f;
        public float torchPoleHeatRadius = 1f;
        public float torchPoleLightRadius = 3f;
        [Tooltip("Fire carrier: wood for the torch, warmth radius, hours one torch lasts.")]
        public int fireCarrierWood = 1;
        public float fireCarrierRadius = 2f;
        public float fireCarrierHours = 6f;
        [Tooltip("Wood a house hearth / campfire / torch pole can hold.")]
        public int hearthFuelCapacity = 8;
        public int campfireFuelCapacity = 4;
        public int torchPoleFuelCapacity = 2;
        [Tooltip("Haulers refill a hearth below this much wood (Autumn on: before the cold).")]
        public int hearthRefillBelow = 3;
        [Tooltip("Heat radius of a burning house hearth around the house (cells; inside is always warm).")]
        public float hearthOutsideRadius = 1f;
        [Tooltip("Bakery: heat inside and this many cells around while it runs.")]
        public float bakeryHeatRadius = 1f;
        [Tooltip("A burning tree / building warms this many cells.")]
        public float burningHeatRadius = 2f;

        [Header("Summer fires and drought")]
        [Range(0, 23)] public int ignitionStartHour = 11;
        [Range(0, 24)] public int ignitionEndHour = 17;
        [Tooltip("Ignition attempts only in explored land within this many cells of a villager.")]
        public float ignitionRadius = 30f;
        [Tooltip("Flammable objects tried every ignition hour.")]
        public int ignitionTries = 3;
        [Tooltip("An object smoulders if d20 >= threshold - drought (never lower than the minimum).")]
        public int ignitionThreshold = 23;
        public int ignitionMinimum = 17;
        [Tooltip("Game hours an object smoulders before it bursts into flames.")]
        public float smolderHours = 1f;
        [Tooltip("Game minutes between two spread rolls of a burning object.")]
        public float spreadIntervalMinutes = 10f;
        [Tooltip("d20 needed to spread to a neighbouring flammable: Summer / Autumn+Spring / Winter.")]
        public int spreadSummer = 8;
        public int spreadMild = 11;
        public int spreadWinter = 14;
        [Tooltip("Drought from which saplings, bushes and fields wither.")]
        public int witherDrought = 5;
        [Tooltip("Share of max HP a burning object loses every spread interval (buildings, trees).")]
        [Range(0.01f, 1f)] public float burnDamageShare = 0.05f;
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
        [Tooltip("Freshness lost per day: Autumn/Spring, Winter, Summer, White Winter.")]
        public float spoilMild = 1f;
        public float spoilWinter = 0.5f;
        public float spoilSummer = 1.25f;
        public float spoilWhiteWinter = 0.25f;
        [Tooltip("Rotten food fills this share of its satiety (only Iron Stomach eats it).")]
        [Range(0f, 1f)] public float rottenSatietyShare = 0.5f;

        [Header("Crops and gatherables")]
        [Tooltip("Game hours a base crop needs to ripen (before stat and season).")]
        public float cropGrowthHours = 48f;
        [Tooltip("Tilling work points of a field (Farming hits fill it).")]
        public int fieldTillPoints = 40;
        [Tooltip("Products of a ripe field (average; the fraction by chance).")]
        public float fieldProducts = 10f;
        [Tooltip("A crop planted by a farmer below Farming 10 must be watered every this many hours (Summer: the second value).")]
        public float waterEveryHours = 48f;
        public float waterEveryHoursSummer = 24f;
        public float growthAutumn = 1f;
        public float growthWinter = 0f;
        public float growthSpring = 1.5f;
        public float growthSummer = 1.1f;
        [Tooltip("Abundant Ear (Farming 15) fields in Winter.")]
        public float growthWinterAbundant = 0.5f;
        [Tooltip("Wild vegetables / fruit bushes: days to grow back after picking, and season multipliers.")]
        public float gatherRegrowDays = 3f;
        public float regrowSpring = 1.33f;
        public float regrowWinter = 0f;
        [Tooltip("Chance of one seed when a wild vegetable is gathered.")]
        [Range(0f, 1f)] public float wildSeedChance = 0.2f;
        [Tooltip("Harvest Calendar (Farming 5): chance a harvest gives the seed back.")]
        [Range(0f, 1f)] public float seedRecoveryChance = 0.1f;
        [Tooltip("Products of one fruit bush / wild vegetable when picked.")]
        public DiceSpec gatherProducts = new DiceSpec(1, 2, 1);

        [Tooltip("Planting needs this many seeds; sowing / tilling / harvesting work points of a field.")]
        public int seedsPerField = 1;
        public int fieldHarvestPoints = 30;
        [Tooltip("Mother Earth fertile soil: growth bonus.")]
        public float fertileBonus = 0.2f;
        [Tooltip("Soil Feeder: a field he harvested grows this much faster next time.")]
        public float soilFeederBonus = 0.25f;
        [Tooltip("Days a watered bush / field stays safe from withering.")]
        public float wateredDays = 1f;
        [Header("Building wear (share of max HP at 00:00)")]
        [Range(0f, 0.2f)] public float wearRainyDay = 0.01f;
        [Range(0f, 0.2f)] public float wearSnowyDay = 0.005f;
        [Range(0f, 0.2f)] public float wearWhiteWinterDay = 0.03f;

        [Header("White Winter")]
        [Tooltip("Rolled at 23:00 of the last winter day: d20 <= value (10%). Never in year 1, never two years in a row.")]
        [Range(0, 20)] public int whiteWinterMax = 2;
        [Tooltip("Each tree: d20 <= value per day loses half its health (0 = stump).")]
        [Range(0, 20)] public int whiteWinterTreeMax = 2;
        [Tooltip("Open walk & work multipliers in Winter (dawn, day, dusk, night).")]
        public Vector4 winterSlowness = new Vector4(0.95f, 1f, 0.9f, 0.85f);
        [Tooltip("Open walk & work multipliers in White Winter (dawn, day, dusk, night); replaces the darkness penalty.")]
        public Vector4 whiteWinterSlowness = new Vector4(0.8f, 0.9f, 0.7f, 0.6f);

        [Header("Event calendar (first arrival / repeat)")]
        public DiceSpec smilingKnightFirst = new DiceSpec(3, 10, 5);
        public DiceSpec smilingKnightRepeat = new DiceSpec(2, 6, 12);
        public DiceSpec merchantFirst = new DiceSpec(2, 4, 3);
        public DiceSpec merchantRepeat = new DiceSpec(2, 4, 3);
        public DiceSpec redMerchantFirst = new DiceSpec(2, 6, 8);
        public DiceSpec redMerchantRepeat = new DiceSpec(2, 6, 6);
        public DiceSpec roadsideTrustFirst = new DiceSpec(6, 8, 8);
        public DiceSpec roadsideTrustRepeat = new DiceSpec(3, 10, 11);
        [Tooltip("The Oldest Tale: from this day every morning d20 = 20 brings it (once per world).")]
        public int oldestTaleFromDay = 21;
        [Tooltip("Night Lantern essence grows back this many days after picking.")]
        public DiceSpec lanternRegrow = new DiceSpec(2, 6, 3);
        [Tooltip("Sheep's Pleas: one winter night out of 1d10 (rolled every winter / White Winter).")]
        public DiceSpec sheepPleasNight = new DiceSpec(1, 10, 0);

        [Header("Migration (my rule: occasional newcomers)")]
        [Tooltip("Days between two migration checks.")]
        public DiceSpec migrationEvery = new DiceSpec(2, 6, 4);
        [Tooltip("Migrants come only if the village mood average is at least this share of the caps and a bed is free.")]
        [Range(0f, 1f)] public float migrationMinMood = 0.5f;
        public DiceSpec migrants = new DiceSpec(1, 2, 0);
        [Tooltip("No migrants while a goblin raid is going on or in White Winter.")]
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

        public DayPhaseTable PhasesOf(Season season)
        {
            switch (season)
            {
                case Season.Autumn: return autumnPhases;
                case Season.Winter: return winterPhases;
                case Season.Spring: return springPhases;
                case Season.Summer: return summerPhases;
                default: return whiteWinterPhases;
            }
        }

        public float SpoilPerDay(Season season)
        {
            switch (season)
            {
                case Season.Winter: return spoilWinter;
                case Season.Summer: return spoilSummer;
                case Season.WhiteWinter: return spoilWhiteWinter;
                default: return spoilMild;
            }
        }

        public float CropGrowth(Season season, bool abundantEar)
        {
            switch (season)
            {
                case Season.Autumn: return growthAutumn;
                case Season.Winter: return abundantEar ? growthWinterAbundant : growthWinter;
                case Season.Spring: return growthSpring;
                case Season.Summer: return growthSummer;
                default: return 0f;
            }
        }

        public float Regrowth(Season season)
        {
            switch (season)
            {
                case Season.Spring: return regrowSpring;
                case Season.Winter:
                case Season.WhiteWinter: return regrowWinter;
                default: return 1f;
            }
        }

        public int SpreadThreshold(Season season)
        {
            switch (season)
            {
                case Season.Summer: return spreadSummer;
                case Season.Winter:
                case Season.WhiteWinter: return spreadWinter;
                default: return spreadMild;
            }
        }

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
