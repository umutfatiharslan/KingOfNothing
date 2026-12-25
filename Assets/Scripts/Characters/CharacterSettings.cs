using System.Collections.Generic;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>Blocks of the day plan (one per hour).</summary>
    public enum ScheduleBlock
    {
        Work = 0,
        Recreation = 1,
        Sleep = 2,
    }

    /// <summary>
    /// Villager rules of the Köylüler document (mood, health, satiety and foods, bubbles, titles, death) plus the
    /// routine of the brain, avatars and the sheep. Asset: Assets/Data/Characters/CharacterSettings.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterSettings", menuName = "King of Nothing/Characters/Character Settings")]
    public class CharacterSettings : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Characters/CharacterSettings.asset";

        [Header("Avatars (character book)")]
        public Sprite warriorAvatar;
        public Sprite lancerAvatar;
        public Sprite archerAvatar;
        public Sprite priestAvatar;
        public Sprite villagerAvatar;

        [Header("Mood (Köylüler 3.1): accumulated value, hourly flows (x N / x P), passives")]
        [Range(0f, 1f)] public float startMood = 0.7f;
        [Range(0f, 1f)] public float slaveStartMood = 0.25f;
        public float awakeMoodPerHour = 1f;
        public float sleepMoodPerHour = 1f;
        public float sleepMoodMaxHours = 8f;
        public float freeTimeMoodPerHour = 1.5f;
        public float favouriteWorkMoodPerHour = 0.25f;
        public float starvingMoodPerHour = 2f;
        [Tooltip("Ozan's natural mood drop when he is silent (x3).")]
        public float ozanSilentDrop = 3f;
        public float homelessPassive = -5f;
        public float bondagePassive = -5f;
        public float slavesPresentPassive = -1f;
        [Tooltip("Event tiers: small, medium, intense, heavy.")]
        public float eventSmall = 2f;
        public float eventMedium = 5f;
        public float eventIntense = 10f;
        public float eventHeavy = 20f;
        public float levelUpMood = 2f;
        public float milestoneMood = 5f;
        public float milestoneNearMood = 2f;
        public float buildingDoneMood = 2f;
        public float buildingDoneRadius = 10f;
        public float harvestMood = 5f;
        public float raidRepelledMood = 10f;
        public float deathMood = 5f;
        public float deathNearMood = 10f;
        public float fireMood = 5f;
        public float famineMood = 5f;
        public float collapseMood = 5f;
        public float unrestedMood = 2f;
        [Tooltip("Hours of sleep below which a villager wakes unrested.")]
        public float restedHours = 4f;
        [Tooltip("Collapse (mood below 10%): share of orders refused.")]
        [Range(0f, 1f)] public float collapseRefusal = 0.5f;
        [Range(0.1f, 1f)] public float criticalMoodWork = 0.9f;

        [Header("Health and body")]
        [Tooltip("Share of max HP lost per hour at 0 satiety.")]
        [Range(0f, 0.2f)] public float starvingHealthShare = 0.03f;
        [Tooltip("HP per hour while sleeping next to a Night Lantern in the night hours.")]
        public float lanternSleepHeal = 2f;
        [Tooltip("Born from Ashes title: HP every morning.")]
        public float bornFromAshesHeal = 5f;
        [Range(0.1f, 1f)] public float fatigueWork = 0.9f;
        [Range(0.1f, 1f)] public float woundSpeed = 0.8f;
        [Range(1f, 2f)] public float slaveHeavyWork = 1.1f;
        [Tooltip("The first work hour after a school training: slow and careful.")]
        [Range(0.1f, 1f)] public float carefulWork = 0.8f;
        [Range(0f, 1f)] public float plainDeepSleepChance = 0.25f;

        [Header("Satiety and foods (satiety points of a portion are on the food items)")]
        [Tooltip("Below this satiety a villager goes to eat in a free moment.")]
        [Range(0f, 100f)] public float eatThreshold = 50f;
        [Tooltip("Raw food without Iron Stomach: mood lost.")]
        public float rawFoodMood = 2f;
        [Tooltip("Health lost eating raw meat / raw fish (Iron Stomach, Hunger 10: none).")]
        public float rawFoodHealthLoss = 4f;
        [Tooltip("Satiety of a rotten portion, whatever it was, and the health it costs (the last resort; Iron Stomach: half).")]
        public float rottenSatiety = 5f;
        public float rottenHealthLoss = 10f;
        [Tooltip("Hired warriors (mercenaries, stray warriors): rolled like villagers, but health and damage never above these.")]
        public float hiredHealthCap = 145f;
        public int hiredDamageCap = 20;
        [Tooltip("Mercenaries get hungry this many hours earlier still (on top of the soldiers' hour).")]
        public float mercenaryExtraHunger = 2f;
        [Tooltip("Gold coin item (hired warriors carry their pay).")]
        public SpawnableDefinition goldCoin;
        [Tooltip("Hearth Master meat heals this much health.")]
        public float masterMeatHeal = 5f;
        public float cookedMeatMood = 2f;
        [Tooltip("Cells searched for food piles on the ground.")]
        [Min(1)] public int foodSearchRadius = 40;
        [Tooltip("Seconds a meal takes.")]
        [Min(0.1f)] public float mealSeconds = 2f;
        public SpawnableDefinition rawMeat;
        public SpawnableDefinition cookedMeat;
        [Tooltip("Hearth Master meat (Baking 20, a few per day).")]
        public SpawnableDefinition masterMeat;
        public SpawnableDefinition bread;
        public SpawnableDefinition rawFish;
        public SpawnableDefinition cookedFish;
        public SpawnableDefinition vegetable;
        public SpawnableDefinition grain;
        [Tooltip("Berries picked from the bushes (Yaban Yemişi).")]
        public SpawnableDefinition berry;
        [Tooltip("Torches: the unlit one (bought, carried; \"Yak\" lights it), the lit one (in the hand or on the ground: light; burns out), the burned one.")]
        public SpawnableDefinition torchUnlit;
        public SpawnableDefinition torch;
        public SpawnableDefinition torchBurned;
        [Tooltip("Where a lit torch is held (from the feet, world units) and how tall its picture is.")]
        public Vector2 torchHandOffset = new Vector2(0.3f, 0.5f);
        [Min(0.1f)] public float torchHeight = 0.55f;
        public SpawnableDefinition seed;
        public SpawnableDefinition smallBone;
        public SpawnableDefinition skull;
        public SpawnableDefinition wood;
        public SpawnableDefinition stone;
        public SpawnableDefinition goldOre;
        [Tooltip("A scroll lying on the ground (placeholder paper).")]
        public SpawnableDefinition scrollDefinition;

        [Header("Night Lantern essence")]
        public float nectarWiltHours = 12f;
        public float nectarDays = 3f;
        public float stepNectarWalk = 0.2f;
        public float workNectarWork = 1.15f;
        public float defenseNectarReduction = 0.2f;
        public float attackNectarBonus = 0.2f;
        [Range(0.1f, 1f)] public float nectarDrunkWork = 0.7f;
        public float nectarDrunkDays = 1f;

        [Header("Titles")]
        public int laborTitleCount = 100;
        public int architectTitleCount = 20;
        public int wallsTitleCount = 5;
        public int keeperTitleCount = 20;
        public int deserterTitleCount = 5;
        public float endOfWallsBonus = 0.1f;
        public float shieldTitleReduction = 0.05f;
        public float keeperHealBonus = 0.1f;

        [Header("Speech bubbles")]
        [Tooltip("The bubble pictures and the icons inside (Game Assets/Speech Bubbles); filled by the asset builder.")]
        public KingOfNothing.Visuals.SpeechBubbleArt bubbleArt = new KingOfNothing.Visuals.SpeechBubbleArt();
        [Tooltip("Seconds between two bubbles of one villager.")]
        public float bubbleCooldown = 30f;
        [Header("Soldiers")]
        [Tooltip("Soldiers and hired warriors outdoors attack by themselves any goblin within this many cells.")]
        public float soldierAggroRadius = 7f;
        [Header("Sleep")]
        [Tooltip("A villager only walks to a bed (or to the settlement to sleep) within this many cells; farther away he keeps working.")]
        public float sleepSearchRadius = 30f;
        [Range(0f, 1f)] public float penBubbleChance = 0.2f;
        [Tooltip("Faces of the bubbles (short kaomoji) by feeling. Empty = the defaults of Faces.cs (its comment holds the table of when each is shown).")]
        public List<FaceSet> faces = new List<FaceSet>();
        [Tooltip("Seconds between two checks of a villager's lasting state for a bubble (sad, hungry, hurt, asleep...).")]
        public float moodBubbleInterval = 20f;
        [Range(0f, 1f), Tooltip("Chance of a bubble at each such check when a lasting state holds.")]
        public float moodBubbleChance = 0.08f;

        [Header("Military (Kışla = Archery.png)")]
        [Tooltip("Seconds of changing clothes in the barracks.")]
        public float equipSeconds = 8f;

        [Header("Day plan")]
        [Tooltip("Hour of the day the game starts at.")]
        [Range(0, 23)] public int startHour = 6;
        [Tooltip("Bread put in the Castle at the start of a new game, so the first villagers do not starve before their first harvest.")]
        [Min(0)] public int startingBread = 120;
        [Tooltip("Default plan, one entry per hour: 0 work (06-18), 1 free time (18-22), 2 sleep (22-06).")]
        public int[] defaultSchedule = { 2, 2, 2, 2, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2 };

        [Header("Routine")]
        [Tooltip("Cells around the castle (or the start) that count as the settlement: repairs, hauling, patrols.")]
        [Min(4)] public int settlementRadius = 25;
        [Tooltip("Builders repair settlement buildings below this share of their health on their own.")]
        [Range(0f, 1f)] public float repairBelow = 0.85f;
        [Min(1)] public int maxBuildersPerSite = 4;
        public float patrolRadiusMin = 6f;
        public float patrolRadiusMax = 12f;
        public float patrolPause = 2f;
        [Tooltip("Patrolling soldiers notice enemies within this many cells.")]
        public float detectRadius = 8f;
        public float recreationRadius = 6f;
        public float chatSeconds = 5f;
        [Tooltip("Bakers cook when the stores hold fewer meals than this.")]
        [Min(0)] public int foodStockTarget = 10;
        [Tooltip("Archers train this far from a dummy (cells).")]
        public float scarecrowArcherDistance = 4.5f;
        [Tooltip("Seconds between two decisions of an idle character.")]
        [Min(0.1f)] public float thinkInterval = 0.5f;

        [Header("Developer popups")]
        public Sprite xpArrow;
        [Min(0.1f)] public float popupSeconds = 3f;
        [Min(0.1f)] public float popupFadeSeconds = 2f;
        public float popupRiseSpeed = 0.15f;
        public float popupHeight = 1.6f;
        [Min(0.01f)] public float popupCharacterSize = 0.045f;
        [Tooltip("Experience popups are summed per stat and shown at most once per this many real seconds.")]
        [Min(1f)] public float xpPopupInterval = 30f;
        [Tooltip("Size of the experience popups compared to the other popups.")]
        [Range(0.3f, 1f)] public float xpPopupScale = 0.6f;

        [Header("Designation marks")]
        public Sprite chopMark;
        public Sprite mineMark;
        public Sprite harvestMark;
        public Sprite huntMark;
        [Min(0.05f)] public float markScale = 0.45f;

        [Header("Sheep")]
        public Sprite[] sheepIdle = new Sprite[0];
        public Sprite[] sheepMove = new Sprite[0];
        public Sprite[] sheepGrass = new Sprite[0];
        [Min(0.05f)] public float sheepScale = 1f;
        public float sheepWalkSpeed = 0.8f;
        public float sheepFleeSpeed = 2.4f;
        [Tooltip("Seconds a sheep runs away before it calms down.")]
        public float sheepFleeSeconds = 4f;
        [Tooltip("Herds placed when a new game starts, sheep per herd, distance from the start (cells).")]
        [Min(0)] public int herdCount = 6;
        public int herdSizeMin = 3;
        public int herdSizeMax = 5;
        public float herdDistanceMin = 12f;
        public float herdDistanceMax = 45f;
        [Tooltip("Sheep HP (rolled at birth), headbutt damage, meat when butchered.")]
        public KingOfNothing.Core.DiceSpec sheepHealthDice = new KingOfNothing.Core.DiceSpec(4, 8, 2);
        public KingOfNothing.Core.DiceSpec sheepHeadbutt = new KingOfNothing.Core.DiceSpec(1, 4, 0);
        public KingOfNothing.Core.DiceSpec sheepMeat = new KingOfNothing.Core.DiceSpec(1, 3, 1);
        [Tooltip("Days a lamb needs to grow up (x0.6 -> x1).")]
        public float lambGrowDays = 5f;
        [Tooltip("Copper sheep: daily chance to give birth to a lamb by itself.")]
        [Range(0f, 1f)] public float copperLambChance = 0.03f;
        [Tooltip("A new lamb per herd per day with this chance (doubled in spring), up to the maximum number of sheep.")]
        [Range(0f, 1f)] public float lambChancePerDay = 0.2f;
        [Min(0)] public int maxSheep = 60;

        [SerializeField, HideInInspector] int dataVersion;

        static CharacterSettings fallback;

        public static CharacterSettings Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<CharacterSettings>();
                    fallback.name = "CharacterSettings (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        public static CharacterSettings Current
        {
            get
            {
                var map = MapData.Instance;
                var s = map != null ? map.Gameplay.characters : null;
                return s != null ? s : Fallback;
            }
        }

        public Sprite AvatarFor(VillagerRole role)
        {
            switch (role)
            {
                case VillagerRole.Warrior: return warriorAvatar;
                case VillagerRole.Lancer: return lancerAvatar;
                case VillagerRole.Archer: return archerAvatar;
                case VillagerRole.Priest: return priestAvatar;
                default: return villagerAvatar;
            }
        }

        public ScheduleBlock DefaultBlock(int hour)
        {
            if (defaultSchedule == null || defaultSchedule.Length < 24) return hour >= 22 || hour < 6 ? ScheduleBlock.Sleep : hour >= 18 ? ScheduleBlock.Recreation : ScheduleBlock.Work;
            return (ScheduleBlock)Mathf.Clamp(defaultSchedule[Mathf.Clamp(hour, 0, 23)], 0, 2);
        }

#if UNITY_EDITOR
        public int EditorDataVersion
        {
            get => dataVersion;
            set => dataVersion = value;
        }

        public static CharacterSettings LoadOrCreateDefault()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterSettings>(DefaultPath);
            if (asset != null) return asset;
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Data");
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data/Characters")) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "Characters");
            asset = CreateInstance<CharacterSettings>();
            UnityEditor.AssetDatabase.CreateAsset(asset, DefaultPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return asset;
        }
#endif
    }
}
