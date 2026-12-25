using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Characters;
using KingOfNothing.Core;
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
    /// kon19 ("yapılacaklar" + the new assets in Assets/Game Assets): the speech bubble pictures and their icons, the
    /// pawns holding an item above the head (five colours), the bard, the melee goblin (Melee_Red: also the chiefs, the
    /// Mother and the Last Judgement), the torch (unlit, lit with light, burned), the Night Lantern flower
    /// (Night_Shade1), Dead_Skull for the skulls, item icons and the bakery picture for what was still a placeholder;
    /// the fruit of the bushes is taken out of the game; three times more abandoned kingdoms. Each asset is updated
    /// once (data version 19); Inspector changes made afterwards are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const int Kon19Version = 19;
        const string GameAssets = "Assets/Game Assets/";
        const string BubbleFolder = GameAssets + "Speech Bubbles/";
        const string ItemArtFolder = GameAssets + "Items/";

        static bool Needs19(SpawnableDefinition a) => a != null && (overwrite || a.EditorDataVersion < Kon19Version);

        static void Done19(SpawnableDefinition a)
        {
            if (a == null) return;
            a.EditorSetDataVersion(Kon19Version);
            EditorUtility.SetDirty(a);
        }

        /// <summary>A picture of Game Assets as one sprite (pixel art: 64 pixels a cell, crisp).</summary>
        static Sprite Picture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogWarning("[King of Nothing] Picture not found: " + path);
                return null;
            }
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var sprites = TilesetSlicer.EnsureNamedSlices(path, new List<(string, RectInt)> { (name, new RectInt(0, 0, texture.width, texture.height)) });
            return sprites.TryGetValue(name, out var sp) ? sp : null;
        }

        /// <summary>The frames of a one-row sheet of Game Assets, cells of the given width (left to right).</summary>
        static Sprite[] Strip(string path, int cellWidth)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                Debug.LogWarning("[King of Nothing] Sheet not found: " + path);
                return new Sprite[0];
            }
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            int count = Mathf.Max(1, texture.width / cellWidth);
            var slices = new List<(string, RectInt)>();
            for (int i = 0; i < count; i++) slices.Add(($"{name}_{i}", new RectInt(i * cellWidth, 0, cellWidth, texture.height)));
            var sprites = TilesetSlicer.EnsureNamedSlices(path, slices);
            var result = new List<Sprite>();
            for (int i = 0; i < count; i++)
                if (sprites.TryGetValue($"{name}_{i}", out var sp) && sp != null) result.Add(sp);
            return result.ToArray();
        }

        static void BuildKon19(Spawnables s, Items15 it, GameplaySettings settings)
        {
            var c = settings.characters;
            BuildBubbles19(c);
            BuildHolding19(settings);
            BuildBard19(settings);
            BuildMeleeGoblin19();
            BuildTorches19(c);
            BuildFlowersAndSkulls19(it, settings);
            BuildIcons19(s, it);
            RemoveFruit19(s);
            var sp = settings.special;
            if (sp != null && (overwrite || sp.ruinCountMultiplier <= 2.5f))
            {
                // three times more abandoned kingdoms
                sp.ruinCountMultiplier = 7.5f;
                EditorUtility.SetDirty(sp);
            }
            BuildKon20(s, it, settings);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ speech bubbles

        static void BuildBubbles19(CharacterSettings c)
        {
            if (c == null) return;
            if (c.bubbleArt == null) c.bubbleArt = new SpeechBubbleArt();
            var a = c.bubbleArt;
            if (!overwrite && a.human != null) return;
            a.human = Picture(BubbleFolder + "Human_Speech_Bubble!.png");
            a.goblin = new[] { Picture(BubbleFolder + "Goblin_Speech_Bubble1.png"), Picture(BubbleFolder + "Goblin_Speech_Bubble2.png") }.Where(x => x != null).ToArray();
            a.gruk = Picture(BubbleFolder + "Gruk.png");
            a.you = Picture(BubbleFolder + "You!.png");
            a.agree = Picture(BubbleFolder + "Agree.png");
            a.angry = Picture(BubbleFolder + "Angry.png");
            a.annoyed = Picture(BubbleFolder + "Annoyed.png");
            a.book = Picture(BubbleFolder + "Book.png");
            a.cloud = Picture(BubbleFolder + "Cloud.png");
            a.exclamation = Picture(BubbleFolder + "Exclamation.png");
            a.happy = Picture(BubbleFolder + "Happy.png");
            a.heart = Picture(BubbleFolder + "Heart.png");
            a.heartBroken = Picture(BubbleFolder + "Heart_Broken.png");
            a.idea = Picture(BubbleFolder + "Idea.png");
            a.levelUp = Picture(BubbleFolder + "Level_Up.png");
            a.pen = Picture(BubbleFolder + "Pen.png");
            a.question = Picture(BubbleFolder + "Question.png");
            a.star = Picture(BubbleFolder + "Star.png");
            a.sleep = Picture(BubbleFolder + "Sleep.png");
            a.sun = Picture(BubbleFolder + "Sun.png");
            a.waiting = Picture(BubbleFolder + "Waiting.png");
            a.swords = Picture(BubbleFolder + "Swords.png");
            a.coin = Picture(ItemArtFolder + "Coin.png");
            a.notes = Enumerable.Range(1, 5).Select(i => Picture(BubbleFolder + $"Note{i}.png")).Where(x => x != null).ToArray();
            EditorUtility.SetDirty(c);
        }

        // ------------------------------------------------------------------ pawns holding an item

        static void BuildHolding19(GameplaySettings settings)
        {
            var sets = new List<(PawnAnimationSet set, string color)>();
            var blue = AssetDatabase.LoadAssetAtPath<PawnAnimationSet>(PawnAnimationsPath);
            if (blue != null) sets.Add((blue, "Blue"));
            if (settings.villagerAnimations != null && settings.villagerAnimations != blue) sets.Add((settings.villagerAnimations, "Blue"));
            foreach (var entry in settings.colorAnimations)
                if (entry != null && entry.villager != null) sets.Add((entry.villager, entry.color.ToString()));
            foreach (var (set, color) in sets)
            {
                if (!overwrite && set.holdIdle != null && set.holdIdle.Length > 0) continue;
                string folder = GameAssets + "Units/Pawn Holding Item/";
                set.holdIdle = Strip(folder + $"Pawn_Holding_Item_{color}.png", 192);
                set.holdRun = Strip(folder + $"Pawn_Run_Holding_Item_{color}.png", 192);
                EditorUtility.SetDirty(set);
            }
        }

        // ------------------------------------------------------------------ the bard

        static void BuildBard19(GameplaySettings settings)
        {
            if (!overwrite && settings.bardAnimations != null && settings.bardAnimations.idle.Length > 0) return;
            string folder = GameAssets + "Units/Bard/";
            var idle = Strip(folder + "Bard_Idle.png", 192);
            if (idle.Length == 0) return;
            var set = LoadOrCreate<PawnAnimationSet>("Assets/Data/Characters/Bard.asset", out _);
            set.idle = idle;
            set.run = Strip(folder + "Bard_Run.png", 192);
            set.sing = Strip(folder + "Bard_Sing.png", 192);
            set.framesPerSecond = 10f;
            EditorUtility.SetDirty(set);
            settings.bardAnimations = set;
            EditorUtility.SetDirty(settings);
        }

        // ------------------------------------------------------------------ the melee goblin

        static void BuildMeleeGoblin19()
        {
            var goblins = AssetDatabase.LoadAssetAtPath<GoblinSettings>(GoblinSettings.DefaultPath);
            if (goblins == null) return;
            var existing = goblins.looks.FirstOrDefault(l => l != null && l.type == GoblinType.Normal && l.HasFrames);
            if (!overwrite && existing != null && existing.attackUp != null && existing.attackUp.Length > 0) return;
            string folder = GameAssets + "Units/Goblin Melee/";
            var idle = Strip(folder + "Melee_Red_Idle.png", 192);
            if (idle.Length == 0) return;
            var torch = goblins.looks.FirstOrDefault(l => l != null && l.type == GoblinType.Torch);
            goblins.looks.RemoveAll(l => l != null && l.type == GoblinType.Normal);
            goblins.looks.Add(new GoblinLook
            {
                type = GoblinType.Normal,
                idle = idle,
                run = Strip(folder + "Melee_Red_Run.png", 192),
                attack = Strip(folder + "Melee_Red_Attack_Right.png", 192),
                attackUp = Strip(folder + "Melee_Red_Attack_Up.png", 192),
                attackDown = Strip(folder + "Melee_Red_Attack_Down.png", 192),
                // drawn on the same canvas as the torch goblin: the same size and foot line
                scale = torch != null ? torch.scale : 1f,
                yOffset = torch != null ? torch.yOffset : 0.35f,
            });
            EditorUtility.SetDirty(goblins);
        }

        // ------------------------------------------------------------------ torches

        static SpawnableDefinition TorchItem(string file, string displayName, Sprite[] frames, bool animate, int stack)
        {
            var asset = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/{file}.asset", out bool fresh);
            if (fresh || Needs19(asset))
            {
                asset.EditorSetup(displayName, WorldObjectKind.Item, frames, Vector2Int.one, 0.1f, false, false, ResourceType.None, -1, 1);
                asset.EditorSetPlaceholder("");
                asset.EditorSetFrames(frames, animate);
                asset.EditorSetMovement(true, 1f, new Vector2(0.4f, 0.3f), new Vector2(0f, -0.1f), false);
                asset.EditorSetGameplay(GameplayDataVersion, -1, new List<DropEntry> { new DropEntry(asset, 1) }, stack, true, null);
                Done19(asset);
            }
            return asset;
        }

        static void BuildTorches19(CharacterSettings c)
        {
            var lit = Strip(ItemArtFolder + "Torch.png", 48);
            var unlitPicture = Picture(ItemArtFolder + "Torch_Unlit.png");
            var burnedPicture = Picture(ItemArtFolder + "Torch_Burned.png");
            if (lit.Length == 0 || unlitPicture == null || burnedPicture == null) return;
            var burned = TorchItem("TorchBurned", "Yanmış Meşale", new[] { burnedPicture }, false, 10);
            var unlit = TorchItem("TorchUnlit", "Sönük Meşale", new[] { unlitPicture }, false, 10);
            var torch = TorchItem("Torch", "Meşale", lit, true, 10);
            if (torch.LightRadius <= 0f || overwrite)
            {
                torch.EditorSetLight(2.5f, new Color(1f, 0.72f, 0.35f, 0.32f), 8f, burned);
                EditorUtility.SetDirty(torch);
            }
            if (c != null && (overwrite || c.torch == null))
            {
                c.torchUnlit = unlit;
                c.torch = torch;
                c.torchBurned = burned;
                EditorUtility.SetDirty(c);
            }
        }

        // ------------------------------------------------------------------ flowers, skulls

        static void BuildFlowersAndSkulls19(Items15 it, GameplaySettings settings)
        {
            // the Night Lantern flower: Night_Shade1
            var flower = Picture(ItemArtFolder + "Night_Shade1.png");
            var lanterns = settings.special != null && settings.special.lanternDefinitions != null ? settings.special.lanternDefinitions : it.Lanterns;
            foreach (var d in lanterns.Concat(it.Lanterns).Where(x => x != null).Distinct())
            {
                if (flower == null || !Needs19(d)) continue;
                d.EditorSetFrames(new[] { flower }, false);
                d.EditorSetPlaceholder("");
                d.EditorSetVisualScale(1.6f);
                Done19(d);
            }
            // the skulls: the real Dead_Skull picture (the giant one x4)
            var skull = Picture(ItemArtFolder + "Dead_Skull.png");
            if (skull == null) return;
            if (Needs19(it.Skull))
            {
                it.Skull.EditorSetFrames(new[] { skull }, false);
                Done19(it.Skull);
            }
            if (Needs19(it.GiantSkull))
            {
                it.GiantSkull.EditorSetFrames(new[] { skull }, false);
                it.GiantSkull.EditorSetPlaceholder("");
                it.GiantSkull.EditorSetVisualScale(4f);
                Done19(it.GiantSkull);
            }
        }

        // ------------------------------------------------------------------ icons for placeholders

        static void BuildIcons19(Spawnables s, Items15 it)
        {
            // only what still was a coloured square gets the new pictures
            void Icon(SpawnableDefinition d, string file)
            {
                if (d == null || !d.UsesPlaceholder || !Needs19(d)) return;
                var picture = Picture(ItemArtFolder + file);
                if (picture == null) return;
                d.EditorSetFrames(new[] { picture }, false);
                d.EditorSetPlaceholder("");
                Done19(d);
            }
            Icon(it.RawFish, "Fish.png");
            Icon(it.CookedFish, "Fish_Cooked.png");
            Icon(it.Grain, "Wheat.png");
            Icon(s.CookedMeat, "Steak_Cooked.png");
            Icon(s.MasterMeat, "Golden_Steak.png");

            // the bakery (Fırın)
            var furnace = FindBuilding(s, BuildingType.Furnace);
            var oven = Picture(GameAssets + "Buildings/Fırın.png");
            if (furnace != null && oven != null && (overwrite || furnace.UsesPlaceholder))
            {
                furnace.EditorSetFrames(new[] { oven }, false);
                furnace.EditorSetPlaceholder("");
                float width = Mathf.Max(0.01f, oven.bounds.size.x);
                furnace.finishedScale = Mathf.Clamp((furnace.Footprint.x + 0.5f) / width, 0.3f, 3f);
                EditorUtility.SetDirty(furnace);
            }
        }

        // ------------------------------------------------------------------ no fruit on the bushes

        static void RemoveFruit19(Spawnables s)
        {
            string fruitPath = $"{SpawnableFolder}/Fruit.asset";
            var fruit = AssetDatabase.LoadAssetAtPath<SpawnableDefinition>(fruitPath);
            foreach (var bush in s.Bushes)
            {
                if (bush == null) continue;
                // the fruit (or a drop whose item is already gone)
                int removed = bush.EditorRemoveDrops(d => d.item == null || (fruit != null && d.item == fruit) || d.item.name == "Fruit");
                if (removed > 0) EditorUtility.SetDirty(bush);
            }
            if (fruit != null)
            {
                AssetDatabase.DeleteAsset(fruitPath);
                Debug.Log("[King of Nothing] The fruit of the bushes is out of the game: Fruit.asset deleted (berries come later as their own asset).");
            }
        }
    }
}
