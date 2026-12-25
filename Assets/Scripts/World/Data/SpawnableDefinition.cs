using System;
using System.Collections.Generic;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World
{
    /// <summary>What an object leaves on the ground when it is broken (or gives when it is collected).</summary>
    [Serializable]
    public class DropEntry
    {
        [Tooltip("The item (an object asset, e.g. Wood Resource, Gold Resource, Rock).")]
        public SpawnableDefinition item;
        [Min(0)] public int amount = 1;
        [Tooltip("Chance that this drop happens at all (bones: 0.5 = one bone or nothing).")]
        [Range(0f, 1f)] public float chance = 1f;

        public DropEntry() { }

        public DropEntry(SpawnableDefinition item, int amount, float chance = 1f)
        {
            this.item = item;
            this.amount = amount;
            this.chance = chance;
        }
    }

    /// <summary>The growth stages of one colour of a plant (1Bush1, 1Bush2, 1Bush3...), smallest first.</summary>
    [Serializable]
    public class GrowthLook
    {
        public string name;
        public Sprite[] stages = new Sprite[0];
    }

    /// <summary>
    /// Everything about one kind of map object: its sprites, footprint and gameplay values.
    /// Biomes refer to these from their spawn rules. Either give it sprite frames (the object is built in code)
    /// or a prefab (the prefab is instantiated).
    /// </summary>
    [CreateAssetMenu(fileName = "Spawnable", menuName = "King of Nothing/World/Spawnable Object")]
    public class SpawnableDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] string displayName = "Object";
        [SerializeField] WorldObjectKind kind = WorldObjectKind.Decoration;

        [Header("Visuals")]
        [Tooltip("Sprite or animation frames (left to right, top to bottom).")]
        [SerializeField] Sprite[] frames = new Sprite[0];
        [SerializeField] bool animate = true;
        [Min(0f)] [SerializeField] float animationFps = 10f;
        [Tooltip("Optional prefab. When set it is instantiated instead of building the object from the frames.")]
        [SerializeField] GameObject prefabOverride;
        [Tooltip("Size of the sprite on the map (gold coin: 0.35, so it fits in a pawn's hand).")]
        [Min(0.05f)] [SerializeField] float visualScale = 1f;
        [Tooltip("Colour the sprite is tinted with (cooked meat is the raw meat sprite in brown...).")]
        [SerializeField] Color tint = Color.white;

        [Header("Placement")]
        [Tooltip("Cells covered on the map grid (e.g. a gold mine is 3x2).")]
        [SerializeField] Vector2Int footprint = Vector2Int.one;
        [Tooltip("Transparent space under the visible base of the sprite, in units (pixels / 64).")]
        [SerializeField] float groundInset = 0.3f;
        [Tooltip("Buildings cannot be placed on this object's cells while it exists.")]
        [SerializeField] bool blocksBuilding = true;

        [Header("Movement & collision")]
        [Tooltip("Characters can walk through this object (bushes, grass, bones, the smallest mushroom / stone...). " +
                 "Off = it blocks characters and paths go around it.")]
        [SerializeField] bool walkThrough;
        [Tooltip("Speed multiplier while a character walks through it (bush = 0.7). Only used when Walk Through is on.")]
        [Range(0.05f, 1f)] [SerializeField] float walkThroughSpeed = 1f;
        [Tooltip("Solid part that characters collide with (cells), e.g. only the trunk of a tree. Kept inside the footprint.")]
        [SerializeField] Vector2 hitboxSize = new Vector2(0.6f, 0.4f);
        [Tooltip("Offset (cells) of the hitbox's bottom centre from the object's ground point.")]
        [SerializeField] Vector2 hitboxOffset = new Vector2(0f, -0.1f);
        [Tooltip("Becomes transparent while a character walks through it or stands right behind it.")]
        [SerializeField] bool fadeWhenHidingCharacter = true;
        [Tooltip("Set by the default asset builder once the movement rules above were filled in.")]
        [SerializeField, HideInInspector] bool movementConfigured;

        [Header("Resource (trees, stones, gold...)")]
        [SerializeField] ResourceType resourceType = ResourceType.None;
        [Tooltip("Hit points (characters hit for 10 until stats exist). -1 = cannot be hit: it is collected directly " +
                 "into the inventory (small mushroom, smallest stone, bones, dropped wood / gold...).")]
        [Min(-1)] [SerializeField] int maxHealth = 20;
        [Tooltip("Resource items dropped when depleted (old single value; the Drops list below is what is spawned).")]
        [Min(0)] [SerializeField] int yieldAmount = 1;
        [Tooltip("What falls on the ground when it is broken. For collectable objects (health -1): what collecting gives.")]
        [SerializeField] List<DropEntry> drops = new List<DropEntry>();
        [Tooltip("As a dropped item: how many fit in one pile on the ground (18 wood = a pile of 10 + a pile of 8).")]
        [Min(1)] [SerializeField] int stackSize = 10;
        [Tooltip("Frames used after the object was hit once (gold stones lose their highlight for good). Empty = no change.")]
        [SerializeField] Sprite[] damagedFrames = new Sprite[0];
        [Tooltip("Characters can carry it to another place in Default mode (trees, bushes and other natural objects cannot).")]
        [SerializeField] bool movableByCharacters;
        [Tooltip("Tool (pawn animation) used to work on it. Auto: axe for trees, pickaxe for stones / gold, knife for mushrooms / bushes, hammer for the rest.")]
        [SerializeField] InteractionTool interactionTool = InteractionTool.Auto;
        [Tooltip("Version of the default values written by the asset builder (newer builders update older assets once).")]
        [SerializeField, HideInInspector] int dataVersion;
        [Tooltip("Trees: what remains after the tree is cut (tree1 -> stump1...).")]
        [SerializeField] SpawnableDefinition stump;

        [Header("Food")]
        [Tooltip("Satiety one item gives when eaten (0 = not food).")]
        [Min(0)] [SerializeField] int foodValue;
        [Tooltip("Raw food (raw meat, raw fish): eaten only at 0 satiety (mood loss) or with Iron Stomach (Hunger 10).")]
        [SerializeField] bool rawFood;
        [Tooltip("Raw food: satiety of its cooked version (Iron Stomach eats it at 60% of that: raw meat 39, raw fish 27).")]
        [Min(0)] [SerializeField] int cookedEquivalent;
        [Tooltip("Fresh days before it rots (Zaman 3.8: raw fish 2, raw meat 3, cooked fish 4, cooked meat 5, harvest 6, bread 8). 0 = never.")]
        [Min(0f)] [SerializeField] float freshDays;

        [Header("Growing (plants: stage after stage, one colour per plant)")]
        [Tooltip("The colours of the plant, each with its stages (smallest first). Every plant keeps one colour (by its place). Empty = it does not grow.")]
        [SerializeField] List<GrowthLook> growthLooks = new List<GrowthLook>();
        [Tooltip("Game hours from one stage to the next.")]
        [Min(0.1f)] [SerializeField] float growthStageHours = 24f;
        [Tooltip("Drawn over the last stage while the plant bears (Bush_Berries); empty = it bears nothing.")]
        [SerializeField] Sprite fruitOverlay;
        [Tooltip("Where the fruit picture sits on the plant (world units from the plant picture's middle).")]
        [SerializeField] Vector2 fruitOverlayOffset = new Vector2(0f, 0.05f);
        [Tooltip("What picking the fruit gives, how many, and the game hours on the last stage until it bears (again).")]
        [SerializeField] SpawnableDefinition fruitItem;
        [Min(1)] [SerializeField] int fruitAmount = 3;
        [Min(0.1f)] [SerializeField] float fruitHours = 24f;

        [Header("Light (a torch)")]
        [Tooltip("Light around the object on the ground or in a hand, in cells; 0 = it gives no light.")]
        [Min(0f)] [SerializeField] float lightRadius;
        [SerializeField] Color lightColor = new Color(1f, 0.72f, 0.35f, 0.32f);
        [Tooltip("A light burns out after this many game hours (0 = never) and turns into the item below (a burned torch).")]
        [Min(0f)] [SerializeField] float burnsOutHours;
        [SerializeField] SpawnableDefinition burntInto;

        [Header("Placeholder (missing asset)")]
        [Tooltip("Id in the PlaceholderCatalog. Used while the frames above are empty: the coloured square with its name label.")]
        [SerializeField] string placeholderId;
        [Tooltip("Hit points rolled once when the object is created (Çekirdek Kurallar: tree 8d8+4...). Empty = Max Health.")]
        [SerializeField] KingOfNothing.Core.DiceSpec healthDice;
        [Tooltip("Can catch fire (dry bushes, trees, wooden buildings, fields).")]
        [SerializeField] bool flammable;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Tint => tint;
        public int FoodValue => foodValue;
        public bool IsFood => foodValue > 0;
        public bool IsRawFood => rawFood;
        public int CookedEquivalentValue => cookedEquivalent;
        public float FreshDays => freshDays;
        public bool Spoils => freshDays > 0f;
        public string PlaceholderId => placeholderId;
        public IReadOnlyList<GrowthLook> GrowthLooks => growthLooks;
        public bool Grows => growthLooks != null && growthLooks.Exists(l => l != null && l.stages != null && l.stages.Length > 0);
        public float GrowthStageHours => growthStageHours;
        public Sprite FruitOverlay => fruitOverlay;
        public Vector2 FruitOverlayOffset => fruitOverlayOffset;
        public SpawnableDefinition FruitItem => fruitItem;
        public int FruitAmount => fruitAmount;
        public float FruitHours => fruitHours;
        public bool BearsFruit => fruitOverlay != null && fruitItem != null;
        public float LightRadius => lightRadius;
        public Color LightColor => lightColor;
        public float BurnsOutHours => burnsOutHours;
        public SpawnableDefinition BurntInto => burntInto;
        /// <summary>No sprite yet: drawn as its placeholder square.</summary>
        public bool UsesPlaceholder => !string.IsNullOrEmpty(placeholderId) && (frames == null || frames.Length == 0);
        public KingOfNothing.Core.DiceSpec HealthDice => healthDice;
        public bool Flammable => flammable;

        /// <summary>Hit points of a new object: its dice (rolled once) or the fixed value.</summary>
        public int RollHealth() => healthDice.count > 0 ? Mathf.Max(1, healthDice.Roll()) : maxHealth;

        /// <summary>For definitions made at run time (goblin structures without an asset): name, footprint, placeholder.</summary>
        public void RuntimeSetup(string newName, Vector2Int newFootprint, string newPlaceholderId, WorldObjectKind newKind)
        {
            displayName = newName;
            footprint = newFootprint;
            placeholderId = newPlaceholderId;
            kind = newKind;
            walkThrough = false;
        }
        public WorldObjectKind Kind => kind;
        public Sprite[] Frames => frames;
        public bool Animate => animate;
        public float AnimationFps => animationFps;
        public GameObject PrefabOverride => prefabOverride;
        public float VisualScale => Mathf.Max(0.05f, visualScale);
        public Vector2Int Footprint => new Vector2Int(Mathf.Max(1, footprint.x), Mathf.Max(1, footprint.y));
        public float GroundInset => groundInset;
        public bool BlocksBuilding => blocksBuilding;
        public bool WalkThrough => walkThrough;
        public float WalkThroughSpeed => walkThrough ? Mathf.Clamp(walkThroughSpeed, 0.05f, 1f) : 1f;
        public Vector2 HitboxSize => new Vector2(Mathf.Max(0.05f, hitboxSize.x), Mathf.Max(0.05f, hitboxSize.y));
        public Vector2 HitboxOffset => hitboxOffset;
        public bool FadeWhenHidingCharacter => fadeWhenHidingCharacter;
        public ResourceType ResourceType => resourceType;
        public int MaxHealth => maxHealth;
        /// <summary>Health -1: cannot be hit, collected directly into the inventory.</summary>
        public bool IsCollectable => maxHealth < 0;
        public int YieldAmount => yieldAmount;
        public IReadOnlyList<DropEntry> Drops => drops;
        public int StackSize => Mathf.Max(1, stackSize);
        public Sprite[] DamagedFrames => damagedFrames;
        public bool MovableByCharacters => movableByCharacters;
        public InteractionTool Tool => interactionTool != InteractionTool.Auto ? interactionTool : InteractionTools.ForKind(kind);
        public SpawnableDefinition Stump => stump;
        public Sprite PreviewSprite => frames != null && frames.Length > 0 ? frames[0] : null;

