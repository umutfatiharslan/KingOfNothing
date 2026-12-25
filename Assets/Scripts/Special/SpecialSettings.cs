using KingOfNothing.Core;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// Every number of the characters and places outside the kingdom: the Smiling Knight, the three beings of the
    /// Mercy of the God, the Stray Warriors, the Ancient Giant White Sheep, the Sheep's Pleas, the exploration zones,
    /// the First Death's Scream, the Forest Piper and the counts of the world features a new world gets. One asset
    /// (Assets/Data/Special/SpecialSettings.asset), tunable in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "SpecialSettings", menuName = "King of Nothing/Special/Special Settings")]
    public class SpecialSettings : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Special/SpecialSettings.asset";

        [Header("Smiling Knight (Özel Karakterler 3.1)")]
        public DiceSpec knightHealth = new DiceSpec(10, 10, 45);
        [Tooltip("Archery, Sword and Spear of the knight at his first visit.")]
        public int knightWeaponStart = 8;
        public int knightDefense = 5;
        [Tooltip("Days he waits for a duel before he goes on.")]
        public float knightWaitDays = 2f;
        [Tooltip("Refused: he does not come for this many days.")]
        public int knightSulkDays = 10;
        [Tooltip("Chance that he comes to the village (else he stops at a random point of the explored land).")]
        [Range(0f, 1f)] public float knightVillageChance = 0.5f;
        [Tooltip("Duels after which a weapon breaks (he buries it and grows).")]
        public int[] knightBreakDuels = { 1, 2, 5, 10, 20 };
        public int knightGrowthStat = 2;
        public DiceSpec knightGrowthHealth = new DiceSpec(1, 10, 5);
        [Tooltip("Reward of a won duel by 1d20: up to the first value bread, up to the second gold, up to the third nothing, above it a scroll.")]
        public int knightBreadMax = 8;
        public int knightGoldMax = 14;
        public int knightNothingMax = 19;
        public DiceSpec knightBread = new DiceSpec(1, 6, 2);
        public DiceSpec knightGold = new DiceSpec(3, 10, 18);
        [Tooltip("A lost duel: the kingdom pays this much gold and the duellist loses mood (x N).")]
        public DiceSpec knightLossGold = new DiceSpec(4, 10, 28);
        public float knightLossMood = 10f;
        [Tooltip("Even a won duel costs the duellist this share of his max HP.")]
        [Range(0f, 1f)] public float knightDuelHealthCost = 0.1f;
        public float knightMeleeInterval = 1.1f;
        public float knightArrowInterval = 1.5f;
        public float knightArrowRange = 7f;
        public float knightWalkSpeed = 1.6f;
        [Tooltip("Villagers within this many cells stop and watch a duel.")]
        public float knightWatchRadius = 14f;
        [Tooltip("The duel is given up when the duellist is this far from the knight.")]
        public float knightGiveUpDistance = 18f;

        [Header("Mercy of the God (Gifts of the Gods 3.1)")]
        [Tooltip("Each of the three beings is born with this chance per world.")]
        [Range(0f, 1f)] public float mercyChance = 0.1f;
        [Tooltip("The fight starts when a player unit comes this close and ends (the being resets) when none is this close.")]
        public float mercyFightRadius = 10f;
        [Tooltip("Goblins never come this close to them.")]
        public float mercyGoblinAvoid = 10f;

        [Header("Silence")]
        public float silenceHealth = 1500f;
        public int silenceArmor = 15;
        [Tooltip("Real seconds between two 1d7 rolls.")]
        public float silenceDieSeconds = 6f;
        public DiceSpec silenceDamage = new DiceSpec(6, 10, 20);
        public float silenceOrderSeconds = 8f;
        public float silenceFallSeconds = 20f;
        public float silenceSlowSeconds = 30f;
        [Range(0.05f, 1f)] public float silenceSlow = 0.5f;
        public DiceSpec silenceBurnCount = new DiceSpec(1, 4, 2);
        [Tooltip("The rule-breaking Heal: below this share of its health, at most this many times.")]
        [Range(0f, 1f)] public float silenceHealBelow = 0.2f;
        public int silenceRuleHeals = 3;
        public int silenceRewardScroll = 41;
        [Tooltip("Screen shake of every word (cells).")]
        public float silenceShake = 0.12f;

        [Header("Blindness")]
        public float blindnessHealth = 100f;
        public int blindnessArmor = 12;
        [Tooltip("HP per real second while the brightness is below 100%.")]
        public float blindnessRegen = 20f;
        [Tooltip("Panic: the brightness drops by this share every T = base + perHealth x (HP / max) seconds.")]
        [Range(0.01f, 1f)] public float blindnessPanicStep = 0.1f;
        public float blindnessPanicBase = 1f;
        public float blindnessPanicPerHealth = 8f;
        public float blindnessReach = 2f;
        public float blindnessInterval = 2f;
        public DiceSpec blindnessDamage = new DiceSpec(4, 10, 20);
        [Tooltip("Player units this close are blind while the brightness is below 100%; at or below the drain brightness they also lose HP.")]
        public float blindnessRadius = 12f;
        [Range(0f, 1f)] public float blindnessDrainBelow = 0.5f;
        public float blindnessDrain = 2f;

        [Header("Deafness")]
        public float deafnessHealth = 600f;
        [Tooltip("Side of the Deaf Area in cells.")]
        public float deafnessArea = 16f;
        public int deafnessMinEcho = 12;
        public int deafnessMaxEcho = 40;
        public float deafnessEchoMultiplier = 2f;
        public float deafnessPulse = 3f;
        public DiceSpec deafnessPulseDamage = new DiceSpec(2, 10, 5);
        [Tooltip("An attack order on Deafness is used up after this many stored blows (the next queued order runs).")]
        public int deafnessHitsPerOrder = 3;

        [Header("Stray Warriors (bought for gold for 1-7 days)")]
        public DiceSpec strayCamps = new DiceSpec(1, 3, 0);
        public DiceSpec strayWarriors = new DiceSpec(2, 4, 2);
        [Tooltip("Gold a day: per warrior + per point of strength (weapon + defense + health levels of all).")]
        public float strayPricePerWarrior = 4f;
        public float strayPricePerStrength = 0.6f;
        [Tooltip("Chance in the price: +this many percent (rolled once per camp).")]
        public DiceSpec strayPriceRandom = new DiceSpec(1, 41, -21);
        [Tooltip("Reputation lost when the deal is broken by force.")]
        public float strayBetrayalReputation = 10f;
        [Tooltip("A villager must be this close to the camp to make the deal (cells).")]
        public float strayInviteRadius = 6f;
        [Tooltip("The band has no home: it walks on every this many game hours...")]
        [Min(0.25f)] public float strayWanderHours = 6f;
        [Tooltip("...to a place at most this many cells away.")]
        public float strayWanderDistance = 25f;

        [Header("Ancient Giant White Sheep")]
        public DiceSpec giantHealth = new DiceSpec(60, 100, 0);
        public int giantArmor = 12;
        [Tooltip("Size of the sheep sprite (document: x20; x6 fits the map scale).")]
        public float giantScale = 6f;
        public float giantHoofSeconds = 4f;
        public float giantHoofRadius = 2f;
        public DiceSpec giantHoof = new DiceSpec(3, 12, 10);
        public int giantHoofDC = 14;
        public float giantKnockback = 2f;
        [Tooltip("Sword, knife, axe and arrow damage is cut by this share (fire, spear, hammer hit fully).")]
        [Range(0f, 1f)] public float giantResist = 0.4f;
        [Tooltip("Sediment of Ages: every this many days max HP / damage / size grow by these shares (size up to x max).")]
        public float giantSedimentDays = 10f;
        public float giantSedimentHealth = 0.05f;
        public float giantSedimentDamage = 0.03f;
        public float giantSedimentSize = 0.02f;
        public float giantMaxGrowth = 2f;
        public DiceSpec giantMeat = new DiceSpec(4, 6, 16);
        public int giantScroll = 65;
        public float giantWalkSpeed = 0.35f;
        [Tooltip("Normal white sheep within this many cells gather around it.")]
        public float giantFlockRadius = 12f;

        [Header("Sheep's Pleas")]
        public DiceSpec pleasCount = new DiceSpec(1, 3, 2);
        public float pleasScale = 1.3f;
        public Color pleasTint = new Color(0.604f, 0.604f, 0.588f);
        public float pleasHearing = 6f;
        public float pleasMood = 5f;
        public float pleasLureSeconds = 5f;
        public int pleasWillDC = 12;
        public DiceSpec pleasHealth = new DiceSpec(4, 100, 0);
        public int pleasArmor = 13;
        public int pleasHit = 6;
        public DiceSpec pleasBite = new DiceSpec(2, 8, 3);
        public float pleasSpeed = 1.3f;
        public float pleasBiteInterval = 1f;
        public DiceSpec pleasMeat = new DiceSpec(1, 6, 5);
        [Tooltip("Killed: a scroll on 1d20 at or above this.")]
        public int pleasScrollMin = 16;

        [Header("Exploration zones (one each per world)")]
        public float zoneMinDistance = 60f;
        public float zoneRadius = 8f;
        public float plainRadius = 20f;
        [Tooltip("Silver Willow Spring: resting this long gives the mood once a day.")]
        public float springRestHours = 1f;
        public float springMood = 5f;
        [Tooltip("Purple Crowned Plain: villagers see only this far inside.")]
        public float plainVision = 4f;
        [Tooltip("A night spent in the valley: that night's wandering goblin group chance x this.")]
        public float jarNightGoblins = 2f;
        public float hillStunSeconds = 5f;

        [Header("First Death's Scream")]
        public float screamMinDistance = 150f;
        public float screamRadius = 8f;
        public float screamWalk = 0.5f;
        public float screamMoodPerHour = 15f;
        [Tooltip("After this many hours inside the mood cap is cut for good.")]
        public float screamCapHours = 3f;
        public float screamCapLoss = 10f;
        [Tooltip("A captive not carried out in this many hours stays there for ever.")]
        public float screamLostHours = 12f;
        [Tooltip("A priest with this Healing walking along cuts the mood loss.")]
        public int screamPriestHealing = 15;
        [Range(0f, 1f)] public float screamPriestCut = 0.25f;
        public float screamEdge = 3f;

        [Header("Forest Piper")]
        public DiceSpec piperZones = new DiceSpec(1, 3, 2);
        public float piperZoneSize = 20f;
        public float piperHearing = 10f;
        [Tooltip("A villager whose improvable stats add up to less than this is captured by the flute.")]
        public int piperStatSum = 40;
        public float piperDeathHours = 6f;
        public float piperImmuneDays = 1f;
        public float piperMoodPerHour = 5f;
        public float piperOzanRadius = 7f;

        [Header("World features of a new world")]
        public DiceSpec giantSkulls = new DiceSpec(1, 4, 4);
        public DiceSpec giantBonePiles = new DiceSpec(2, 4, 0);
        public DiceSpec ruins = new DiceSpec(2, 4, 6);
        public DiceSpec ruinLevel1 = new DiceSpec(1, 3, 2);
        public DiceSpec ruinLevel2 = new DiceSpec(1, 5, 5);
        public DiceSpec ruinLevel3 = new DiceSpec(2, 4, 9);
        [Tooltip("Intact ruin building: wood or stone, gold on 1d20 at or above the value, a scroll on 1d20 at or above the value.")]
        public DiceSpec ruinResources = new DiceSpec(4, 6, 6);
        public int ruinGoldMin = 15;
        public DiceSpec ruinGold = new DiceSpec(3, 6, 2);
        public int ruinScrollMin = 17;
        public int ruinCampMin = 17;
        [Range(0f, 1f)] public float ruinDestroyedShare = 0.5f;
        public float ruinMinDistance = 30f;
        [Tooltip("The rolled number of abandoned kingdoms is multiplied by this (kon19: x3 = 7.5). Overgrown places are cleared for them.")]
        [Min(0f)] public float ruinCountMultiplier = 7.5f;
        [Tooltip("Abandoned buildings stay at least this many cells from the edge of the map.")]
        [Min(0)] public int ruinEdgeDistance = 6;
        [Tooltip("Chance that an abandoned place by the water gets a bridge across a narrow water or a short pier.")]
        [Range(0f, 1f)] public float ruinWatersideChance = 0.8f;
        [Tooltip("A bridge goes across water at most this many cells wide; wider water gets a short pier.")]
        [Min(1)] public int ruinBridgeMaxCells = 9;
        [Tooltip("Share of these bridges and piers that are found broken (repairable).")]
        [Range(0f, 1f)] public float ruinBridgeBrokenShare = 0.5f;
        [Tooltip("Cacti (Cactus, Cactus_Flower, Mini_Cactus, Mini_Cactus_Flower): only in the desert, about this many on 100 desert cells.")]
        public KingOfNothing.World.SpawnableDefinition[] cactusDefinitions = new KingOfNothing.World.SpawnableDefinition[0];
        [Min(0f)] public float cactiPer100DesertCells = 1.5f;
        [Tooltip("Small bushes (seven colours): scattered on the green land, about this many on 1000 cells.")]
        public KingOfNothing.World.SpawnableDefinition[] smallBushDefinitions = new KingOfNothing.World.SpawnableDefinition[0];
        [Min(0f)] public float smallBushesPer1000Cells = 4f;
        [Tooltip("The Giant Bone Field: one place of the world made only of giant bones.")]
        public DiceSpec boneFieldBones = new DiceSpec(1, 6, 4);
        public float boneFieldRadius = 9f;
        public float boneFieldMinDistance = 35f;
        [Tooltip("Skulls (Dead_Skull) lying in the land of a new world, each with 0-3 small bones around it.")]
        public DiceSpec skullSpots = new DiceSpec(3, 6, 10);
        public DiceSpec lanternBeds = new DiceSpec(2, 4, 4);
        public DiceSpec lanternFlowers = new DiceSpec(1, 4, 2);
        public float lanternMinDistance = 15f;
        [Tooltip("Gruk Dictionary (scroll No.10) lies this many cells from the start.")]
        public DiceSpec grukDistance = new DiceSpec(1, 8, 7);
        public int grukScroll = 10;
        [Tooltip("Goblin camps stand only in swamps: at least this share of their village circle is swamp ground; and never closer than campMinStartDistance cells to the kingdom.")]
        [Range(0.5f, 1f)] public float campSwampShare = 0.95f;
        public float campMinStartDistance = 30f;
        public DiceSpec campsSmall = new DiceSpec(2, 4, 4);
        public float campsSmallDistance = 40f;
        public DiceSpec campsOba = new DiceSpec(1, 4, 2);
        public float campsObaDistance = 70f;
        public DiceSpec campsGreat = new DiceSpec(1, 2, 0);
        public float campsGreatDistance = 100f;
        public float lastJudgementDistance = 90f;
        public float redLakeDistance = 80f;
        public float giantSheepDistance = 70f;
        public float strayCampDistance = 50f;

        [Header("World feature objects (filled by the asset builder)")]
        public KingOfNothing.World.SpawnableDefinition giantSkullDefinition;
        public KingOfNothing.World.SpawnableDefinition giantBonePileDefinition;
        [Tooltip("The second giant bone (Bone2, enlarged).")]
        public KingOfNothing.World.SpawnableDefinition giantBone2Definition;
        [Tooltip("The small bones lying around a skull (Bone1, Bone2); the skull is the Character Settings' skull.")]
        public KingOfNothing.World.SpawnableDefinition[] smallBones = new KingOfNothing.World.SpawnableDefinition[0];
        [Tooltip("The five Night Lantern flowers (work, step, defense, attack, knowledge).")]
        public KingOfNothing.World.SpawnableDefinition[] lanternDefinitions = new KingOfNothing.World.SpawnableDefinition[0];

        [Header("Art of the places (existing pack sprites, tinted)")]
        [Tooltip("Tree sprites (first frame of Tree 1-4): the silver willows of the spring.")]
        public Sprite[] zoneTrees = new Sprite[0];
        [Tooltip("Bush sprites: the purple crowns of the plain.")]
        public Sprite[] zoneBushes = new Sprite[0];
        [Tooltip("Rock sprites (Rock1-4): the Hill of the Living, the grey stones of the Scream.")]
        public Sprite[] zoneRocks = new Sprite[0];
        [Tooltip("Stump sprites: the dead woods of the Scream.")]
        public Sprite[] zoneStumps = new Sprite[0];
        [Tooltip("Rocks in the water: the spring itself.")]
        public Sprite[] zoneWaterRocks = new Sprite[0];
        public Color willowTint = new Color(0.86f, 0.9f, 0.94f, 1f);
        public Color purpleCrownTint = new Color(0.66f, 0.48f, 0.8f, 1f);
        public Color purpleMistTint = new Color(0.62f, 0.5f, 0.78f, 0.45f);
        public Color hillTint = new Color(0.62f, 0.75f, 0.52f, 1f);
        public Color screamTint = new Color(0.55f, 0.55f, 0.58f, 1f);

        [SerializeField, HideInInspector] int dataVersion;

        static SpecialSettings fallback;

        public static SpecialSettings Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<SpecialSettings>();
                    fallback.name = "SpecialSettings (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        public static SpecialSettings Current
        {
            get
            {
                var map = KingOfNothing.World.MapData.Instance;
                var s = map != null ? map.Gameplay.special : null;
                return s != null ? s : Fallback;
            }
        }

#if UNITY_EDITOR
        public int EditorDataVersion
        {
            get => dataVersion;
            set => dataVersion = value;
        }

        public static SpecialSettings LoadOrCreateDefault()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<SpecialSettings>(DefaultPath);
            if (asset != null) return asset;
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data")) UnityEditor.AssetDatabase.CreateFolder("Assets", "Data");
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Data/Special")) UnityEditor.AssetDatabase.CreateFolder("Assets/Data", "Special");
            asset = CreateInstance<SpecialSettings>();
            UnityEditor.AssetDatabase.CreateAsset(asset, DefaultPath);
            UnityEditor.AssetDatabase.SaveAssets();
            return asset;
        }
#endif
    }
}
