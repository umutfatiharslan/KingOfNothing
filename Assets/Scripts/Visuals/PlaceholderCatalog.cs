using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>Ids of every placeholder square (the assets the project does not have yet).</summary>
    public static class PH
    {
        // Creatures and characters
        public const string Goblin = "goblin";
        public const string GoblinBaby = "goblin_baby";
        public const string CampChief = "goblin_camp_chief";
        public const string GreatChief = "goblin_great_chief";
        public const string LastJudgement = "last_judgement";
        public const string Mother = "mother_red_lake";
        public const string MotherChild = "mother_child";
        public const string PackAnimal = "pack_animal";
        public const string Blindness = "mercy_blindness";
        public const string Deafness = "mercy_deafness";
        public const string Silence = "mercy_silence";
        public const string OldestTale = "oldest_tale";
        public const string Tent = "stray_tent";
        // Things in hands
        public const string FishingRod = "fishing_rod";
        public const string SmallHarp = "small_harp";
        public const string Torch = "hand_torch";
        // Items
        public const string Bread = "item_bread";
        public const string CookedMeat = "item_cooked_meat";
        public const string HearthMeat = "item_hearth_meat";
        public const string RawFish = "item_raw_fish";
        public const string CookedFish = "item_cooked_fish";
        public const string Vegetable = "item_vegetable";
        public const string Fruit = "item_fruit";
        public const string Grain = "item_grain";
        public const string Seed = "item_seed";
        public const string Wool = "item_wool";
        public const string WaterBucket = "item_water_bucket";
        public const string Skull = "item_skull";
        public const string GoldCoin = "item_gold_coin";
        public const string ScrollUnworn = "item_scroll_unworn";
        public const string ScrollWritten = "item_scroll_written";
        public const string ScrollOld = "item_scroll_old";
        public const string NectarWork = "item_nectar_work";
        public const string NectarStep = "item_nectar_step";
        public const string NectarDefense = "item_nectar_defense";
        public const string NectarAttack = "item_nectar_attack";
        public const string NectarKnowledge = "item_nectar_knowledge";
        // Nature and places
        public const string LanternWork = "lantern_work";
        public const string LanternStep = "lantern_step";
        public const string LanternDefense = "lantern_defense";
        public const string LanternAttack = "lantern_attack";
        public const string LanternKnowledge = "lantern_knowledge";
        public const string FruitOnBush = "fruit_on_bush";
        public const string GiantSkull = "giant_skull";
        public const string SealedJar = "sealed_jar";
        public const string SilverWillow = "silver_willow_spring";
        public const string HillOfTheLiving = "hill_of_the_living";
        // Buildings
        public const string Well = "bld_well";
        public const string Field = "bld_field";
        public const string Storage = "bld_storage";
        public const string Fence = "bld_fence";
        public const string Gate = "bld_gate";
        public const string Campfire = "bld_campfire";
        public const string TorchPole = "bld_torch_pole";
        public const string Bakery = "bld_bakery";
        public const string Net = "bld_net";
        public const string HalfTransformed = "half_transformed";
        public const string Merchant = "merchant";
        public const string RedMerchant = "red_merchant";
        public const string ConvoySlave = "convoy_slave";
        public const string Traveller = "escort_traveller";
        public const string Mercenary = "mercenary";
        public const string ChainGuard = "chain_guard";
        public const string GoblinHouse = "goblin_house";
        public const string GoblinTower = "goblin_tower";
        public const string BurntRing = "burnt_ring";
        public const string RedLake = "red_lake";
        public const string Echo = "scream_echo";
        public const string CropGrain = "crop_grain";
        public const string CropVegetable = "crop_vegetable";
        public const string WellBucketHand = "hand_bucket";
        public const string GiantBonePile = "giant_bone_pile";
        public const string SmilingKnight = "smiling_knight";
        public const string BrokenWeapon = "broken_weapon";
        public const string StrayWarrior = "stray_warrior";
        public const string GraveSoil = "grave_soil";
        public const string Ruin = "ruin_building";
        // Speech bubble symbols
        public const string SymBook = "sym_book";
        public const string SymBulb = "sym_bulb";
        public const string SymUp = "sym_up_arrow";
        public const string SymStar = "sym_star";
        public const string SymPen = "sym_pen";
        public const string SymSmile = "sym_smile";
        public const string SymCloud = "sym_dark_cloud";
        public const string SymCheck = "sym_check";
        public const string SymZzz = "sym_zzz";
        public const string SymSnow = "sym_snowflake";
        public const string SymSun = "sym_sun";
        public const string SymRain = "sym_raindrop";
        public const string SymAlert = "sym_exclamation";
        public const string SymHeart = "sym_heart";
        public const string SymBrokenHeart = "sym_broken_heart";
        public const string SymSwords = "sym_crossed_swords";
        public const string SymNote = "sym_note";
        public const string SymCoin = "sym_coin";
        public const string SymAngry = "sym_angry";
        public const string SymQuestion = "sym_question";
        public const string SymCross = "sym_cross";
    }

    /// <summary>
    /// One placeholder: a colored square with its Turkish name written above it. When the real asset arrives it is
    /// assigned here (sprite and optionally animation frames); the square and its label then disappear and every
    /// behaviour of the thing stays as it is.
    /// </summary>
    [Serializable]
    public class PlaceholderEntry
    {
        public string id;
        [Tooltip("Name written on the label (the name used in the design documents).")]
        public string displayName;
        [Tooltip("Colour of the square (the colour label of this placeholder).")]
        public Color color = Color.white;
        [Tooltip("Size of the square in cells (width, height).")]
        public Vector2 size = new Vector2(0.6f, 0.6f);
        [Tooltip("Real asset. Empty = the colored square with its name label.")]
        public Sprite sprite;
        [Tooltip("Optional animation of the real asset (loops).")]
        public Sprite[] frames = new Sprite[0];
        [Min(0.01f)] public float spriteScale = 1f;
        [Tooltip("What the placeholder stands for (for the team).")]
        [TextArea(1, 3)] public string note;

        public bool HasAsset => sprite != null || (frames != null && frames.Length > 0);

        public PlaceholderEntry Clone() => (PlaceholderEntry)MemberwiseClone();
    }

    /// <summary>Every placeholder of the game (Assets/Data/Visuals/PlaceholderCatalog.asset).</summary>
    [CreateAssetMenu(fileName = "PlaceholderCatalog", menuName = "King of Nothing/Visuals/Placeholder Catalog")]
    public class PlaceholderCatalog : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Visuals/PlaceholderCatalog.asset";

        [Tooltip("Size of the label text above the squares.")]
        [Min(0.005f)] public float labelSize = 0.035f;
        public Color labelColor = Color.white;
        [Tooltip("Show the name labels of the squares.")]
        public bool showLabels = true;
        public List<PlaceholderEntry> entries = new List<PlaceholderEntry>();

        static PlaceholderCatalog fallback;
        static Dictionary<string, PlaceholderEntry> defaults;
        Dictionary<string, PlaceholderEntry> lookup;

        public static PlaceholderCatalog Fallback
        {
            get
            {
                if (fallback == null)
                {
                    fallback = CreateInstance<PlaceholderCatalog>();
                    fallback.name = "PlaceholderCatalog (defaults)";
                    fallback.hideFlags = HideFlags.DontSave;
                    fallback.entries = DefaultEntries();
                }
                return fallback;
            }
        }

        public static PlaceholderCatalog Current
        {
            get
            {
                var map = KingOfNothing.World.MapData.Instance;
                var s = map != null ? map.Gameplay.placeholders : null;
                return s != null ? s : Fallback;
            }
        }

        void OnEnable() => lookup = null;
        void OnValidate() => lookup = null;

        /// <summary>The entry of an id (the asset's version, else the built-in default; never null).</summary>
        public PlaceholderEntry Get(string id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, PlaceholderEntry>();
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.id)) lookup[e.id] = e;
            }
            if (id != null && lookup.TryGetValue(id, out var entry)) return entry;
            if (defaults == null)
            {
                defaults = new Dictionary<string, PlaceholderEntry>();
                foreach (var e in DefaultEntries()) defaults[e.id] = e;
            }
            if (id != null && defaults.TryGetValue(id, out var d)) return d;
            return new PlaceholderEntry { id = id, displayName = id ?? "?", color = Color.magenta };
        }

        static PlaceholderEntry E(string id, string name, string hex, float w, float h, string note)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return new PlaceholderEntry { id = id, displayName = name, color = c, size = new Vector2(w, h), note = note };
        }

        /// <summary>The placeholder assignment: Turkish name (label) and colour (colour label) of every missing asset.</summary>
        public static List<PlaceholderEntry> DefaultEntries() => new List<PlaceholderEntry>
        {
            // Creatures and characters
            E(PH.Goblin, "Goblin", "#4C8A3C", 0.7f, 0.9f, "Normal (yumruklu) goblin: yürüme, yumruk, bekleme, ölüm."),
            E(PH.GoblinBaby, "Yavru Goblin", "#6FAE5A", 0.45f, 0.55f, "Normal goblin x0.55."),
            E(PH.CampChief, "Oba Başı", "#3E6E2F", 0.8f, 1.05f, "Normal goblin x1.15."),
            E(PH.GreatChief, "Büyük Şef", "#2F5A24", 0.9f, 1.15f, "Normal goblin x1.25."),
            E(PH.LastJudgement, "Son Yargı", "#5E5A2E", 1.0f, 1.3f, "Normal goblin x1.4, elinde parşömen."),
            E(PH.Mother, "Kızıl Gölün Anası", "#8E2A22", 1.0f, 1.25f, "Normal goblin, Doyum ile büyür (x2.5'e kadar)."),
            E(PH.MotherChild, "Ananın Çocuğu", "#B3412F", 0.7f, 0.9f, "Normal türden Ananın Çocuğu (kızıl ton)."),
            E(PH.PackAnimal, "Yük Hayvanı", "#A08050", 1.1f, 1.0f, "Uzun bacaklı, hörgüçlü, uzun boyunlu yük hayvanı."),
            E(PH.Blindness, "Körlük", "#F7F7F5", 0.7f, 1.0f, "Tanrının Merhameti: saf beyaz, kollar açık."),
            E(PH.Deafness, "Sağırlık", "#D9DDE1", 0.7f, 1.0f, "Tanrının Merhameti: saf beyaz, kollar açık."),
            E(PH.Silence, "Sessizlik", "#EEF0F2", 0.7f, 1.0f, "Tanrının Merhameti: saf beyaz, kollar açık."),
            E(PH.OldestTale, "En Eski Masal", "#FAFAFA", 0.7f, 1.0f, "Saf beyaz Savaşçı."),
            E(PH.Tent, "Çadır", "#8B7355", 1.6f, 1.2f, "Başıboş savaşçıların çadırı."),
            E(PH.Merchant, "Gezgin Tüccar", "#B08A3E", 0.7f, 1.0f, "Köylü, hardal-toprak tonu; yanında yük hayvanı."),
            E(PH.RedMerchant, "Kızıl Tüccar", "#7D1F1F", 0.7f, 1.0f, "Köylü, koyu kızıl; zincirli kafile."),
            E(PH.ConvoySlave, "Köle", "#B9B4AA", 0.65f, 0.95f, "Kafiledeki soluk köylüler."),
            E(PH.Traveller, "Yolcu", "#9C8F7A", 0.7f, 1.0f, "Yoldaki Emanet: kervan ya da önemli kişi."),
            E(PH.Mercenary, "Paralı Asker", "#6E7178", 0.7f, 1.0f, "Asker, gri-çelik tonu."),
            E(PH.HalfTransformed, "Yarı Dönüşmüş", "#7FA36B", 0.7f, 1.0f, "Köylü, yeşilimsi deri; çalışırken alet, saldırırken kılıç."),
            E(PH.ChainGuard, "Zincir Muhafızı", "#6E7378", 0.75f, 1.05f, "Son Yargı'nın deli mızraklı muhafızı (soluk demir)."),
            E(PH.GoblinHouse, "Goblin Evi", "#5A4A3A", 2.0f, 1.6f, "Çamur ve kemikten ev (yedek: Goblin_House.png koyu kemik tonu)."),
            E(PH.GoblinTower, "Gözcü Kulesi", "#5A4A3A", 1.2f, 2.6f, "Ağaç gövdesi gözcü kulesi, tepesinde küçük ateş."),
            E(PH.BurntRing, "Yanık Halka", "#2E2A26", 3.0f, 0.3f, "Yok edilen obanın kalıntısı."),
            E(PH.RedLake, "Kızıl Göl", "#7A1E1E", 6.0f, 1.0f, "Bataklığın ortasında kan rengi su."),
            E(PH.Echo, "Yankı", "#6A6A7A", 1.0f, 1.0f, "İlk Ölümün Çığlığı işareti."),
            // In hands
            E(PH.FishingRod, "Olta", "#8B5A2B", 0.12f, 0.6f, "Olta ve balık tutma animasyonu."),
            E(PH.SmallHarp, "Küçük Arp", "#D4AF37", 0.3f, 0.35f, "Ozan'ın küçük arpı ve çalma animasyonu."),
            E(PH.Torch, "Meşale", "#E07A2A", 0.12f, 0.45f, "Ateş Taşıyıcının elindeki meşale."),
            // Items
            E(PH.Bread, "Ekmek", "#D9A05B", 0.45f, 0.3f, "Standart öğün."),
            E(PH.CookedMeat, "Pişmiş Et", "#A0522D", 0.45f, 0.35f, "Fırında pişmiş et."),
            E(PH.HearthMeat, "Ocak Ustası Eti", "#D98C3A", 0.45f, 0.35f, "Pişmiş et + sıcak ton."),
            E(PH.RawFish, "Çiğ Balık", "#7FA7C9", 0.5f, 0.25f, "Tutulan balık."),
            E(PH.CookedFish, "Pişmiş Balık", "#C98A5A", 0.5f, 0.25f, "Fırında pişmiş balık."),
            E(PH.Vegetable, "Sebze", "#7BB661", 0.4f, 0.4f, "Tarla ve yabani sebze ürünü."),
            E(PH.Fruit, "Meyve", "#E0703A", 0.35f, 0.35f, "Meyve çalısı ürünü."),
            E(PH.Grain, "Tahıl", "#E8C95A", 0.4f, 0.45f, "Tahıl ekini (fırında ekmek olur)."),
            E(PH.Seed, "Tohum", "#9C7A3C", 0.3f, 0.25f, "Tarla tohumu."),
            E(PH.Wool, "Yün", "#EDE6D6", 0.4f, 0.3f, "Tüccar malı."),
            E(PH.WaterBucket, "Su Kovası", "#4A90D9", 0.3f, 0.35f, "Sulama ve yangın söndürme."),
            E(PH.Skull, "Kafatası", "#E6DFC8", 0.4f, 0.35f, "Taşınabilir kafatası (kırılır, Can XP)."),
            E(PH.GoldCoin, "Altın", "#FFD700", 0.3f, 0.3f, "Altın para (para birimi)."),
            E(PH.ScrollUnworn, "Yıpranmamış Parşömen", "#F3E9D2", 0.35f, 0.45f, "Kağıt 1: yıpranmamış."),
            E(PH.ScrollWritten, "Yazılı Parşömen", "#E3D3A8", 0.35f, 0.45f, "Kağıt 2: yazılı."),
            E(PH.ScrollOld, "Çok Eski Parşömen", "#BFA77A", 0.35f, 0.45f, "Kağıt 3: çok eski."),
            E(PH.NectarWork, "Çalışma Nektarı", "#E2A33B", 0.25f, 0.3f, "Gece Kandili özü."),
            E(PH.NectarStep, "Adım Nektarı", "#7BC67E", 0.25f, 0.3f, "Gece Kandili özü."),
            E(PH.NectarDefense, "Savunma Nektarı", "#8FB3D9", 0.25f, 0.3f, "Gece Kandili özü."),
            E(PH.NectarAttack, "Saldırı Nektarı", "#D9534F", 0.25f, 0.3f, "Gece Kandili özü."),
            E(PH.NectarKnowledge, "Bilgi Nektarı", "#9B7FD1", 0.25f, 0.3f, "Gece Kandili özü."),
            // Nature and places
            E(PH.LanternWork, "Gece Kandili", "#E2A33B", 0.35f, 0.5f, "Çiçek 1 (Çalışma özü rengi); gece parlar."),
            E(PH.LanternStep, "Gece Kandili", "#7BC67E", 0.35f, 0.5f, "Çiçek 2 (Adım özü rengi); gece parlar."),
            E(PH.LanternDefense, "Gece Kandili", "#8FB3D9", 0.35f, 0.5f, "Çiçek 3 (Savunma özü rengi); gece parlar."),
            E(PH.LanternAttack, "Gece Kandili", "#D9534F", 0.35f, 0.5f, "Çiçek 4 (Saldırı özü rengi); gece parlar."),
            E(PH.LanternKnowledge, "Gece Kandili", "#9B7FD1", 0.35f, 0.5f, "Çiçek 5 (Bilgi özü rengi); gece parlar."),
            E(PH.FruitOnBush, "Meyve", "#E0703A", 0.25f, 0.25f, "Olgun meyve çalısının meyveleri."),
            E(PH.GiantSkull, "Dev Kafatası", "#E6DFC8", 3.0f, 2.6f, "8-10 köylü boyunda kafatası (taşınamaz)."),
            E(PH.SealedJar, "Mühürlü Küp", "#4A3A2A", 0.7f, 0.9f, "Ağzı katranlı koyu toprak küp."),
            E(PH.SilverWillow, "Gümüş Söğütlü Pınar", "#C7CED6", 3.0f, 3.0f, "Keşif bölgesi."),
            E(PH.HillOfTheLiving, "Yaşayanların Tepesi", "#5E7A4A", 6.0f, 4.0f, "Sarmaşıklı, nefes alan tepe."),
            // Buildings
            E(PH.Well, "Kuyu", "#4F6D8C", 1.0f, 1.0f, "Su: yangın söndürme ve sulama."),
            E(PH.Field, "Tarla", "#8B6B3E", 3.0f, 3.0f, "Büyüme evreleri: sürülmüş, filiz, olgun, kurumuş, karlı."),
            E(PH.Storage, "Depo", "#8D6E4C", 2.0f, 1.6f, "Erzak ve malzeme deposu."),
            E(PH.Fence, "Çit", "#A0784A", 1.0f, 0.7f, "Herkesi durdurur; koyun ağılı."),
            E(PH.Gate, "Kapı", "#C49A5A", 1.0f, 0.8f, "Köylüler geçer, hayvanlar geçemez."),
            E(PH.Campfire, "Kamp Ateşi", "#C8602A", 0.9f, 0.5f, "3 hücre ışık ve ısı."),
            E(PH.TorchPole, "Meşale Direği", "#6B4A2A", 0.25f, 1.4f, "3 hücre ışık, 1 hücre ısı."),
            E(PH.Bakery, "Fırın", "#B5651D", 2.0f, 1.8f, "Ekmek, pişmiş et ve balık, altın eritme; içi ısı kaynağı."),
            E(PH.Net, "Ağ", "#7A8A9A", 0.9f, 0.5f, "Ağ ve Kanca (Balıkçılık 20)."),
            E(PH.CropGrain, "Tahıl Ekini", "#6FA35A", 2.6f, 0.9f, "Tarladaki tahıl: filiz, büyüyen, olgun (altın), kurumuş, karlı."),
            E(PH.CropVegetable, "Sebze Ekini", "#4F8F3A", 2.6f, 0.7f, "Tarladaki sebze: filiz, büyüyen, olgun, kurumuş, karlı."),
            E(PH.WellBucketHand, "Su Kovası", "#4A90D9", 0.22f, 0.26f, "Köylünün elindeki kova."),
            E(PH.GiantBonePile, "Dev Kemik Yığını", "#E3DCC6", 2.4f, 1.2f, "Taşınamaz; yerinde kırılır."),
            E(PH.SmilingKnight, "Gülümseyen Şövalye", "#8A7F72", 0.75f, 1.05f, "Asker, soluk gri-pas tonu; sırtında kırık silahlar."),
            E(PH.BrokenWeapon, "Kırık Silah", "#7A776E", 0.15f, 0.7f, "Düello yerinde toprağa eğik saplanmış kırık silah."),
            E(PH.StrayWarrior, "Başıboş Savaşçı", "#A0896B", 0.7f, 1.0f, "Asker, soluk kahverengi ton (kampta)."),
            E(PH.GraveSoil, "Mezar Toprağı", "#4E3B2C", 0.8f, 0.25f, "Kırılan küpten dökülen toprak."),
            E(PH.Ruin, "Harabe", "#9A968E", 2.0f, 1.8f, "Terk edilmiş krallığın yıkık binası (yedek: bina asset'i soluk gri)."),
            // Speech bubble symbols
            E(PH.SymBook, "Kitap", "#8B5A2B", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymBulb, "Ampul", "#FFE066", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymUp, "Yukarı Ok", "#6FCF6F", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymStar, "Yıldız", "#FFD700", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymPen, "Kalem", "#3A3A3A", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymSmile, "Gülen Yüz", "#FFD24D", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymCloud, "Kara Bulut", "#4A4A5A", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymCheck, "Tik", "#3FAF4F", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymZzz, "Zzz", "#7F8FBF", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymSnow, "Kar Tanesi", "#BFE3FF", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymSun, "Güneş", "#FFB300", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymRain, "Yağmur Damlası", "#4A90D9", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymAlert, "Ünlem", "#E53935", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymHeart, "Kalp", "#E0436B", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymBrokenHeart, "Kırık Kalp", "#9E2F4A", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymSwords, "Çapraz Kılıçlar", "#9E9E9E", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymNote, "Nota", "#6A5ACD", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymCoin, "Altın Para", "#FFD700", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymAngry, "Kızgın Yüz", "#D84315", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymQuestion, "Soru İşareti", "#5C6BC0", 0.22f, 0.22f, "Balon simgesi."),
            E(PH.SymCross, "Çarpı", "#7C8463", 0.22f, 0.22f, "Balon simgesi (bozuk yemek)."),
        };

#if UNITY_EDITOR
        /// <summary>Adds the missing default entries (existing entries and their assigned sprites stay).</summary>
        public int EditorAddMissingDefaults()
        {
            int added = 0;
            foreach (var d in DefaultEntries())
            {
                if (entries.Exists(e => e != null && e.id == d.id)) continue;
                entries.Add(d);
                added++;
            }
            lookup = null;
            return added;
        }
#endif
    }
}
