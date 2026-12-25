using System.Collections.Generic;
using KingOfNothing.Lore;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// Names (Turkish) and placeholder ids of the small things a villager carries in the two inventory slots: special
    /// items (scroll, Ancient Inscription, nectar, water bucket, Ancient Book) and item definitions (seed, gold coin,
    /// small bone...). Looks definitions up by asset name among the definitions the settings know.
    /// </summary>
    public static class ItemNames
    {
        static readonly Dictionary<string, SpawnableDefinition> cache = new Dictionary<string, SpawnableDefinition>();
        static int cacheFrame = -1;

        public static string NectarName(NectarKind kind)
        {
            switch (kind)
            {
                case NectarKind.Work: return "Çalışma Nektarı";
                case NectarKind.Step: return "Adım Nektarı";
                case NectarKind.Defense: return "Savunma Nektarı";
                case NectarKind.Attack: return "Saldırı Nektarı";
                default: return "Bilgi Nektarı";
            }
        }

        public static string NectarPlaceholder(NectarKind kind)
        {
            switch (kind)
            {
                case NectarKind.Work: return PH.NectarWork;
                case NectarKind.Step: return PH.NectarStep;
                case NectarKind.Defense: return PH.NectarDefense;
                case NectarKind.Attack: return PH.NectarAttack;
                default: return PH.NectarKnowledge;
            }
        }

        public static string Of(InventoryItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.id)) return "";
            switch (item.id)
            {
                case ItemIds.Scroll: return $"Parşömen No.{item.scroll}";
                case ItemIds.Inscription:
                {
                    var stat = ScrollDatabase.InscriptionStat(item.scroll);
                    return stat.HasValue ? $"Kadim Yazıt ({StatInfo.Name(stat.Value)})" : "Kadim Yazıt";
                }
                case ItemIds.Nectar: return NectarName((NectarKind)item.kind);
                case ItemIds.WaterBucket: return "Su Kovası";
            }
            var def = Definition(item.id);
            string name = def != null ? def.DisplayName : item.id;
            return item.Count > 1 ? $"{name} ×{item.Count}" : name;
        }

        /// <summary>Placeholder id of an inventory item (for the book's slot picture), or null.</summary>
        public static string PlaceholderOf(InventoryItem item)
        {
            if (item == null) return null;
            switch (item.id)
            {
                case ItemIds.Scroll: return PH.ScrollWritten;
                case ItemIds.Inscription: return PH.ScrollUnworn;
                case ItemIds.Nectar: return NectarPlaceholder((NectarKind)item.kind);
                case ItemIds.WaterBucket: return PH.WaterBucket;
            }
            var def = Definition(item.id);
            return def != null && def.UsesPlaceholder ? def.PlaceholderId : null;
        }

        /// <summary>The picture of an item: its own sprite, else its placeholder's picture (null for a bare square).</summary>
        public static Sprite PictureOf(SpawnableDefinition def)
        {
            if (def == null) return null;
            if (def.PreviewSprite != null) return def.PreviewSprite;
            if (string.IsNullOrEmpty(def.PlaceholderId)) return null;
            var entry = PlaceholderCatalog.Current.Get(def.PlaceholderId);
            if (entry == null || !entry.HasAsset) return null;
            return entry.sprite != null ? entry.sprite : entry.frames[0];
        }

        static readonly Dictionary<Color32, Sprite> squares = new Dictionary<Color32, Sprite>();

        /// <summary>
        /// What a character holds above his head for an item: its picture, or for an item that has only its
        /// placeholder yet (bread...) a small square in the placeholder's colour.
        /// </summary>
        public static Sprite HeldPicture(SpawnableDefinition def)
        {
            var picture = PictureOf(def);
            if (picture != null || def == null || string.IsNullOrEmpty(def.PlaceholderId)) return picture;
            var entry = PlaceholderCatalog.Current.Get(def.PlaceholderId);
            if (entry == null) return null;
            Color32 c = entry.color;
            if (squares.TryGetValue(c, out var sq) && sq != null) return sq;
            var tex = new Texture2D(12, 12, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            var px = new Color32[144];
            var dark = new Color32((byte)(c.r * 0.45f), (byte)(c.g * 0.45f), (byte)(c.b * 0.45f), 255);
            for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
                px[x + y * 12] = x == 0 || y == 0 || x == 11 || y == 11 ? dark : new Color32(c.r, c.g, c.b, 255);
            tex.SetPixels32(px);
            tex.Apply(false);
            sq = Sprite.Create(tex, new Rect(0, 0, 12, 12), new Vector2(0.5f, 0.5f), 32f);
            sq.hideFlags = HideFlags.DontSave;
            squares[c] = sq;
            return sq;
        }

        /// <summary>The item a carried work load stands for (meat of a hunt, cooked meat, bread, wheat...), or null.</summary>
        public static SpawnableDefinition ForResource(ResourceType resource)
        {
            var c = CharacterSettings.Current;
            switch (resource)
            {
                case ResourceType.Meat: return c.rawMeat;
                case ResourceType.CookedMeat: return c.cookedMeat;
                case ResourceType.Bread: return c.bread;
                case ResourceType.Wheat: return c.grain;
                case ResourceType.WheatSeed: return c.seed;
                case ResourceType.Bone: return c.smallBone;
                case ResourceType.Wood: return c.wood;
                case ResourceType.Gold: return c.goldOre;
                default: return null;
            }
        }

        public static Sprite SpriteOf(InventoryItem item)
        {
            var def = item != null ? Definition(item.id) : null;
            return def != null ? def.PreviewSprite : null;
        }

        public static SpawnableDefinition Definition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cacheFrame < 0 || cache.Count == 0 || (!filledWithMap && MapData.Instance != null && MapData.Instance.IsReady)) Fill();
            if (cache.TryGetValue(id, out var d)) return d;
            // Every other spawnable the world knows (developer palette, build menu): picked-up piles of any item
            var generator = StartingPartySpawner.Instance != null ? StartingPartySpawner.Instance.Generator : null;
            var found = generator != null ? generator.FindSpawnable(id) : null;
            if (found != null) cache[id] = found;
            return found;
        }

        static bool filledWithMap;

        static void Fill()
        {
            cache.Clear();
            cacheFrame = Time.frameCount;
            var c = CharacterSettings.Current;
            Add(c.rawMeat); Add(c.cookedMeat); Add(c.masterMeat); Add(c.bread); Add(c.rawFish); Add(c.cookedFish);
            Add(c.vegetable); Add(c.grain); Add(c.seed); Add(c.smallBone); Add(c.skull);
            Add(c.torchUnlit); Add(c.torch); Add(c.torchBurned); Add(c.berry);
            Add(c.wood); Add(c.stone); Add(c.goldOre);
            var map = MapData.Instance;
            filledWithMap = map != null && map.IsReady;
            if (map != null && map.Gameplay != null)
            {
                Add(map.Gameplay.goldCoin);
                foreach (var d in map.Gameplay.resourceBarItems) Add(d);
            }
        }

        static void Add(SpawnableDefinition d)
        {
            if (d != null && !cache.ContainsKey(d.name)) cache[d.name] = d;
        }
    }
}