#if UNITY_EDITOR
        /// <summary>Editor-only setup used by the default asset builder.</summary>
        public void EditorSetup(string newDisplayName, WorldObjectKind newKind, Sprite[] newFrames, Vector2Int newFootprint,
            float newGroundInset, bool newAnimate, bool newBlocksBuilding, ResourceType newResource, int newHealth, int newYield)
        {
            displayName = newDisplayName;
            kind = newKind;
            frames = newFrames ?? new Sprite[0];
            footprint = newFootprint;
            groundInset = newGroundInset;
            animate = newAnimate;
            blocksBuilding = newBlocksBuilding;
            resourceType = newResource;
            maxHealth = newHealth;
            yieldAmount = newYield;
        }

        public void EditorSetStump(SpawnableDefinition newStump) => stump = newStump;

        /// <summary>No separate "damaged" pictures (a growing plant shows its stage).</summary>
        public void EditorClearDamagedFrames() => damagedFrames = new Sprite[0];

        public void EditorSetFreshness(float days, int cookedValue)
        {
            freshDays = days;
            cookedEquivalent = cookedValue;
        }

        public void EditorSetPlaceholder(string id) => placeholderId = id;

        public void EditorSetHealthDice(KingOfNothing.Core.DiceSpec dice) => healthDice = dice;

        public void EditorSetFlammable(bool value) => flammable = value;

        public void EditorSetFood(int value, bool raw)
        {
            foodValue = value;
            rawFood = raw;
        }

        public void EditorSetTint(Color color) => tint = color;

        public void EditorSetTool(InteractionTool tool) => interactionTool = tool;

        public void EditorSetVisualScale(float scale) => visualScale = scale;

        public void EditorSetStackSize(int size) => stackSize = Mathf.Max(1, size);

        public void EditorSetMaxHealth(int value) => maxHealth = value;

        /// <summary>Adds a drop unless the item is dropped already (one-off patches of existing assets).</summary>
        public bool EditorAddDrop(DropEntry drop)
        {
            if (drop == null || drop.item == null) return false;
            foreach (var d in drops) if (d != null && d.item == drop.item) return false;
            drops.Add(drop);
            return true;
        }

        /// <summary>Removes the drops that match (an item taken out of the game). Returns how many went.</summary>
        public int EditorRemoveDrops(System.Predicate<DropEntry> match) => drops.RemoveAll(d => d == null || match(d));

        public void EditorSetMovable(bool movable) => movableByCharacters = movable;

        public bool EditorMovementConfigured => movementConfigured;
        public int EditorDataVersion => dataVersion;

        /// <summary>Gameplay values from the design tables (health, drops, stacking, carrying).</summary>
        public void EditorSetGameplay(int version, int newHealth, List<DropEntry> newDrops, int newStackSize, bool newMovable,
            Sprite[] newDamagedFrames)
        {
            dataVersion = version;
            maxHealth = newHealth;
            drops = newDrops ?? new List<DropEntry>();
            stackSize = Mathf.Max(1, newStackSize);
            movableByCharacters = newMovable;
            damagedFrames = newDamagedFrames ?? new Sprite[0];
        }

        public void EditorSetIdentity(string newDisplayName, WorldObjectKind newKind)
        {
            displayName = newDisplayName;
            kind = newKind;
        }

        /// <summary>Marks the version of the defaults written by the asset builder (kon15: 15).</summary>
        public void EditorSetDataVersion(int version) => dataVersion = version;

        public void EditorSetGrowth(List<GrowthLook> looks, float stageHours, Sprite overlay, Vector2 overlayOffset, SpawnableDefinition fruit, int amount, float hours)
        {
            growthLooks = looks ?? new List<GrowthLook>();
            growthStageHours = stageHours;
            fruitOverlay = overlay;
            fruitOverlayOffset = overlayOffset;
            fruitItem = fruit;
            fruitAmount = amount;
            fruitHours = hours;
        }

        public void EditorSetLight(float radius, Color color, float burnHours, SpawnableDefinition burnt)
        {
            lightRadius = radius;
            lightColor = color;
            burnsOutHours = burnHours;
            burntInto = burnt;
        }

        public void EditorSetFrames(Sprite[] newFrames, bool newAnimate)
        {
            frames = newFrames ?? new Sprite[0];
            animate = newAnimate;
        }

        /// <summary>Transparent space under the visible base of the sprite (units, before scaling).</summary>
        public void EditorSetGroundInset(float inset) => groundInset = inset;

        public void EditorSetMovement(bool newWalkThrough, float newSpeed, Vector2 newHitboxSize, Vector2 newHitboxOffset, bool newFade)
        {
            walkThrough = newWalkThrough;
            walkThroughSpeed = newSpeed;
            hitboxSize = newHitboxSize;
            hitboxOffset = newHitboxOffset;
            fadeWhenHidingCharacter = newFade;
            movementConfigured = true;
        }
#endif
    }
}
