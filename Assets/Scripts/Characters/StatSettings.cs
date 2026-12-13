using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>School cost of one stat (first tier; every further tier doubles it).</summary>
    [Serializable]
    public class SchoolCost
    {
        public StatType stat;
        public int gold = 15;
        public int wood;
        public int stone;
        [Tooltip("Product of the stat (harvest, raw meat, raw fish, bread...).")]
        public int product;
    }

    /// <summary>
    /// Every number of the stat table (Stat Tablosu v5): experience curve and sources, the XP multiplier stack, the
    /// school, the roll of new villagers and aptitudes, the level effects of every stat and the milestone numbers.
    /// Asset: Assets/Data/Characters/StatSettings.asset (all values can be tuned in the Inspector).
    /// </summary>
    [CreateAssetMenu(fileName = "StatSettings", menuName = "King of Nothing/Characters/Stat Settings")]
    public class StatSettings : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Characters/StatSettings.asset";

        [Header("Experience curve: XP to next = base * (L + offset) * growth^(L-1), ones digit rounded")]
        public float xpBase = 500f;
        public float xpOffset = 3f;
        public float xpGrowth = 1.15f;

        [Header("Speed curve H(s) = base + perLevel * s (stat 10 = x1.0)")]
        public float speedBase = 0.7f;
        public float speedPerLevel = 0.03f;
        [Tooltip("Seconds of one work hit, the same for everyone (stats change the damage of a hit, not the speed).")]
        [Min(0.1f)] public float workHitSeconds = 0.9f;

        [Header("XP sources")]
        [Tooltip("Builder: XP per build point; the top builder gets this share of the building's HP when it is finished.")]
        public float buildXpPerPoint = 1f;
        [Range(0f, 1f)] public float buildFinishShare = 0.25f;
        [Tooltip("Mining: XP for every gold ore brought out of a gold mine.")]
        public float goldOreXp = 100f;
        [Tooltip("Farming: XP per watering, per harvested product.")]
        public float wateringXp = 20f;
        public float harvestXpPerProduct = 30f;
        [Tooltip("Fishing: XP per cast, per fish, per item.")]
        public float fishCastXp = 10f;
        public float fishCatchXp = 100f;
        public float fishItemXp = 150f;
        [Tooltip("Baking: XP per furnace cycle, per satiety point of produced food (x2), per gold coin.")]
        public float bakeCycleXp = 40f;
        public float bakeSatietyXp = 2f;
        public float bakeCoinXp = 60f;
        [Tooltip("Efficiency: XP per material carried; template finished: per material spent.")]
        public float carryXpPerItem = 10f;
        public float templateXpPerMaterial = 2.5f;
        [Tooltip("Defense: XP per hit taken, per point blocked, per point of cold/heat/wet prevented.")]
        public float defenseHitXp = 20f;
        public float defenseBlockXp = 1f;
        public float defenseWeatherXp = 5f;
        [Tooltip("Walk Speed: XP per cell walked.")]
        public float walkXpPerCell = 5f;
        [Tooltip("Healing: XP per HP healed; restoring someone below 25% to full.")]
        public float healXpPerPoint = 1f;
        public float healFullRestoreXp = 50f;
        [Tooltip("Music: XP per game hour played, per listening villager, per enemy put to sleep by the Lullaby.")]
        public float musicHourXp = 300f;
        public float musicListenerXp = 30f;
        public float lullabyXp = 50f;

        [Tooltip("Dummy (Kukla): swings are this much slower than in a real fight; it stands again after these game hours.")]
        public float dummyIntervalMultiplier = 1.5f;
        public float dummyRebuildHours = 1f;

        [Header("XP multiplier stack (total = (1 + permanent) * temporary, clamped)")]
        public float multiplierMin = 0.5f;
        public float multiplierMax = 3f;
        public float schoolPerTraining = 0.2f;
        public float aptitudeBonus = 0.25f;
        public float giantBoneBonus = 0.2f;
        public int giantBoneMax = 3;
        [Tooltip("A giant skull / giant bone pile teaches this many times the Health experience of a small bone of the same health.")]
        [Min(1f)] public float giantBoneXpMultiplier = 5f;
        [Tooltip("Share of that experience the other helpers of a giant bone get (the one who hit most gets it all).")]
        [Range(0f, 1f)] public float giantBoneHelperShare = 0.5f;
        public float titleBonus = 0.15f;
        public float witnessBonus = 0.05f;
        [Tooltip("Every reader of an Ancient Inscription: permanent XP multiplier bonus in its stat.")]
        public float inscriptionBonus = 0.15f;
        [Tooltip("Every reader of the First Silence: permanent XP multiplier bonus on every improvable stat, and the mood cap lost.")]
        public float firstSilenceBonus = 0.15f;
        public float firstSilenceMoodCap = 20f;
        public float hillBonus = 0.1f;
        public float hearthMeatMultiplier = 2f;
        public float hearthMeatDays = 2f;
        public int hearthMeatStats = 3;
        public float knowledgeNectarMultiplier = 1.5f;

        [Header("School (Barracks.png)")]
        [Tooltip("Days of the 1st, 2nd, 3rd and 4th (aptitude) training of a stat.")]
        public float[] trainingDays = { 5f, 10f, 15f, 15f };
        public int maxTrainings = 3;
        public int maxTrainingsAptitude = 4;
        [Tooltip("A finished training gives this share of the XP needed for the next level.")]
        [Range(0f, 1f)] public float trainingXpShare = 0.2f;
        [Tooltip("Costs of the first training; the second costs x2, the third x4, the fourth x8.")]
        public List<SchoolCost> schoolCosts = DefaultSchoolCosts();

        [Header("New villager roll (all villagers: starting, migrants, slaves, joined)")]
        [Range(0f, 1f)] public float zeroChance = 0.25f;
        public DiceSpec workRoll = new DiceSpec(1, 5, 0);
        public DiceSpec aptitudeExtra = new DiceSpec(1, 4, 0);
        public DiceSpec defenseRoll = new DiceSpec(1, 5, 0);
        public DiceSpec walkRoll = new DiceSpec(1, 6, 2);
        [Tooltip("Health and innate stats: d100 table upper bounds and the level ranges (55% 1-4, 25% 5-8, 10% 9-12, 7% 13-16, 3% 17-20).")]
        public int[] innateTableMax = { 55, 80, 90, 97, 100 };
        [Tooltip("Aptitude count by d20: up to 8 none, up to 15 one, up to 19 two, 20 three.")]
        public int[] aptitudeTableMax = { 8, 15, 19, 20 };

        [Header("Dice of the level values (rolled once per level)")]
        public int toolDieSides = 4;
        public int archeryDieSides = 6;
        public int swordDieSides = 8;
        public int spearDieSides = 6;
        public int healingDieSides = 4;

        [Header("Builder")]
        [Tooltip("Building wear x (1 - value * builder level).")]
        public float wearReductionPerLevel = 0.02f;
        [Tooltip("Sturdy Foundation (5): building HP +value% x stat at completion.")]
        public float foundationPerLevel = 0.02f;
        [Tooltip("Master Hand (10): building hits x value stronger; crit chance (crit counts double).")]
        public float masterHandSpeed = 1.5f;
        [Range(0f, 1f)] public float masterHandCrit = 0.2f;
        [Tooltip("Foreman (15): crit chance; other builders on the site +25%; a wreck repair restores this share of HP per hit.")]
        [Range(0f, 1f)] public float foremanCrit = 0.35f;
        public float foremanSiteBonus = 0.25f;
        [Range(0f, 1f)] public float foremanWreckShare = 0.1f;
        [Tooltip("War Hammer (20): damage x vs buildings; stun seconds / cooldown; destroy salvage share.")]
        public float warHammerStructureMultiplier = 2f;
        public float stunSeconds = 1.5f;
        public float stunCooldown = 10f;
        [Range(0f, 1f)] public float salvageShare = 0.5f;
        [Range(0f, 1f)] public float salvageShareMilestone = 0.7f;

        [Header("Woodcutting")]
        [Tooltip("Wood Pile (5): chance of +1 wood; carry bonus.")]
        [Range(0f, 1f)] public float woodPileChance = 0.3f;
        public int carryBonus5 = 5;
        [Tooltip("Sprout chance of a stump at 10 / 15 / 20; days to grow back (Forest Guardian twice as fast).")]
        [Range(0f, 1f)] public float sprout10 = 0.4f;
        [Range(0f, 1f)] public float sprout15 = 0.6f;
        [Range(0f, 1f)] public float sprout20 = 0.8f;
        public float sproutDays = 2f;
        [Tooltip("Falling Giant (15): the falling tree hits trees within this many cells.")]
        public float fallingGiantRadius = 2f;
        [Tooltip("Forest Guardian (20): first cut extra wood; bleed per hour and hours.")]
        [Range(0f, 2f)] public float guardianFirstCutBonus = 0.5f;
        public int bleedPerHour = 6;
        public int bleedHours = 5;
        [Tooltip("Resource yield per hit bonus cap (+100%).")]
        public float yieldCap = 1f;

        [Header("Mining")]
        [Tooltip("Extra resource chance per level.")]
        public float extraResourcePerLevel = 0.025f;
        [Tooltip("Game minutes for one gold ore at H = 1 (30 / H(s)).")]
        public float goldOreMinutes = 30f;
        [Tooltip("Vein Eye (5): scrap share of a wreck; vein chance; deep mine d100 (bone, skull, scroll) bounds.")]
        [Range(0f, 1f)] public float scrapShare = 0.25f;
        [Range(0f, 1f)] public float veinChance = 0.1f;
        public int deepBoneMax = 8;
        public int deepSkullMax = 11;
        public int deepScrollMax = 12;
        [Tooltip("Mine Chief (10): mine capacity, other miners bonus.")]
        public int mineChiefCapacity = 3;
        public float mineChiefBonus = 0.15f;
        [Tooltip("Reserve Keeper (15): share of ore that does not lower the reserve; stone carry bonus; collapse damage cut.")]
        [Range(0f, 1f)] public float reserveKeeperShare = 0.25f;
        public int stoneCarry15 = 5;
        [Tooltip("Pickaxe Blow (20): Defense lost per hit (max), hours; building damage +1% per hit (max).")]
        public int armorBreakMax = 10;
        public float armorBreakHours = 1f;
        public float pickaxeBuildingPerHit = 0.01f;
        public float pickaxeBuildingMax = 0.1f;

        [Header("Farming")]
        [Tooltip("Growth multiplier x(base + perLevel * s); harvest bonus per level.")]
        public float growthBase = 0.85f;
        public float growthPerLevel = 0.015f;
        public float harvestPerLevel = 0.015f;
        [Tooltip("Soil Feeder (10): next planting of his harvested field grows faster.")]
        public float soilFeederBonus = 0.25f;
        [Tooltip("Abundant Ear (15): chance of double products.")]
        [Range(0f, 1f)] public float abundantChance = 0.2f;
        [Tooltip("Mother Earth (20): fertile areas (size, growth bonus, max areas); instant ripening area; Harvest Bow.")]
        public int fertileSize = 3;
        public float fertileBonus = 0.2f;
        public int fertileMax = 3;
        public int ripenSize = 2;
        public float harvestBowSeconds = 8f;
        public int harvestBowDie = 6;

        [Header("Hunting")]
        public float lootPerLevel = 0.015f;
        public float fleeBase = 5f;
        public float fleePerLevel = 0.2f;
        [Tooltip("Curious Prey (5): the prey stops and looks back after these seconds.")]
        public float curiousSeconds = 3f;
        [Tooltip("Shepherd (10): sheep herded at once.")]
        public int shepherdMax = 6;
        [Tooltip("Hunting Party (15): radius, damage bonus to the pointed animal.")]
        public float huntingPartyRadius = 3f;
        public float huntingPartyBonus = 0.5f;

        [Header("Fishing")]
        public float catchBase = 0.2f;
        public float catchPerLevel = 0.015f;
        [Range(0f, 1f)] public float catchMax = 0.95f;
        public float castSecondsBase = 8f;
        public float castSecondsPerLevel = 0.2f;
        [Tooltip("Patient Rod (5): mood per hour while fishing.")]
        public float patientRodMood = 1f;
        [Tooltip("Bridge Fisherman (10): bonus on a bridge; per cell from the shore (max cells); bone / skull d100 bounds.")]
        public float bridgeBonus = 0.1f;
        public float shoreCellBonus = 0.02f;
        public int shoreCellsMax = 5;
        public int fishBoneMax = 4;
        public int fishSkullMax = 6;
        [Tooltip("Precious Catch (15): item instead of fish; scroll share of the items.")]
        [Range(0f, 1f)] public float preciousChance = 0.1f;
        [Range(0f, 1f)] public float preciousScrollShare = 0.1f;
        [Tooltip("Net and Hook (20): wood per net, fish per net, nets per fisher; Rod Hook range, pull cells, interval.")]
        public int netWood = 2;
        public int netFish = 5;
        public int netsMax = 2;
        public float rodHookRange = 4f;
        public float rodHookPull = 2f;
        public float rodHookSeconds = 10f;

        [Header("Baking")]
        [Tooltip("Fuel saving per level; satiety bonus per level.")]
        public float fuelSavingPerLevel = 0.015f;
        public float satietyPerLevel = 0.01f;
        [Tooltip("Wood per bakery cycle (Fire Keeper: the second value).")]
        public int cycleWood = 3;
        public int cycleWoodFireKeeper = 2;
        [Tooltip("Perfect Cast (10): extra coin chance; freshness +days; satiety bonus.")]
        [Range(0f, 1f)] public float perfectCastChance = 0.2f;
        public float freshness10 = 1f;
        public float satiety10 = 0.1f;
        [Tooltip("Feast Table (15): freshness +days; satiety bonus; eater mood.")]
        public float freshness15 = 2f;
        public float satiety15 = 0.2f;
        public float feastMood = 5f;
        [Tooltip("Hearth Master (20): special meats per day.")]
        public int hearthMeatsPerDay = 3;

        [Header("Efficiency (carry capacity base 10)")]
        public int carryBase = 10;
        public int carry5 = 5;
        public int carry10 = 10;
        public int carry15 = 15;
        public int carry20 = 20;
        public float materialSavingPerLevel = 0.015f;
        [Range(0f, 1f)] public float materialSavingCap = 0.4f;
        public float calculatingMasterSaving = 0.1f;
        public int masterSecretEvery = 5;

        [Header("Archery")]
        public float arrowSecondsBase = 1.2f;
        public float archeryRangeBase = 4f;
        public float archeryRangePerLevel = 0.4f;
        public float friendlyFireBase = 0.2f;
        [Tooltip("Tower: temporary Archery bonus; Wind Reader extra range in a tower.")]
        public int towerArcheryBonus = 5;
        public float windReaderTowerRange = 2f;
        [Range(0f, 1f)] public float doubleArrowChance = 0.25f;
        [Tooltip("Flaming Arrows (15): building ignition chance.")]
        [Range(0f, 1f)] public float flamingBuildingChance = 0.1f;
        [Tooltip("Arrow Rain (20): interval, arrows (3x3).")]
        public float arrowRainSeconds = 20f;
        public int arrowRainCount = 9;

        [Header("Sword")]
        public float swordSecondsBase = 0.8f;
        [Range(0f, 1f)] public float shieldBlock5 = 0.2f;
        public float afterBlockBonus = 0.3f;
        public float comboStep = 0.1f;
        public float comboMax = 0.3f;
        [Range(0f, 1f)] public float cleaveChance = 0.5f;
        public float lungeSeconds = 15f;
        public float lungeCells = 3f;
        [Range(0f, 1f)] public float lastWordThreshold = 0.25f;
        public float lastWordDamage = 1.5f;
        public float lastWordSpeed = 0.25f;

        [Header("Spear")]
        public float spearReachBase = 1f;
        public float spearReachPerLevel = 0.1f;
        public float spearBlockPerLevel = 0.015f;
        public float distanceKeeperBonus = 0.25f;
        public float impaleSecond = 0.75f;
        public float whirlwindSeconds = 12f;
        public float whirlwindRadius = 2f;
        public int formationBonusMax = 5;

        [Header("Defense")]
        public float damageReductionPerLevel = 0.015f;
        [Tooltip("Total damage reduction cap (-60%).")]
        [Range(0f, 1f)] public float reductionCap = 0.6f;
        public float thickSkin = 0.3f;
        public float cover10 = 0.1f;
        public float coverRadius = 2f;
        [Range(0f, 1f)] public float pushBackChance = 0.2f;
        public float pushBackFirstHit = 0.5f;
        [Tooltip("Soldier armor: temporary Defense of sword, spear and bow soldiers.")]
        public int armorSword = 2;
        public int armorSpear = 2;
        public int armorArcher = 1;

        [Header("Healing (priest)")]
        public float healWaveSeconds = 3f;
        public float healRadiusBase = 1f;
        public float healRadiusPerLevel = 0.1f;
        public float prayerSeconds = 10f;
        public float prayerMood = 5f;
        public float purificationAdvantageHours = 1f;
        public float purificationScreamCut = 0.25f;
        [Tooltip("Miracle (20): days back a villager may be revived; share of mood the priest loses.")]
        public int miracleDays = 3;
        [Range(0f, 1f)] public float miracleMoodCost = 0.5f;
        [Tooltip("Church rest: HP per game hour.")]
        public float churchRestPerHour = 3f;

        [Header("Walk Speed")]
        public float agileBonus = 0.5f;
        public float agileSeconds = 2f;
        [Range(0f, 1f)] public float messengerThreshold = 0.3f;
        public float messengerBonus = 0.4f;
        public float swimmerSpeed = 0.6f;
        public int swimmerCells = 5;
        [Range(0f, 1f)] public float swimmerDodge = 0.1f;
        public float pathfinderBonus = 0.1f;

        [Header("Music Mastery (Ozan)")]
        public float breathHoursBase = 3f;
        public float breathHoursPerLevel = 21f / 19f;
        public float melodyBase = 1f;
        public float melodyPerLevel = 0.1f;
        public float melodyRadius = 5f;
        public float melodyRadius5 = 7f;
        [Tooltip("Listeners' natural mood drop multiplier (Soothing Melody 5: the second value).")]
        public float listenerDrop = 0.7f;
        public float listenerDrop5 = 0.6f;
        [Tooltip("Area walk & work bonus at 5 / 10 / 15 / 20.")]
        public float[] areaSpeed = { 0.05f, 0.1f, 0.15f, 0.2f };
        public float lullabySeconds = 30f;
        public float lullabyRadius = 4f;
        public float lullabySleep = 6f;
        public float warMarchRadius = 6f;
        public float warMarchAttackSpeed = 0.15f;
        public float warMarchDamage = 0.1f;
        public float endlessHeal = 20f;
        public float endlessRadius = 7f;

        [Header("Health")]
        public float healthBase = 45f;
        public float healthPerLevel = 5f;
        [Range(0f, 1f)] public float secondWindThreshold = 0.3f;
        [Range(0f, 1f)] public float secondWindHeal = 0.1f;
        public float secondWindSeconds = 5f;
        public float freshAwakening = 10f;
        [Range(0f, 1f)] public float ironBodyShield = 0.1f;
        public float ironBodySeconds = 30f;
        [Range(0f, 1f)] public float ironBodyDotCut = 0.25f;
        public int immortalWillDays = 7;
        [Range(0f, 1f)] public float immortalWillHealth = 0.1f;
        public float invulnerableSeconds = 3f;

        [Header("Hunger")]
        public float hungerIntervalBase = 4f;
        public float hungerIntervalPerLevel = 0.8f;
        public float nightFullness = 0.5f;
        [Range(0f, 1f)] public float ironStomachShare = 0.6f;
        [Range(0f, 1f)] public float hungryWolfThreshold = 0.25f;
        public float hungryWolfBonus = 0.15f;
        [Range(0f, 1f)] public float fullBellyThreshold = 0.8f;
        public int fullBellyMax = 3;

        [Header("Mood stats")]
        public float moodCapBase = 40f;
        public float moodCapPerLevel = 3f;
        public float negativeBase = 1.25f;
        public float positiveBase = 0.75f;
        public float moodFactorStep = 0.025f;

        [SerializeField, HideInInspector] int dataVersion;

        static StatSettings fallback;

        public static StatSettings Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<StatSettings>();
                    fallback.name = "StatSettings (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        public static StatSettings Current
        {
            get
            {
                var map = MapData.Instance;
                var s = map != null ? map.Gameplay.stats : null;
                return s != null ? s : Fallback;
            }
        }

        // ------------------------------------------------------------------ formulas

        /// <summary>Experience needed from level L to L+1 (2000 at 1, 136130 at 19).</summary>
        public float XpToNext(int level)
        {
            int l = Mathf.Max(1, level);
            float raw = xpBase * (l + xpOffset) * Mathf.Pow(xpGrowth, l - 1);
            return Mathf.Round(raw / 10f) * 10f;
        }

        /// <summary>The speed curve H(s) = 0.7 + 0.03 s.</summary>
        public float Speed(int level) => speedBase + speedPerLevel * level;

        public float TrainingDays(int tier) => trainingDays == null || trainingDays.Length == 0 ? 5f
            : trainingDays[Mathf.Clamp(tier, 0, trainingDays.Length - 1)];

        public SchoolCost CostOf(StatType stat)
        {
            if (schoolCosts != null)
                foreach (var c in schoolCosts) if (c != null && c.stat == stat) return c;
            return new SchoolCost { stat = stat, gold = 25 };
        }

        static List<SchoolCost> DefaultSchoolCosts() => new List<SchoolCost>
        {
            new SchoolCost { stat = StatType.Building, gold = 15, wood = 10, stone = 10 },
            new SchoolCost { stat = StatType.Woodcutting, gold = 15, wood = 20 },
            new SchoolCost { stat = StatType.Mining, gold = 15, stone = 20 },
            new SchoolCost { stat = StatType.Farming, gold = 15, product = 10 },
            new SchoolCost { stat = StatType.Hunting, gold = 15, product = 5 },
            new SchoolCost { stat = StatType.Fishing, gold = 15, product = 5 },
            new SchoolCost { stat = StatType.Baking, gold = 15, wood = 10, product = 5 },
            new SchoolCost { stat = StatType.Efficiency, gold = 15, wood = 10, stone = 10 },
            new SchoolCost { stat = StatType.Archery, gold = 20, wood = 15 },
            new SchoolCost { stat = StatType.Sword, gold = 20, wood = 15 },
            new SchoolCost { stat = StatType.Spear, gold = 20, wood = 15 },
            new SchoolCost { stat = StatType.Defense, gold = 20, wood = 15 },
            new SchoolCost { stat = StatType.WalkSpeed, gold = 25 },
            new SchoolCost { stat = StatType.Healing, gold = 25 },
            new SchoolCost { stat = StatType.MusicMastery, gold = 25 },
        };

        /// <summary>Rolls the fixed values of one stat level (Stat Tablosu summary).</summary>
        public void RollLevel(StatProgress p)
        {
            int s = p.level;
            p.rolled = 0;
            p.rolled2 = 0;
            if (s <= 0) return;
            switch (p.type)
            {
                case StatType.Building:
                case StatType.Woodcutting:
                case StatType.Mining:
                case StatType.Hunting:
                    p.rolled = Dice.Roll(1, toolDieSides, s);
                    break;
                case StatType.Farming:
                    p.rolled = Dice.Roll(1, toolDieSides, s);
                    // Harvest Bow (Farming 20): 1d6 + stat
                    p.rolled2 = Dice.Roll(1, harvestBowDie, s);
                    break;
                case StatType.Fishing:
                    // Rod Hook (Fishing 20): 1d4 + stat
                    p.rolled = Dice.Roll(1, toolDieSides, s);
                    break;
                case StatType.Archery: p.rolled = Dice.Roll(1, archeryDieSides, s); break;
                case StatType.Sword: p.rolled = Dice.Roll(1, swordDieSides, s); break;
                case StatType.Spear: p.rolled = Dice.Roll(1, spearDieSides, s); break;
                case StatType.Healing:
                    p.rolled = Dice.Roll(1, healingDieSides, s);
                    // Sacrifice cost: 1d4 + floor(s / 5)
                    p.rolled2 = Dice.Roll(1, 4, s / 5);
                    break;
            }
        }

#if UNITY_EDITOR
        public int EditorDataVersion
        {
            get => dataVersion;
            set => dataVersion = value;
        }

        public static StatSettings LoadOrCreateDefault()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<StatSettings>(DefaultPath);
            if (asset != null) return asset;
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Data");
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data/Characters")) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "Characters");
            asset = CreateInstance<StatSettings>();
            UnityEditor.AssetDatabase.CreateAsset(asset, DefaultPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return asset;
        }
#endif
    }
}
