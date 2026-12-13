using System.Collections.Generic;
using KingOfNothing.Lore;
using KingOfNothing.Visuals;
using KingOfNothing.World;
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

        public static Sprite SpriteOf(InventoryItem item)
        {
            var def = item != null ? Definition(item.id) : null;
            return def != null ? def.PreviewSprite : null;
        }

        public static SpawnableDefinition Definition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (cacheFrame < 0 || cache.Count == 0) Fill();
            return cache.TryGetValue(id, out var d) ? d : null;
        }

        static void Fill()
        {
            cache.Clear();
            cacheFrame = Time.frameCount;
            var c = CharacterSettings.Current;
            Add(c.rawMeat); Add(c.cookedMeat); Add(c.masterMeat); Add(c.bread); Add(c.rawFish); Add(c.cookedFish);
            Add(c.vegetable); Add(c.fruit); Add(c.grain); Add(c.seed); Add(c.wool); Add(c.smallBone); Add(c.skull);
            Add(c.wood); Add(c.stone); Add(c.goldOre);
            var map = MapData.Instance;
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
