using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>Kinds of goblins and other creatures of the goblin side (numbers are saved: only append).</summary>
    public enum GoblinType
    {
        Normal = 0,
        Torch = 1,
        Dynamite = 2,
        TNT = 3,
        Baby = 4,
        HalfTransformed = 5,
        CampChief = 6,
        GreatChief = 7,
        LastJudgement = 8,
        Mother = 9,
        ChainGuard = 10,
    }

    /// <summary>One stat block of the Goblinler document (level I values; levels add on top).</summary>
    [Serializable]
    public class GoblinStatBlock
    {
        public GoblinType type;
        [Tooltip("Type line of the card (Turkish).")]
        public string typeName = "Goblin";
        public DiceSpec health = new DiceSpec(6, 10, 6);
        public int armorClass = 12;
        public int hitBonus = 4;
        public DiceSpec damage = new DiceSpec(2, 6, 3);
        [Tooltip("Seconds between attacks.")]
        public float interval = 0.9f;
        public int save = 2;
        [Tooltip("Walk speed (x1 = a villager with Walk 10).")]
        public float speed = 1.1f;
        [Tooltip("Cells it sees.")]
        public float perception = 8f;
        [Tooltip("Damage multiplier against buildings.")]
        public float buildingMultiplier = 0.5f;
        public DiceSpec regen = new DiceSpec(1, 11, 9);
        [Tooltip("Melee reach in cells (Mother, Last Judgement: 2).")]
        public float reach = 1f;
        [Tooltip("Throw range in cells (dynamite: 6; 0 = melee).")]
        public float range;
        public bool hasLevel = true;
        [Range(1, 5)] public int maxLevel = 5;
        [Tooltip("Uses half of its rolled level (baby goblins).")]
        public bool halfLevel;
        [Tooltip("Damage added per level above I (TNT: 3).")]
        public int damagePerLevel = 2;
        [Range(0f, 1f)] public float boneChance = 0.4f;
        /// <summary>Of the common goblins (normal, torch, dynamite, TNT).</summary>
        public const float CommonSkullChance = 0.6f;
        [Tooltip("Chance of a skull. When it falls, the death animation (Dead.png) plays; else the goblin vanishes in dust.")]
        [Range(0f, 1f)] public float skullChance = CommonSkullChance;
        [Tooltip("Placeholder id while it has no animation set.")]
        public string placeholderId = PH.Goblin;
        public float scale = 1f;
        public bool regenHalf;
        public bool canCarryGifts = true;

        public GoblinStatBlock Clone() => (GoblinStatBlock)MemberwiseClone();
    }

    /// <summary>
    /// Sprite frames of one goblin kind that exists in the art packs (the melee goblin Melee_Red, torch, dynamite
    /// thrower, TNT barrel, the chain guards). Kinds without their own look use the melee goblin's.
    /// </summary>
    [Serializable]
    public class GoblinLook
    {
        public GoblinType type;
        public Sprite[] idle = new Sprite[0];
        public Sprite[] run = new Sprite[0];
        [Tooltip("The attack to the side (flipped for the left).")]
        public Sprite[] attack = new Sprite[0];
        [Tooltip("Optional attacks upwards / downwards (Melee_Red_Attack_Up / _Down). Empty = the side attack.")]
        public Sprite[] attackUp = new Sprite[0];
        public Sprite[] attackDown = new Sprite[0];
        [Tooltip("Size of the sprite on the map.")]
        public float scale = 1f;
        [Tooltip("Lifts the sprite so its feet stand on the ground point.")]
        public float yOffset = 0.35f;
        public bool HasFrames => idle != null && idle.Length > 0;
    }

    /// <summary>
    /// Every number of the Goblinler document: stat blocks, the level roll and the Weight of Time, tints, the
    /// spawn ring, wandering groups and their make-up, raids, camps, bone loot, the Last Judgement and the Mother of
    /// the Red Lake. One asset (Assets/Data/Goblins/GoblinSettings.asset), tunable in the Inspector.
    /// </summary>
    [CreateAssetMenu(fileName = "GoblinSettings", menuName = "King of Nothing/Goblins/Goblin Settings")]
    public class GoblinSettings : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Goblins/GoblinSettings.asset";

        public List<GoblinStatBlock> stats = DefaultStats();
        public List<GoblinLook> looks = new List<GoblinLook>();
        [Tooltip("The dynamite stick thrown by dynamite goblins.")]
        public Sprite dynamiteSprite;
        [Tooltip("Goblin house and watchtower of the camps (Goblin_House.png, Wood_Tower; tinted dark bone).")]
        public KingOfNothing.World.SpawnableDefinition houseDefinition;
        public KingOfNothing.World.SpawnableDefinition towerDefinition;
        [Tooltip("What stays of a fallen house / watchtower (Goblin_House_Destroyed, Wood_Tower_Destroyed). Empty = nothing stays.")]
        public Sprite houseRuin;
        public Sprite towerRuin;

        [Header("Strength")]
        [Tooltip("Every goblin's health and blows are multiplied by this (0.75 = a quarter weaker).")]
        [Range(0.1f, 2f)] public float strength = 0.75f;
        [Tooltip("No wandering groups, camp raids or Mother's raids before this game day (35 = the first two seasons).")]
        public int peaceDays = 35;

        [Header("Level (1d20 + Weight of Time)")]
        [Tooltip("Weight of Time: +1 to the level roll every this many game days (max +5).")]
        public int weightOfTimeDays = 15;
        public int weightOfTimeMax = 5;
        [Tooltip("Upper d20 bound of levels I, II, III, IV (above: V).")]
        public int levelI = 6, levelII = 12, levelIII = 16, levelIV = 19;
        [Tooltip("HP dice added per level above I (d10s).")]
        public int healthDicePerLevel = 2;

        [Header("Looks")]
        [Tooltip("Body tints rolled at birth (1d10: 1-3 base, 4-5 Swamp, 6-7 Moss, 8 Olive, 9 Earth, 10 Ash green).")]
        public Color[] tints =
        {
            Color.white, new Color(0.369f, 0.478f, 0.227f), new Color(0.467f, 0.537f, 0.294f), new Color(0.49f, 0.482f, 0.243f),
            new Color(0.478f, 0.361f, 0.227f), new Color(0.353f, 0.4f, 0.314f),
        };
        public Vector2 sizeRange = new Vector2(0.9f, 1.1f);
        [Tooltip("Every goblin is drawn at x1 (the rolled size and the size of its kind are not shown; gifts still change it).")]
        public bool sameSizeForAll = true;
        public Color motherChildTint = new Color(0.702f, 0.255f, 0.184f);
        [Tooltip("Goblins drawn with pictures keep the pictures' original colours (the tints above colour only placeholder squares).")]
        public bool originalColors = true;

        [Header("Behaviour")]
        [Tooltip("Seconds without fighting before regeneration starts.")]
        public float regenDelay = 30f;
        [Tooltip("A goblin flees below this share of its health (unless a Gift decides otherwise).")]
        [Range(0f, 1f)] public float fleeHealthShare = 0.2f;
        [Tooltip("Base walk speed of a villager with Walk 10 (cells / s at x1).")]
        public float baseWalkSpeed = 2.4f;
        [Tooltip("Goblin village: radius of the circle the houses stand in = base + perHouse x sqrt(houses) cells; at least this many cells between two houses.")]
        public float campRadiusBase = 4f;
        public float campRadiusPerHouse = 2.2f;
        public float campHouseGap = 3f;
        [Tooltip("Watchtowers stand anywhere in the village circle widened by this many cells, at least campTowerGap cells from the other houses and towers.")]
        public float campTowerExtraRadius = 2f;
        public float campTowerGap = 3f;
        [Tooltip("Height of the watchtower's deck above its foot (world units): the watchers stand there. Spread = distance between two watchers side by side.")]
        public float towerPerchHeight = 1.8f;
        public float towerPerchSpread = 0.5f;
        [Tooltip("Swamp and other slow ground: 0 = goblins slow down exactly like people, 1 = not at all. 0.35 = a little less than people.")]
        [Range(0f, 1f)] public float swampEase = 0.35f;
        [Tooltip("Torch goblin: chance per hit to set a building / tree / bush alight; burn save DC.")]
        [Range(0f, 1f)] public float torchIgnite = 0.15f;
        [Tooltip("A flammable building surely catches fire with the torch blow that takes it below this share of its health.")]
        [Range(0f, 1f)] public float torchIgniteBelow = 0.5f;
        public int torchBurnDC = 12;
        [Tooltip("Seconds a torch stays out after the goblin stepped into water.")]
        public float torchWaterSeconds = 30f;
        [Tooltip("Dynamite: throw DC and bonus (a miss lands a cell off), blast save DC, fuse dice.")]
        public int throwDC = 10;
        public int throwBonus = 5;
        public int dynamiteSaveDC = 13;
        public DiceSpec fuse = new DiceSpec(1, 4, 1);
        public float towerRange = 8f;
        public float towerPerception = 12f;
        [Tooltip("TNT: blast dice per level step, save DC, stun after a blast.")]
        public int tntSaveDC = 14;
        public float tntStunSeconds = 3f;

        [Header("Wandering groups")]
        [Tooltip("Spawn ring around the nearest player unit or building (cells).")]
        public float ringMin = 40f;
        public float ringMax = 70f;
        public int maxGroups = 5;
        [Tooltip("Days between new groups.")]
        public float groupEveryDays = 3f;
        public DiceSpec groupSize = new DiceSpec(1, 10, 0);
        [Tooltip("Groups grow by one every this many days (max).")]
        public int groupGrowthDays = 30;
        public int groupGrowthMax = 3;
        [Tooltip("Make-up of a wandering group (d20: normal / torch / dynamite / TNT upper bounds).")]
        public Vector3Int wanderingMix = new Vector3Int(9, 13, 17);
        [Tooltip("Camp raid make-up (%): normal, torch, dynamite (rest TNT).")]
        public Vector3 campRaidMix = new Vector3(40, 25, 20);
        [Tooltip("Mother's Children make-up (%).")]
        public Vector3 motherChildMix = new Vector3(50, 20, 15);
        [Tooltip("Roadside Trust convoys draw groups this much more.")]
        public float convoyAttraction = 1.5f;

        [Header("Camps (Kamp / Oba / Büyük Oba)")]
        public float campMaterializeDistance = 60f;
        public float campSleepDistance = 100f;
        public float campHouseEveryDays = 15f;
        public int obaAtHouses = 6;
        public int greatObaAtHouses = 12;
        public int maxHouses = 20;
        public float obaRaidEveryDays = 5f;
        public float greatObaRaidEveryDays = 4f;
        [Range(0f, 1f)] public float raidShare = 0.25f;
        public DiceSpec houseHealth = new DiceSpec(10, 20, 100);
        public DiceSpec towerHealth = new DiceSpec(8, 20, 80);
        public DiceSpec goldPerHouse = new DiceSpec(1, 10, 0);
        public DiceSpec goldPerHouseGreat = new DiceSpec(2, 10, 0);
        [Tooltip("Great Chief: goblins within this many cells save better.")]
        public float greatChiefAuraRadius = 6f;
        public int greatChiefAuraSave = 2;

        [Header("Last Judgement")]
        public DiceSpec judgementHealth = new DiceSpec(18, 100, 0);
        public DiceSpec guardPool = new DiceSpec(8, 100, 0);
        public DiceSpec shieldDays = new DiceSpec(1, 7, 0);
        public float oldBloodPerDay = 100f;
        [Tooltip("Every 10 days: HP +10%, damage +6%; every 35 days: AC and hit +1.")]
        public float judgementHealthPer10 = 0.1f;
        public float judgementDamagePer10 = 0.06f;
        public int judgementArmorEveryDays = 35;
        public float edictWhisperRadius = 8f;
        public float edictWhisperMood = -5f;

        [Header("Mother of the Red Lake")]
        public DiceSpec motherHealth = new DiceSpec(20, 100, 0);
        public float motherPerSatiation = 0.05f;
        public float motherMaxScale = 2.5f;
        public float motherChaseCells = 15f;
        public int motherArmsAt = 5, motherWaveAt = 15, motherShadowAt = 30;
        public float motherArmsSeconds = 6f;
        public DiceSpec motherArmsDamage = new DiceSpec(3, 8, 6);
        public int motherArmsDC = 15;
        public float motherWaveSeconds = 20f;
        public float motherShadowDays = 5f;
        public int motherShadowGroup = 8;
        public int childrenMarchAt = 6;

        [Header("Card")]
        [Tooltip("Game hours the card of a dead goblin can still be opened.")]
        public float deadCardHours = 1f;

        [SerializeField, HideInInspector] int dataVersion;

        public GoblinStatBlock Stats(GoblinType type)
        {
            foreach (var s in stats) if (s != null && s.type == type) return s;
            foreach (var s in DefaultStats()) if (s.type == type) return s;
            return new GoblinStatBlock { type = type };
        }

        public GoblinLook Look(GoblinType type)
        {
            // chiefs and Mother's Children look like normal goblins; LJ is a normal goblin x1.4
            foreach (var l in looks) if (l != null && l.type == type && l.HasFrames) return l;
            return null;
        }

        public static List<GoblinStatBlock> DefaultStats() => new List<GoblinStatBlock>
        {
            new GoblinStatBlock { type = GoblinType.Normal, typeName = "Yumruklu Goblin", health = new DiceSpec(6, 10, 6), armorClass = 12, hitBonus = 4,
                damage = new DiceSpec(2, 6, 3), interval = 0.9f, save = 2, speed = 1.1f, perception = 8f, buildingMultiplier = 0.5f, placeholderId = PH.Goblin },
            new GoblinStatBlock { type = GoblinType.Torch, typeName = "Meşaleli Goblin", health = new DiceSpec(5, 10, 5), armorClass = 12, hitBonus = 3,
                damage = new DiceSpec(2, 6, 2), interval = 1.3f, save = 1, speed = 1.2f, perception = 8f, buildingMultiplier = 1.5f, placeholderId = PH.Goblin },
            new GoblinStatBlock { type = GoblinType.Dynamite, typeName = "Dinamit Atan", health = new DiceSpec(4, 10, 4), armorClass = 13, hitBonus = 5,
                damage = new DiceSpec(3, 6, 0), interval = 2f, save = 2, speed = 0.9f, perception = 9f, buildingMultiplier = 2f, range = 6f, placeholderId = PH.Goblin },
            new GoblinStatBlock { type = GoblinType.TNT, typeName = "TNT Goblini", health = new DiceSpec(14, 10, 28), armorClass = 11, hitBonus = 0,
                damage = new DiceSpec(5, 10, 0), interval = 3f, save = 1, speed = 1f, perception = 8f, buildingMultiplier = 2f, damagePerLevel = 3, placeholderId = PH.Goblin },
            new GoblinStatBlock { type = GoblinType.Baby, typeName = "Yavru Goblin", health = new DiceSpec(2, 10, 0), armorClass = 12, hitBonus = 4,
                damage = new DiceSpec(1, 6, 1), interval = 0.8f, save = 0, speed = 1.2f, perception = 6f, buildingMultiplier = 1f, maxLevel = 4, halfLevel = true,
                regenHalf = true, canCarryGifts = false, boneChance = 0.2f, skullChance = 0f, placeholderId = PH.GoblinBaby, scale = 0.55f },
            new GoblinStatBlock { type = GoblinType.HalfTransformed, typeName = "Yarı Dönüşmüş", health = new DiceSpec(4, 10, 4), armorClass = 11, hitBonus = 3,
                damage = new DiceSpec(1, 8, 2), interval = 1.1f, save = 1, speed = 0.9f, perception = 8f, buildingMultiplier = 1f, hasLevel = false,
                regenHalf = true, canCarryGifts = false, boneChance = 0f, skullChance = 0f, placeholderId = PH.HalfTransformed },
            new GoblinStatBlock { type = GoblinType.CampChief, typeName = "Oba Başı", health = new DiceSpec(10, 10, 6), armorClass = 12, hitBonus = 4,
                damage = new DiceSpec(2, 6, 3), interval = 0.9f, save = 2, speed = 1.1f, perception = 8f, buildingMultiplier = 0.5f, boneChance = 1f, skullChance = 1f,
                placeholderId = PH.CampChief, scale = 1.15f },
            new GoblinStatBlock { type = GoblinType.GreatChief, typeName = "Büyük Şef", health = new DiceSpec(14, 10, 6), armorClass = 12, hitBonus = 5,
                damage = new DiceSpec(2, 6, 3), interval = 0.9f, save = 2, speed = 1.1f, perception = 8f, buildingMultiplier = 0.5f, boneChance = 1f, skullChance = 1f,
                placeholderId = PH.GreatChief, scale = 1.25f },
            new GoblinStatBlock { type = GoblinType.LastJudgement, typeName = "Son Yargı", health = new DiceSpec(18, 100, 0), armorClass = 13, hitBonus = 5,
                damage = new DiceSpec(2, 6, 3), interval = 1.5f, save = 6, speed = 0.4f, perception = 0f, buildingMultiplier = 1f, reach = 2f, hasLevel = false,
                canCarryGifts = false, boneChance = 0f, skullChance = 0f, placeholderId = PH.LastJudgement, scale = 1.4f },
            new GoblinStatBlock { type = GoblinType.Mother, typeName = "Kızıl Gölün Anası", health = new DiceSpec(20, 100, 0), armorClass = 14, hitBonus = 8,
                damage = new DiceSpec(4, 12, 6), interval = 2f, save = 6, speed = 0.5f, perception = 15f, buildingMultiplier = 1f, reach = 2f, hasLevel = false,
                canCarryGifts = false, boneChance = 0f, skullChance = 0f, placeholderId = PH.Mother, scale = 1f },
            new GoblinStatBlock { type = GoblinType.ChainGuard, typeName = "Zincir Muhafızı", health = new DiceSpec(8, 100, 0), armorClass = 16, hitBonus = 5,
                damage = new DiceSpec(1, 10, 5), interval = 1.2f, save = 3, speed = 0.4f, perception = 4f, buildingMultiplier = 1f, reach = 1.5f, hasLevel = false,
                canCarryGifts = false, boneChance = 0f, skullChance = 0f, placeholderId = PH.ChainGuard, scale = 1f },
        };

        static GoblinSettings fallback;

        public static GoblinSettings Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<GoblinSettings>();
                    fallback.name = "GoblinSettings (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        public static GoblinSettings Current
        {
            get
            {
                var map = KingOfNothing.World.MapData.Instance;
                var s = map != null ? map.Gameplay.goblins : null;
                return s != null ? s : Fallback;
            }
        }

#if UNITY_EDITOR
        public int EditorDataVersion
        {
            get => dataVersion;
            set => dataVersion = value;
        }
#endif
    }
}
