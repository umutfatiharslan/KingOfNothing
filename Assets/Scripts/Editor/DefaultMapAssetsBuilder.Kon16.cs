using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon16 ("Düzeltilecekler"): new food values, a faster swamp, giant bones drawn as enlarged normal bones.
    /// Each asset is updated once (data version 16); Inspector changes made afterwards are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const int Kon16Version = 16;

        static bool Needs16(SpawnableDefinition a) => a != null && (overwrite || a.EditorDataVersion < Kon16Version);

        static void Done16(SpawnableDefinition a)
        {
            if (a == null) return;
            a.EditorSetDataVersion(Kon16Version);
            EditorUtility.SetDirty(a);
        }

        const string PaperUiFolder = "Assets/Paper UI/";

        /// <summary>A picture of the Paper UI pack for IMGUI: crisp pixels, no compression, no resizing.</summary>
        static Texture2D PaperTexture(string name)
        {
            string path = PaperUiFolder + name + ".png";
            if (AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.textureType != TextureImporterType.GUI || importer.filterMode != FilterMode.Point
                    || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.textureType = TextureImporterType.GUI;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void BuildKon16(Spawnables s, Items15 it, GameplaySettings settings)
        {
            // Food (satiety of a portion): bread 15, cooked meat 25, cooked fish 20, vegetables 10, raw meat 10, raw fish 8
            void Food(SpawnableDefinition item, int value, bool raw, int cooked)
            {
                if (!Needs16(item)) return;
                item.EditorSetFood(value, raw);
                item.EditorSetFreshness(item.FreshDays > 0f ? item.FreshDays : 5f, cooked);
                Done16(item);
            }
            Food(it.Bread, 15, false, 0);
            Food(s.CookedMeat, 25, false, 0);
            Food(s.MasterMeat, 35, false, 0);
            Food(s.FeastMeat, 25, false, 0);
            Food(s.RawMeat, 10, true, 25);
            Food(it.RawFish, 8, true, 20);
            Food(it.CookedFish, 20, false, 0);
            Food(it.Vegetable, 10, false, 0);
            Food(it.Fruit, 10, false, 0);
            Food(s.PumpkinItem, 10, false, 0);
            Food(s.Mushrooms[1], 10, false, 0);

            // Giant skull / giant bone pile: the normal skull and bone, enlarged
            if (Needs16(it.GiantSkull))
            {
                it.GiantSkull.EditorSetPlaceholder(PH.Skull);
                it.GiantSkull.EditorSetVisualScale(3f);
                Done16(it.GiantSkull);
            }
            if (Needs16(it.GiantBonePile) && s.Bone1 != null && s.Bone1.Frames != null && s.Bone1.Frames.Length > 0)
            {
                it.GiantBonePile.EditorSetPlaceholder("");
                it.GiantBonePile.EditorSetFrames(s.Bone1.Frames, false);
                it.GiantBonePile.EditorSetVisualScale(3f);
                Done16(it.GiantBonePile);
            }

            // Stat numbers changed by the Stat Table review
            var st = settings.stats;
            if (st != null && (overwrite || st.EditorDataVersion < Kon16Version))
            {
                st.workHitSeconds = 0.9f;
                st.templateXpPerMaterial = 2.5f;
                st.trainingXpShare = 0.2f;
                st.EditorDataVersion = Kon16Version;
                EditorUtility.SetDirty(st);
            }

            // Character numbers (sheep twice as big ...)
            var c = settings.characters;
            if (c != null && (c.goldCoin == null || overwrite))
            {
                c.goldCoin = s.GoldCoin;
                EditorUtility.SetDirty(c);
            }
            if (c != null && (overwrite || c.EditorDataVersion < Kon16Version))
            {
                c.sheepScale = 1f;
                c.EditorDataVersion = Kon16Version;
                EditorUtility.SetDirty(c);
            }

            // The character book: Humble Gift Paper UI pictures copied to Assets/Paper UI
            if (c != null && (overwrite || c.book == null || !c.book.Ready))
            {
                if (c.book == null) c.book = new BookSkin();
                var desks = new List<Texture2D>();
                for (int i = 4; i <= 7; i++) { var d = PaperTexture($"Desk_{i}"); if (d != null) desks.Add(d); }
                c.book.desks = desks.ToArray();
                c.book.page = PaperTexture("Page");
                c.book.pageBorder = 30;
                c.book.ribbon = PaperTexture("Ribbon");
                c.book.tab = PaperTexture("Tab");
                c.book.tabActive = PaperTexture("TabActive");
                c.book.portraitFrame = PaperTexture("PortraitFrame");
                c.book.slotFrame = PaperTexture("SlotFrame");
                c.book.check = PaperTexture("Check");
                if (!c.book.Ready) Debug.LogWarning("[King of Nothing] Paper UI pictures not found in " + PaperUiFolder);
                EditorUtility.SetDirty(c);
            }

            // Clouds of the fog of war
            var lib = settings.effects;
            if (lib != null && (overwrite || lib.clouds == null || lib.clouds.Length == 0))
            {
                var clouds = new List<Sprite>();
                for (int i = 1; i <= 8; i++)
                {
                    var sprite = First($"{TS}Terrain/Decorations/Clouds/Clouds_{i:00}.png");
                    if (sprite != null) clouds.Add(sprite);
                }
                lib.clouds = clouds.ToArray();
                EditorUtility.SetDirty(lib);
            }

            // Art of the places: existing sprites of the packs
            var sp = settings.special;
            if (sp != null && (overwrite || sp.zoneTrees == null || sp.zoneTrees.Length == 0))
            {
                Sprite FirstFrame(SpawnableDefinition d) => d != null && d.Frames != null && d.Frames.Length > 0 ? d.Frames[0] : null;
                var trees = new List<Sprite>();
                for (int i = 1; i <= 4; i++) { var f = FirstFrame(s.Trees[i]); if (f != null) trees.Add(f); }
                var stumps = new List<Sprite>();
                for (int i = 1; i <= 4; i++) { var f = FirstFrame(s.Stumps[i]); if (f != null) stumps.Add(f); }
                var bushes = new List<Sprite>();
                foreach (var b in s.Bushes) { var f = FirstFrame(b); if (f != null) bushes.Add(f); }
                var rocks = new List<Sprite>();
                for (int i = 1; i <= 4; i++) { var f = FirstFrame(s.Stones[i]); if (f != null) rocks.Add(f); }
                var water = new List<Sprite>();
                for (int i = 1; i <= 4; i++) { var f = FirstFrame(s.WaterRocks[i]); if (f != null) water.Add(f); }
                sp.zoneTrees = trees.ToArray();
                sp.zoneStumps = stumps.ToArray();
                sp.zoneBushes = bushes.ToArray();
                sp.zoneRocks = rocks.ToArray();
                sp.zoneWaterRocks = water.ToArray();
                EditorUtility.SetDirty(sp);
            }

            // The swamp: people walk at x0.5 (was x0.25)
            var swamp = AssetDatabase.LoadAssetAtPath<BiomeDefinition>($"{BiomeFolder}/Swamp.asset");
            if (swamp != null && (overwrite || swamp.MovementSpeedMultiplier < 0.3f))
            {
                swamp.EditorSetSpeed(0.5f);
                EditorUtility.SetDirty(swamp);
            }

            BuildKon18(s, it, settings);
        }
    }
}
