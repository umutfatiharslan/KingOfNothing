using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Goblins;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon28 (the list of missing assets, "Elde olup bağlanmayanlar"): pictures that were in the project but not
    /// connected. The hoe for tilling, Steak_Cooked and Golden_Steak, the ruins of the goblin house and watchtower, the
    /// walking and burning barrel, Dead.png for deaths, the four mouse pointers. Each is set once; later changes in the
    /// Inspector are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const string CursorFolder = TS + "UI Elements/Cursors/";

        static void BuildKon28(Spawnables s, GameplaySettings settings)
        {
            BuildHoe28(settings);
            Steak28(s.CookedMeat, "Steak_Cooked.png");
            Steak28(s.MasterMeat, "Golden_Steak.png");
            BuildGoblins28();
            BuildDeath28(settings);
            BuildCursors28();
        }

        // ------------------------------------------------------------------ the hoe

        static void BuildHoe28(GameplaySettings settings)
        {
            var sets = new List<(PawnAnimationSet set, string color)>();
            var blue = AssetDatabase.LoadAssetAtPath<PawnAnimationSet>(PawnAnimationsPath);
            if (blue != null) sets.Add((blue, "Blue"));
            if (settings.villagerAnimations != null && settings.villagerAnimations != blue) sets.Add((settings.villagerAnimations, "Blue"));
            foreach (var entry in settings.colorAnimations)
                if (entry != null && entry.villager != null) sets.Add((entry.villager, entry.color.ToString()));
            string folder = GameAssets + "Units/Pawn Hoe/";
            foreach (var (set, color) in sets)
            {
                var old = set.Exactly(InteractionTool.Hoe);
                if (!overwrite && old != null && old.interact != null && old.interact.Length > 0) continue;
                var swing = Strip(folder + $"Pawn_Interact_Hoe_{color}.png", 192);
                if (swing.Length == 0) continue;
                set.EditorSetTool(InteractionTool.Hoe, Strip(folder + $"Pawn_Idle_Hoe_{color}.png", 192), Strip(folder + $"Pawn_Run_Hoe_{color}.png", 192), swing);
                EditorUtility.SetDirty(set);
            }
        }

        // ------------------------------------------------------------------ cooked meat

        /// <summary>Its own picture instead of the tinted raw meat.</summary>
        static void Steak28(SpawnableDefinition d, string file)
        {
            if (d == null) return;
            var picture = Picture(ItemArtFolder + file);
            var raw = AssetDatabase.LoadAssetAtPath<SpawnableDefinition>($"{SpawnableFolder}/RawMeat.asset");
            if (picture == null || raw == null || raw.Frames.Length == 0) return;
            if (!overwrite && (d.Frames.Length == 0 || d.Frames[0] != raw.Frames[0])) return;
            d.EditorSetFrames(new[] { picture }, false);
            d.EditorSetTint(Color.white);
            EditorUtility.SetDirty(d);
        }

        // ------------------------------------------------------------------ goblins

        static void BuildGoblins28()
        {
            var g = AssetDatabase.LoadAssetAtPath<GoblinSettings>(GoblinSettings.DefaultPath);
            if (g == null) return;
            string buildings = GoblinFolder + "Buildings/";
            if (g.houseRuin == null || overwrite) g.houseRuin = Picture(buildings + "Wood_House/Goblin_House_Destroyed.png");
            if (g.towerRuin == null || overwrite) g.towerRuin = Picture(buildings + "Wood_Tower/Wood_Tower_Destroyed.png");
            // Barrel_Red.png: row 4 = it runs, row 5 = its fuse burns (rows 1-3: it peeps out and hides again)
            var barrel = g.looks.FirstOrDefault(l => l != null && l.type == GoblinType.TNT);
            if (barrel != null && (overwrite || barrel.run == null || barrel.run.Length <= 1))
            {
                string sheet = GoblinFolder + "Troops/Barrel/Red/Barrel_Red.png";
                var run = GridFrames(sheet, 128, 4);
                var burn = GridFrames(sheet, 128, 5);
                if (run.Length > 0) barrel.run = run;
                if (burn.Length > 0) barrel.attack = burn;
            }
            EditorUtility.SetDirty(g);
        }

        // ------------------------------------------------------------------ death

        static void BuildDeath28(GameplaySettings settings)
        {
            var lib = settings.effects;
            if (lib == null || (!overwrite && lib.death != null && lib.death.Length > 0)) return;
            // the same cut as kon18's (the upright skull may be used by an asset)
            var slices = new List<(string, RectInt)>();
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 7; col++)
                slices.Add(($"Dead_{row * 7 + col}", new RectInt(col * 128, (1 - row) * 128, 128, 128)));
            slices.Add(("Dead_Skull", new RectInt(800, 144, 64, 64)));
            var cut = TilesetSlicer.EnsureNamedSlices(DeadSheet, slices);
            var frames = new List<Sprite>();
            for (int i = 0; i < 14; i++)
                if (cut.TryGetValue($"Dead_{i}", out var sp) && sp != null) frames.Add(sp);
            if (frames.Count < 14) return;
            lib.death = frames.ToArray();
            EditorUtility.SetDirty(lib);
        }

        // ------------------------------------------------------------------ mouse pointers

        static void BuildCursors28()
        {
            var i = AssetDatabase.LoadAssetAtPath<InteractionSettings>("Assets/Data/World/InteractionSettings.asset");
            if (i == null) return;
            if (i.cursorArrow == null || overwrite) i.cursorArrow = Pointer("Cursor_01.png");
            if (i.cursorHand == null || overwrite) i.cursorHand = Pointer("Cursor_02.png");
            if (i.cursorBlocked == null || overwrite) i.cursorBlocked = Pointer("Cursor_03.png");
            if (i.cursorCorners == null || i.cursorCorners.Length != 4 || overwrite)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(CursorFolder + "Cursor_04.png").OfType<Sprite>().ToList();
                var four = Enumerable.Range(0, 4).Select(n => all.FirstOrDefault(x => x.name == $"Cursor_04_{n}")).Where(x => x != null).ToArray();
                if (four.Length == 4) i.cursorCorners = four;
            }
            EditorUtility.SetDirty(i);
        }

        /// <summary>A pointer picture: the system can only draw a readable, uncompressed one.</summary>
        static Texture2D Pointer(string file)
        {
            var importer = AssetImporter.GetAtPath(CursorFolder + file) as TextureImporter;
            if (importer != null && (!importer.isReadable || importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.isReadable = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CursorFolder + file);
        }
    }
}
