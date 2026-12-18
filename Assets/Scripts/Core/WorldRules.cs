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
        Day,
        Dusk,
        Night,
    }

    /// <summary>The hours of the parts of the day (only names on the clock; night has no effect on the game).</summary>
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

        [Header("Parts of the day (hours: dawn, day, dusk, night start; clock names only)")]
        public DayPhaseTable dayParts = new DayPhaseTable(5f, 6f, 19f, 21f);

        [Header("Fire")]
        [Tooltip("Game hours an object smoulders before it bursts into flames.")]
        public float smolderHours = 1f;
        [Tooltip("Game minutes between two spread rolls of a burning object.")]
        public float spreadIntervalMinutes = 10f;
        [Tooltip("d20 needed to spread to a neighbouring flammable.")]
        public int spreadThreshold = 11;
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
        [Tooltip("Wild vegetables / fruit bushes: days to grow back after picking.")]
        public float gatherRegrowDays = 3f;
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
        [Tooltip("Sheep's Pleas: one winter night out of 1d10 (rolled every winter).")]
        public DiceSpec sheepPleasNight = new DiceSpec(1, 10, 0);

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
