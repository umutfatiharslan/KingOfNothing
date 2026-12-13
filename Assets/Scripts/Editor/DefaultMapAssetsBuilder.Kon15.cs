using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
using KingOfNothing.Goblins;
using KingOfNothing.Special;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon15 (the fourteen design documents): the new items (bread, fish, harvest, grain, seed, wool, bones, scroll...),
    /// Turkish names of every object and building, food values and fresh days, health dice and flammable flags, fruit
    /// bushes and wild vegetables, the new buildings (Kuyu, Tarla, Depo, Çit, Kapı, Kamp Ateşi, Meşale Direği), the
    /// bakery's recipes, the Kukla, the five player colours of buildings and units, the rule assets (World Rules,
    /// Placeholder Catalog, Effect Library, Goblin Settings, Special Settings) and the goblin sprite sheets. Applied once
    /// per asset (data version 15); values tuned in the Inspector afterwards are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const int Kon15Version = 15;
        static readonly string[] PlayerColorFolders = { "Blue", "Red", "Purple", "Yellow", "Black" };
        const string GoblinFolder = TSOld + "Factions/Goblins/";

        sealed class Items15
        {
            public SpawnableDefinition Bread, RawFish, CookedFish, Vegetable, Fruit, Grain, Seed, Wool, Skull, Scroll;
            public SpawnableDefinition GiantSkull, GiantBonePile;
            public SpawnableDefinition[] Lanterns = new SpawnableDefinition[5];
        }

        /// <summary>Resets a settings asset to the values written in its script (its file name stays).</summary>
        static void ResetToDefaults<T>(T asset) where T : ScriptableObject
        {
            if (asset == null) return;
            string name = asset.name;
            var fresh = ScriptableObject.CreateInstance<T>();
            EditorUtility.CopySerialized(fresh, asset);
            Object.DestroyImmediate(fresh);
            asset.name = name;
            EditorUtility.SetDirty(asset);
        }

        static bool Needs15(SpawnableDefinition a) => a != null && (overwrite || a.EditorDataVersion < Kon15Version);

        static void Done15(SpawnableDefinition a)
        {
            if (a == null) return;
            a.EditorSetDataVersion(Kon15Version);
            EditorUtility.SetDirty(a);
        }

        static void BuildKon15(Spawnables s, GameplaySettings settings)
        {
            var items = BuildItems15(s);
            NameObjects15(s);
            BuildNature15(s, items);
            BuildBuildings15(s, items, settings);
            AssignCharacterItems15(s, items, settings.characters);
            settings.colorAnimations = BuildColorAnimations15();
            if (settings.worldRules == null || overwrite) settings.worldRules = WorldRules.LoadOrCreateDefault();
            settings.placeholders = BuildPlaceholderCatalog15();
            settings.effects = BuildEffectLibrary15(s);
            settings.goblins = BuildGoblinSettings15();
            settings.special = BuildSpecialSettings15(items);
            BuildKon16(s, items, settings);
            if (overwrite || settings.EditorDataVersion < Kon15Version)
            {
                settings.resourceBarItems = new List<SpawnableDefinition> { s.WoodResource, s.Rock, s.GoldResource, s.GoldCoin, items.Bread };
                settings.resourceBarItems.RemoveAll(x => x == null);
                settings.EditorDataVersion = Kon15Version;
            }
            EditorUtility.SetDirty(settings);
        }

        // ================================================================== items

        /// <summary>An item without art yet: its coloured square with the Turkish name (a pile of 10, carried by hand).</summary>
        static SpawnableDefinition PlaceholderItem(string file, string displayName, string placeholderId)
        {
            var asset = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/{file}.asset", out bool fresh);
            if (fresh || asset.PlaceholderId != placeholderId)
            {
                asset.EditorSetup(displayName, WorldObjectKind.Item, new Sprite[0], Vector2Int.one, 0.3f, false, false, ResourceType.None, -1, 1);
                asset.EditorSetPlaceholder(placeholderId);
                asset.EditorSetMovement(true, 1f, new Vector2(0.6f, 0.4f), new Vector2(0f, -0.1f), false);
                asset.EditorSetGameplay(GameplayDataVersion, -1, new List<DropEntry> { new DropEntry(asset, 1) }, 10, true, null);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        static void Food15(SpawnableDefinition item, int value, bool raw, int cooked, float freshDays)
        {
            if (!Needs15(item)) return;
            item.EditorSetFood(value, raw);
            item.EditorSetFreshness(freshDays, cooked);
            EditorUtility.SetDirty(item);
        }

        static Items15 BuildItems15(Spawnables s)
        {
            var it = new Items15
            {
                Bread = PlaceholderItem("Bread", "Ekmek", PH.Bread),
                RawFish = PlaceholderItem("RawFish", "Çiğ Balık", PH.RawFish),
                CookedFish = PlaceholderItem("CookedFish", "Pişmiş Balık", PH.CookedFish),
                Vegetable = PlaceholderItem("Vegetable", "Sebze", PH.Vegetable),
                Fruit = PlaceholderItem("Fruit", "Meyve", PH.Fruit),
                Grain = PlaceholderItem("Grain", "Tahıl", PH.Grain),
                Seed = PlaceholderItem("Seed", "Tohum", PH.Seed),
                Wool = PlaceholderItem("Wool", "Yün", PH.Wool),
                Scroll = PlaceholderItem("ScrollItem", "Parşömen", PH.ScrollWritten),
            };
            // A carried skull is hit like a bone (it is put down first)
            it.Skull = PlaceholderItem("SkullItem", "Kafatası", PH.Skull);
            if (Needs15(it.Skull))
            {
                it.Skull.EditorSetIdentity("Kafatası", WorldObjectKind.Skull);
                it.Skull.EditorSetGameplay(GameplayDataVersion, 40, new List<DropEntry>(), 1, true, null);
                it.Skull.EditorSetHealthDice(new DiceSpec(4, 10, 20));
                it.Skull.EditorSetTool(InteractionTool.Pickaxe);
                Done15(it.Skull);
            }
            if (Needs15(it.Scroll))
            {
                it.Scroll.EditorSetIdentity("Parşömen", WorldObjectKind.Scroll);
                it.Scroll.EditorSetGameplay(GameplayDataVersion, -1, new List<DropEntry>(), 1, false, null);
                Done15(it.Scroll);
            }

            // Food (Köylüler: satiety of a portion; Zaman: fresh days)
            Food15(it.Bread, 50, false, 0, 8f);
            Food15(s.CookedMeat, 65, false, 0, 5f);
            Food15(s.MasterMeat, 65, false, 0, 5f);
            Food15(s.FeastMeat, 65, false, 0, 5f);
            Food15(s.RawMeat, 20, true, 65, 3f);
            Food15(it.RawFish, 14, true, 45, 2f);
            Food15(it.CookedFish, 45, false, 0, 4f);
            Food15(it.Vegetable, 25, false, 0, 6f);
            Food15(it.Fruit, 25, false, 0, 6f);
            Food15(s.PumpkinItem, 25, false, 0, 6f);
            Food15(s.Mushrooms[1], 25, false, 0, 6f);
            foreach (var x in new[] { it.Bread, it.RawFish, it.CookedFish, it.Vegetable, it.Fruit, it.Grain, it.Seed, it.Wool, s.CookedMeat, s.MasterMeat, s.FeastMeat, s.RawMeat, s.PumpkinItem })
                Done15(x);

            // Giant skulls and bone piles (placed with the world; broken where they lie)
            it.GiantSkull = GiantBone("GiantSkull", "Dev Kafatası", PH.GiantSkull, WorldObjectKind.Skull, new Vector2Int(3, 2), new DiceSpec(15, 20, 140));
            it.GiantBonePile = GiantBone("GiantBonePile", "Dev Kemik Yığını", PH.GiantBonePile, WorldObjectKind.Bone, new Vector2Int(2, 1), new DiceSpec(5, 20, 20));

            // Night Lantern flowers (one per essence colour)
            var ids = new[] { PH.LanternWork, PH.LanternStep, PH.LanternDefense, PH.LanternAttack, PH.LanternKnowledge };
            for (int i = 0; i < ids.Length; i++)
            {
                var asset = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/NightLantern{i + 1}.asset", out bool fresh);
                if (fresh || Needs15(asset))
                {
                    asset.EditorSetup("Gece Kandili", WorldObjectKind.NightLantern, new Sprite[0], Vector2Int.one, 0.3f, false, true, ResourceType.None, -1, 0);
                    asset.EditorSetPlaceholder(ids[i]);
                    asset.EditorSetMovement(true, 0.9f, new Vector2(0.4f, 0.3f), new Vector2(0f, -0.1f), false);
                    asset.EditorSetGameplay(GameplayDataVersion, -1, new List<DropEntry>(), 1, false, null);
                    Done15(asset);
                }
                it.Lanterns[i] = asset;
            }
            return it;
        }

        static SpawnableDefinition GiantBone(string file, string name, string placeholderId, WorldObjectKind kind, Vector2Int footprint, DiceSpec health)
        {
            var asset = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/{file}.asset", out bool fresh);
            if (fresh || Needs15(asset))
            {
                asset.EditorSetup(name, kind, new Sprite[0], footprint, 0.2f, false, true, ResourceType.Bone, health.Max, 0);
                asset.EditorSetPlaceholder(placeholderId);
                asset.EditorSetMovement(false, 1f, new Vector2(footprint.x * 0.9f, footprint.y * 0.7f), new Vector2(0f, -0.1f), true);
                asset.EditorSetGameplay(GameplayDataVersion, Mathf.RoundToInt(health.Average), new List<DropEntry>(), 1, false, null);
                asset.EditorSetHealthDice(health);
                asset.EditorSetTool(InteractionTool.Pickaxe);
                Done15(asset);
            }
            return asset;
        }

        // ================================================================== names, nature

        /// <summary>Turkish names of the objects (only the builder's old English defaults are replaced).</summary>
        static void NameObjects15(Spawnables s)
        {
            void Name(SpawnableDefinition a, string english, string turkish)
            {
                if (a == null || (a.DisplayName != english && !overwrite)) return;
                a.EditorSetIdentity(turkish, a.Kind);
                EditorUtility.SetDirty(a);
            }
            for (int n = 1; n <= 4; n++)
            {
                Name(s.Trees[n], $"Tree {n}", $"Ağaç {n}");
                Name(s.Stumps[n], $"Stump {n}", $"Kütük {n}");
                Name(s.Bushes[n], $"Bush {n}", $"Çalı {n}");
                Name(s.Stones[n], $"Stone {n}", $"Kaya {n}");
                Name(s.WaterRocks[n], $"Water Rock {n}", $"Su Kayası {n}");
            }
            for (int n = 1; n <= 6; n++) Name(s.GoldStones[n], $"Gold Stone {n}", $"Altın Taşı {n}");
            for (int n = 1; n <= 3; n++)
            {
                Name(s.Mushrooms[n], $"Mushroom {n}", $"Kırmızı Mantar {n}");
                Name(s.SmallBushes[n], $"Small Bush {n}", $"Küçük Çalı {n}");
            }
            Name(s.Pumpkins[1], "Pumpkin 1", "Balkabağı 1");
            Name(s.Pumpkins[2], "Pumpkin 2", "Balkabağı 2");
            Name(s.Bone1, "Bone 1", "Kemik");
            Name(s.Bone2, "Bone 2", "Kemik");
            Name(s.Signpost1, "Skull Signpost", "Kafatası Tabelası");
            Name(s.Signpost2, "Arrow Signpost", "Ok Tabelası");
            Name(s.Scarecrow, "Scarecrow", "Korkuluk");
            Name(s.Rock, "Rock", "Taş");
            Name(s.RockOld1, "Rock (old) 1", "Eski Taş 1");
            Name(s.RockOld2, "Rock (old) 2", "Eski Taş 2");
            Name(s.Grass, "Grass", "Ot");
            Name(s.GrassBig, "Grass (big)", "Uzun Ot");
            Name(s.WoodResource, "Wood", "Odun");
            Name(s.GoldResource, "Gold", "Altın Cevheri");
            Name(s.GoldResourceHighlight, "Gold (shining)", "Altın Cevheri (parlak)");
            Name(s.PumpkinItem, "Small Pumpkin", "Küçük Balkabağı");
            Name(s.GoldCoin, "Gold Coin", "Altın");
            Name(s.RawMeat, "Raw Meat", "Çiğ Et");
            Name(s.CookedMeat, "Cooked Meat", "Pişmiş Et");
            Name(s.FeastMeat, "Feast Meal", "Şölen Yemeği");
            Name(s.MasterMeat, "Master's Meal", "Ocak Ustası Eti");
            Name(s.BushBranch, "Bush Branch", "Dal");
        }

        /// <summary>
        /// Health dice (Çekirdek Kurallar: tree 8d8+4; small bone 2d10+10), flammable things (trees, bushes, grass,
        /// fields, wooden buildings), fruit bushes (bushes 1 and 3) and the wild vegetables (pumpkin, red mushroom).
        /// </summary>
        static void BuildNature15(Spawnables s, Items15 it)
        {
            for (int n = 1; n <= 4; n++)
            {
                var t = s.Trees[n];
                if (Needs15(t))
                {
                    t.EditorSetHealthDice(new DiceSpec(8, 8, 4));
                    t.EditorSetFlammable(true);
                    Done15(t);
                }
                if (Needs15(s.Stumps[n]))
                {
                    s.Stumps[n].EditorSetFlammable(true);
                    Done15(s.Stumps[n]);
                }
                var b = s.Bushes[n];
                if (Needs15(b))
                {
                    b.EditorSetFlammable(true);
                    if ((n == 1 || n == 3) && it.Fruit != null) b.EditorAddDrop(new DropEntry(it.Fruit, 2));
                    Done15(b);
                }
            }
            for (int n = 1; n <= 3; n++)
            {
                var sb = s.SmallBushes[n];
                if (Needs15(sb))
                {
                    sb.EditorSetFlammable(true);
                    Done15(sb);
                }
            }
            foreach (var g in new[] { s.Grass, s.GrassBig })
                if (Needs15(g))
                {
                    g.EditorSetFlammable(true);
                    Done15(g);
                }
            // Wild vegetables: picked they give a vegetable and grow back (a seed sometimes, see World Rules)
            foreach (var v in new[] { s.Pumpkins[1], s.Pumpkins[2], s.Mushrooms[1], s.Mushrooms[2], s.Mushrooms[3] })
                if (Needs15(v))
                {
                    v.EditorAddDrop(new DropEntry(it.Vegetable, 1));
                    Done15(v);
                }
            // Small bones lying around: broken with a pickaxe or a weapon (Health experience)
            foreach (var bone in new[] { s.Bone1, s.Bone2 })
                if (Needs15(bone))
                {
                    bone.EditorSetHealthDice(new DiceSpec(2, 10, 10));
                    bone.EditorSetMaxHealth(21);
                    bone.EditorSetTool(InteractionTool.Pickaxe);
                    bone.EditorSetMovable(true);
                    Done15(bone);
                }
        }

        // ================================================================== buildings

        static BuildingDefinition PlaceholderBuilding(string file, string name, BuildingType type, string placeholderId, Vector2Int footprint,
            int health, int destroyedHealth, bool walkThrough, string description, List<DropEntry> cost)
        {
            var asset = LoadOrCreate<BuildingDefinition>($"{BuildingFolder}/{file}.asset", out bool fresh);
            if (fresh || asset.EditorBuildingDataVersion < Kon15Version)
            {
                Configure(asset, true, name, WorldObjectKind.Building, type, null, footprint, 0.2f, health, destroyedHealth,
                    new Vector2(footprint.x * 0.85f, footprint.y * 0.7f));
                asset.EditorSetPlaceholder(placeholderId);
                if (walkThrough) asset.EditorSetMovement(true, 0.9f, new Vector2(footprint.x * 0.9f, footprint.y * 0.9f), new Vector2(0f, -0.1f), false);
                asset.description = description;
                asset.buildCost = cost;
                asset.capacity = 0;
                asset.EditorBuildingDataVersion = Kon15Version;
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        static BuildingDefinition FindBuilding(Spawnables s, BuildingType type) => s.Buildings.FirstOrDefault(b => b != null && b.buildingType == type);

        static void BuildBuildings15(Spawnables s, Items15 it, GameplaySettings settings)
        {
            // New buildings (placeholder squares until their art arrives)
            var well = PlaceholderBuilding("Well", "Kuyu", BuildingType.Well, PH.Well, Vector2Int.one, 300, 100, false,
                "Su: tarlaları sulamak ve yangın söndürmek için kova.", Cost(s, 5, 15));
            var field = PlaceholderBuilding("Field", "Tarla", BuildingType.Field, PH.Field, new Vector2Int(3, 3), 150, 0, true,
                "Tahıl ya da sebze (tarla başına seçilir): sürülür, tohum ekilir, sulanır, hasat edilir.", Cost(s, 5));
            var storage = PlaceholderBuilding("Storage", "Depo", BuildingType.Storage, PH.Storage, new Vector2Int(2, 2), 600, 200, false,
                "Erzak ve malzeme deposu.", Cost(s, 40, 10));
            var fence = PlaceholderBuilding("Fence", "Çit", BuildingType.Fence, PH.Fence, Vector2Int.one, 60, 0, false,
                "Herkesi durdurur; koyun ağılı için.", Cost(s, 2));
            var gate = PlaceholderBuilding("Gate", "Kapı", BuildingType.Gate, PH.Gate, Vector2Int.one, 80, 0, true,
                "Köylüler geçer, hayvanlar geçemez.", Cost(s, 3));
            var campfire = PlaceholderBuilding("Campfire", "Kamp Ateşi", BuildingType.Campfire, PH.Campfire, Vector2Int.one, 40, 0, false,
                "3 hücre ışık ve ısı; 4 saatte bir odun yakar.", Cost(s, 3));
            var torch = PlaceholderBuilding("TorchPole", "Meşale Direği", BuildingType.TorchPole, PH.TorchPole, Vector2Int.one, 40, 0, false,
                "3 hücre ışık, 1 hücre ısı; 8 saatte bir odun yakar.", Cost(s, 1));
            if (storage.EditorBuildingDataVersion == Kon15Version && (storage.inventorySlots == 0 || overwrite))
            {
                storage.inventorySlots = 8;
                storage.slotCapacity = 100;
                storage.doorOffset = new Vector2(0f, -0.35f);
                EditorUtility.SetDirty(storage);
            }
            foreach (var b in new[] { field, fence, gate, storage, campfire, torch })
                if (b != null && b.EditorBuildingDataVersion == Kon15Version && !b.Flammable)
                {
                    b.EditorSetFlammable(true);
                    EditorUtility.SetDirty(b);
                }

            // Existing buildings: Turkish names, the five colours, wooden ones burn, the bakery and the Kukla
            var castle = FindBuilding(s, BuildingType.Castle);
            var school = FindBuilding(s, BuildingType.School);
            var army = FindBuilding(s, BuildingType.ArmyHouse);
            var church = FindBuilding(s, BuildingType.Church);
            var tower = FindBuilding(s, BuildingType.Tower);
            var furnace = FindBuilding(s, BuildingType.Furnace);
            var dummy = s.ScarecrowBuilding;
            var houses = s.Buildings.Where(b => b != null && b.buildingType == BuildingType.House).ToList();

            void Rename(BuildingDefinition b, string name, string description, string colorFile, bool flammable)
            {
                if (b == null || b.EditorBuildingDataVersion >= Kon15Version && !overwrite) return;
                b.EditorSetIdentity(name, b.Kind);
                b.description = description;
                if (colorFile != null)
                {
                    b.colorSprites = new Sprite[PlayerColorFolders.Length];
                    for (int i = 0; i < PlayerColorFolders.Length; i++)
                        b.colorSprites[i] = First($"{TS}Buildings/{PlayerColorFolders[i]} Buildings/{colorFile}");
                }
                b.EditorSetFlammable(flammable);
                b.EditorBuildingDataVersion = Kon15Version;
                EditorUtility.SetDirty(b);
            }
            Rename(castle, "Kale", "Krallığın kalbi; yalnızca bir tane. Düşerse krallık kaybedilir.", "Castle.png", false);
            Rename(school, "Okul", "Köylüler burada statlarını eğitir (Okul, Barracks).", "Barracks.png", true);
            Rename(army, "Kışla", "Asker teçhizatı burada kuşanılır ya da çıkarılır (8 saniye içeride).", "Archery.png", true);
            Rename(church, "Kilise", "Dinlenen her saat +3 can; köylüler burada rahip olur.", "Monastery.png", false);
            for (int i = 0; i < houses.Count; i++) Rename(houses[i], $"Ev {i + 1}", "İki köylünün evi; ocağı kışın ısıtır.", $"House{i + 1}.png", true);
            Rename(tower, "Okçu Kulesi", "Tepede bir okçu: menzil x2, Okçuluk zamanla +5'e kadar.", "Tower.png", false);
            foreach (var b in s.Buildings)
                if (b != null && b.buildingType == BuildingType.Bridge)
                    Rename(b, b.Footprint.x > b.Footprint.y ? "Köprü (yatay)" : "Köprü (dikey)", "Suyu yürünür kılar; köprüler uç uca eklenir.", null, true);
            if (s.GoldMineInactive is BuildingDefinition mine) Rename(mine, "Altın Madeni", "Köylüler içeride altın cevheri çıkarır.", null, false);
            if (s.GoldMine is BuildingDefinition ruinMine) Rename(ruinMine, "Altın Madeni", "Köylüler içeride altın cevheri çıkarır.", null, false);
            if (s.GoldMineActive is BuildingDefinition activeMine) Rename(activeMine, "Altın Madeni", "Köylüler içeride altın cevheri çıkarır.", null, false);

            // The bakery (Fırın): a placeholder square; bread straight from grain, meat and fish cooked, gold ore melted
            if (furnace != null && (overwrite || furnace.EditorBuildingDataVersion < Kon15Version))
            {
                furnace.EditorSetIdentity("Fırın", furnace.Kind);
                furnace.description = "Tahıldan ekmek, pişmiş et ve balık; altın cevheri altına eritilir. Çalışırken içi ve çevresi sıcak.";
                furnace.EditorSetFrames(new Sprite[0], false);
                furnace.EditorSetPlaceholder(PH.Bakery);
                furnace.constructionStages = new List<BuildingStage>();
                furnace.destroyedStages = new List<BuildingStage>();
                furnace.finishedScale = 1f;
                furnace.furnaceRecipes = new List<FurnaceRecipe>
                {
                    new FurnaceRecipe { name = "Ekmek", inputs = new List<DropEntry> { new DropEntry(it.Grain, 3), new DropEntry(s.WoodResource, 3) }, output = it.Bread, outputAmount = 3, seconds = 8f, cooking = true },
                    new FurnaceRecipe { name = "Pişmiş Et", inputs = new List<DropEntry> { new DropEntry(s.RawMeat, 3), new DropEntry(s.WoodResource, 3) }, output = s.CookedMeat, outputAmount = 3, seconds = 8f, cooking = true },
                    new FurnaceRecipe { name = "Pişmiş Balık", inputs = new List<DropEntry> { new DropEntry(it.RawFish, 3), new DropEntry(s.WoodResource, 3) }, output = it.CookedFish, outputAmount = 3, seconds = 8f, cooking = true },
                    new FurnaceRecipe { name = "Altın", inputs = new List<DropEntry> { new DropEntry(s.GoldResource, 1), new DropEntry(s.WoodResource, 3) }, output = s.GoldCoin, outputAmount = 1, seconds = 8f, cooking = false },
                };
                furnace.EditorBuildingDataVersion = Kon15Version;
                EditorUtility.SetDirty(furnace);
            }

            // The Kukla (training dummy): 10d10+45; it falls and stands again an hour later
            if (dummy != null && (overwrite || dummy.EditorBuildingDataVersion < Kon15Version))
            {
                dummy.EditorSetIdentity("Kukla", dummy.Kind);
                dummy.description = "Askerler boş vakitlerinde ona vurur: tehlikesiz öğrenme. Devrilirse bir saat sonra yeniden dikilir.";
                dummy.EditorSetHealthDice(new DiceSpec(10, 10, 45));
                dummy.EditorSetMaxHealth(100);
                dummy.destroyedHealth = 1;
                dummy.EditorSetFlammable(true);
                dummy.EditorBuildingDataVersion = Kon15Version;
                EditorUtility.SetDirty(dummy);
            }

            // Build menu in the agreed order (new buildings added once; removed ones stay removed)
            var order = new List<BuildingDefinition> { castle };
            order.AddRange(houses);
            order.AddRange(new[] { storage, well, field, furnace, school, army, church, tower, campfire, torch, fence, gate });
            order.AddRange(s.Buildings.Where(b => b != null && b.buildingType == BuildingType.Bridge));
            order.Add(s.GoldMineInactive as BuildingDefinition);
            order.Add(dummy);
            order.RemoveAll(b => b == null);
            if (overwrite || settings.EditorDataVersion < Kon15Version) settings.buildMenu = order.Distinct().ToList();
            else
                foreach (var b in order)
                    if (!settings.buildMenu.Contains(b)) settings.buildMenu.Add(b);
            foreach (var b in new[] { well, field, storage, fence, gate, campfire, torch })
                if (b != null && !s.Buildings.Contains(b)) s.Buildings.Add(b);
        }

        // ================================================================== characters

        static void AssignCharacterItems15(Spawnables s, Items15 it, CharacterSettings c)
        {
            if (c == null) return;
            T Keep<T>(T current, T value) where T : Object => overwrite || current == null ? value : current;
            c.rawMeat = Keep(c.rawMeat, s.RawMeat);
            c.cookedMeat = Keep(c.cookedMeat, s.CookedMeat);
            c.masterMeat = Keep(c.masterMeat, s.MasterMeat);
            c.bread = Keep(c.bread, it.Bread);
            c.rawFish = Keep(c.rawFish, it.RawFish);
            c.cookedFish = Keep(c.cookedFish, it.CookedFish);
            c.vegetable = Keep(c.vegetable, it.Vegetable);
            c.fruit = Keep(c.fruit, it.Fruit);
            c.grain = Keep(c.grain, it.Grain);
            c.seed = Keep(c.seed, it.Seed);
            c.wool = Keep(c.wool, it.Wool);
            c.smallBone = Keep(c.smallBone, s.Bone1);
            c.skull = Keep(c.skull, it.Skull);
            c.wood = Keep(c.wood, s.WoodResource);
            c.stone = Keep(c.stone, s.Rock);
            c.goldOre = Keep(c.goldOre, s.GoldResource);
            c.scrollDefinition = Keep(c.scrollDefinition, it.Scroll);
            EditorUtility.SetDirty(c);
        }

        // ================================================================== the five player colours

        static PawnAnimationSet PawnSet15(string color)
        {
            string folder = $"{TS}Pawn and Resources/Pawn/{color} Pawn/";
            var set = LoadOrCreate<PawnAnimationSet>($"Assets/Data/Characters/PawnAnimations_{color}.asset", out bool fresh);
            if (!fresh && set.idle != null && set.idle.Length > 0 && set.tools.Count > 0) return set;
            set.idle = Frames(folder + "Pawn_Idle.png");
            set.run = Frames(folder + "Pawn_Run.png");
            foreach (var tool in new[] { InteractionTool.Axe, InteractionTool.Pickaxe, InteractionTool.Knife, InteractionTool.Hammer })
                set.EditorSetTool(tool, Frames(folder + $"Pawn_Idle {tool}.png"), Frames(folder + $"Pawn_Run {tool}.png"), Frames(folder + $"Pawn_Interact {tool}.png"));
            set.idleWood = Frames(folder + "Pawn_Idle Wood.png");
            set.runWood = Frames(folder + "Pawn_Run Wood.png");
            set.idleGold = Frames(folder + "Pawn_Idle Gold.png");
            set.runGold = Frames(folder + "Pawn_Run Gold.png");
            set.idleMeat = Frames(folder + "Pawn_Idle Meat.png");
            set.runMeat = Frames(folder + "Pawn_Run Meat.png");
            EditorUtility.SetDirty(set);
            return set;
        }

        static PawnAnimationSet ClassSet15(string color, string file, string idle, string run, InteractionTool weapon, string attack, string guard,
            System.Action<PawnAnimationSet.ToolAnimations, string> extra = null)
        {
            string folder = $"{TS}Units/{color} Units/";
            var set = LoadOrCreate<PawnAnimationSet>($"Assets/Data/Characters/{file}_{color}.asset", out bool fresh);
            if (!fresh && set.idle != null && set.idle.Length > 0 && set.tools.Count > 0) return set;
            set.idle = Frames(folder + idle);
            set.run = Frames(folder + run);
            var tool = set.EditorSetTool(weapon, set.idle, set.run, Frames(folder + attack));
            extra?.Invoke(tool, folder);
            if (guard != null) set.guard = Frames(folder + guard);
            EditorUtility.SetDirty(set);
            return set;
        }

        static List<ColorAnimations> BuildColorAnimations15()
        {
            var list = new List<ColorAnimations>();
            for (int i = 0; i < PlayerColorFolders.Length; i++)
            {
                string c = PlayerColorFolders[i];
                list.Add(new ColorAnimations
                {
                    color = (PlayerColor)i,
                    villager = PawnSet15(c),
                    warrior = ClassSet15(c, "WarriorAnimations", "Warrior/Warrior_Idle.png", "Warrior/Warrior_Run.png", InteractionTool.Sword,
                        "Warrior/Warrior_Attack1.png", "Warrior/Warrior_Guard.png", (t, f) => t.interactAlternate = Frames(f + "Warrior/Warrior_Attack2.png")),
                    lancer = ClassSet15(c, "LancerAnimations", "Lancer/Lancer_Idle.png", "Lancer/Lancer_Run.png", InteractionTool.Spear,
                        "Lancer/Lancer_Right_Attack.png", "Lancer/Lancer_Right_Defence.png", (t, f) =>
                        {
                            t.interactUp = Frames(f + "Lancer/Lancer_Up_Attack.png");
                            t.interactUpSide = Frames(f + "Lancer/Lancer_UpRight_Attack.png");
                            t.interactDown = Frames(f + "Lancer/Lancer_Down_Attack.png");
                            t.interactDownSide = Frames(f + "Lancer/Lancer_DownRight_Attack.png");
                        }),
                    archer = ClassSet15(c, "ArcherAnimations", "Archer/Archer_Idle.png", "Archer/Archer_Run.png", InteractionTool.Bow, "Archer/Archer_Shoot.png", null),
                    priest = ClassSet15(c, "MonkAnimations", "Monk/Idle.png", "Monk/Run.png", InteractionTool.Heal, "Monk/Heal.png", null),
                });
            }
            return list;
        }

        // ================================================================== rule assets

        static PlaceholderCatalog BuildPlaceholderCatalog15()
        {
            var catalog = LoadOrCreate<PlaceholderCatalog>(PlaceholderCatalog.DefaultPath, out bool fresh);
            if (fresh && catalog.entries.Count == 0) catalog.entries = PlaceholderCatalog.DefaultEntries();
            else catalog.EditorAddMissingDefaults();
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static EffectLibrary BuildEffectLibrary15(Spawnables s)
        {
            var lib = LoadOrCreate<EffectLibrary>(EffectLibrary.DefaultPath, out bool fresh);
            Sprite[] Keep(Sprite[] current, string path) => fresh || overwrite || current == null || current.Length == 0 ? Frames(path) : current;
            lib.dust = Keep(lib.dust, TS + "Particle FX/Dust_01.png");
            lib.dustBig = Keep(lib.dustBig, TS + "Particle FX/Dust_02.png");
            lib.explosion = Keep(lib.explosion, TS + "Particle FX/Explosion_01.png");
            lib.explosionBig = Keep(lib.explosionBig, TS + "Particle FX/Explosion_02.png");
            lib.fire = Keep(lib.fire, TS + "Particle FX/Fire_01.png");
            lib.fireSmall = Keep(lib.fireSmall, TS + "Particle FX/Fire_02.png");
            lib.fireBig = Keep(lib.fireBig, TS + "Particle FX/Fire_03.png");
            lib.waterSplash = Keep(lib.waterSplash, TS + "Particle FX/Water Splash.png");
            lib.heal = Keep(lib.heal, TS + "Units/Extra/Heal Effect/Heal_Effect.png");
            if (lib.dynamite == null || overwrite)
            {
                var stick = GridFrames(GoblinFolder + "Troops/TNT/Dynamite/Dynamite.png", 64, 0);
                lib.dynamite = stick.Length > 0 ? stick[0] : null;
            }
            if (lib.bones == null || lib.bones.Length == 0 || overwrite)
                lib.bones = new[] { First(Deco(14)), First(Deco(15)) }.Where(x => x != null).ToArray();
            EditorUtility.SetDirty(lib);
            return lib;
        }

        /// <summary>
        /// The frames of one row of a sprite sheet with square cells (top row = 0): the sheet is sliced into its grid
        /// once; empty cells at the end of a row are left out.
        /// </summary>
        static Sprite[] GridFrames(string path, int cell, int row)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null || importer == null)
            {
                Debug.LogWarning("[King of Nothing] Sprite sheet not found: " + path);
                return new Sprite[0];
            }
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            int cols = Mathf.Max(1, texture.width / cell), rows = Mathf.Max(1, texture.height / cell);
            var slices = new List<(string, RectInt)>();
            string baseName = System.IO.Path.GetFileNameWithoutExtension(path);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    slices.Add(($"{baseName}_{r}_{c}", new RectInt(c * cell, texture.height - (r + 1) * cell, cell, cell)));
            var sprites = TilesetSlicer.EnsureNamedSlices(path, slices);
            texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var result = new List<Sprite>();
            if (row < 0 || row >= rows) return result.ToArray();
            for (int c = 0; c < cols; c++)
            {
                if (!sprites.TryGetValue($"{baseName}_{row}_{c}", out var sp) || sp == null) continue;
                if (IsEmpty(texture, new RectInt(c * cell, texture.height - (row + 1) * cell, cell, cell))) continue;
                result.Add(sp);
            }
            return result.ToArray();
        }

        static bool IsEmpty(Texture2D texture, RectInt r)
        {
            try
            {
                var pixels = texture.GetPixels(r.x, r.y, r.width, r.height);
                for (int i = 0; i < pixels.Length; i += 7)
                    if (pixels[i].a > 0.05f) return false;
                return true;
            }
            catch (UnityException)
            {
                return false;
            }
        }

        static GoblinSettings BuildGoblinSettings15()
        {
            var g = LoadOrCreate<GoblinSettings>(GoblinSettings.DefaultPath, out bool fresh);
            if (fresh || overwrite || g.looks == null || g.looks.Count == 0)
            {
                string torch = GoblinFolder + "Troops/Torch/Red/Torch_Red.png";
                string tnt = GoblinFolder + "Troops/TNT/Red/TNT_Red.png";
                string barrel = GoblinFolder + "Troops/Barrel/Red/Barrel_Red.png";
                g.looks = new List<GoblinLook>
                {
                    new GoblinLook { type = GoblinType.Torch, idle = GridFrames(torch, 192, 0), run = GridFrames(torch, 192, 1), attack = GridFrames(torch, 192, 2), scale = 1f, yOffset = 0.35f },
                    new GoblinLook { type = GoblinType.Dynamite, idle = GridFrames(tnt, 192, 0), run = GridFrames(tnt, 192, 1), attack = GridFrames(tnt, 192, 2), scale = 1f, yOffset = 0.35f },
                    new GoblinLook { type = GoblinType.TNT, idle = GridFrames(barrel, 128, 0), run = GridFrames(barrel, 128, 2), attack = GridFrames(barrel, 128, 3), scale = 1f, yOffset = 0.3f },
                };
            }
            if (g.dynamiteSprite == null || overwrite)
            {
                var stick = GridFrames(GoblinFolder + "Troops/TNT/Dynamite/Dynamite.png", 64, 0);
                g.dynamiteSprite = stick.Length > 0 ? stick[0] : null;
            }
            if (g.houseDefinition == null || overwrite)
                g.houseDefinition = GoblinStructure15("GoblinHouse", "Goblin Evi", GoblinFolder + "Buildings/Wood_House/Goblin_House.png", new Vector2Int(2, 2), PH.GoblinHouse);
            if (g.towerDefinition == null || overwrite)
                g.towerDefinition = GoblinStructure15("GoblinTower", "Gözcü Kulesi", GoblinFolder + "Buildings/Wood_Tower/Wood_Tower_Red.png", new Vector2Int(1, 1), PH.GoblinTower);
            EditorUtility.SetDirty(g);
            return g;
        }

        static SpawnableDefinition GoblinStructure15(string file, string name, string spritePath, Vector2Int footprint, string placeholderId)
        {
            var asset = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/{file}.asset", out bool fresh);
            if (fresh || Needs15(asset))
            {
                EnsureOldSpriteImport(spritePath);
                var frames = Frames(spritePath);
                asset.EditorSetup(name, WorldObjectKind.Decoration, frames.Length > 0 ? new[] { frames[0] } : new Sprite[0], footprint, 0.2f, false, true, ResourceType.None, 150, 0);
                asset.EditorSetPlaceholder(frames.Length > 0 ? null : placeholderId);
                asset.EditorSetMovement(false, 1f, new Vector2(footprint.x * 0.85f, footprint.y * 0.6f), new Vector2(0f, -0.1f), true);
                asset.EditorSetFlammable(true);
                Done15(asset);
            }
            return asset;
        }

        static SpecialSettings BuildSpecialSettings15(Items15 it)
        {
            var sp = LoadOrCreate<SpecialSettings>(SpecialSettings.DefaultPath, out bool fresh);
            if (sp.giantSkullDefinition == null || overwrite) sp.giantSkullDefinition = it.GiantSkull;
            if (sp.giantBonePileDefinition == null || overwrite) sp.giantBonePileDefinition = it.GiantBonePile;
            if (sp.lanternDefinitions == null || sp.lanternDefinitions.Length == 0 || overwrite) sp.lanternDefinitions = it.Lanterns.Where(x => x != null).ToArray();
            EditorUtility.SetDirty(sp);
            return sp;
        }
    }
}
