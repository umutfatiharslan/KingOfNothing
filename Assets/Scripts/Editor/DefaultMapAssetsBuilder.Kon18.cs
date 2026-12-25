using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Special;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon18 ("Düzeltmeler 1"): the skull is Dead_Skull (the giant skull is the same picture, enlarged), the giant
    /// bones are Bone1 / Bone2 at twice the old giant size, the Chain Guards are drawn as the black lancers, and the
    /// skull rule of the map generator is switched on. Each asset is updated once (data version 18); Inspector changes
    /// made afterwards are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const int Kon18Version = 18;
        const string DeadSheet = TSOld + "Factions/Knights/Troops/Dead/Dead.png";
        const string BlackLancer = TS + "Units/Black Units/Lancer/";

        static bool Needs18(SpawnableDefinition a) => a != null && (overwrite || a.EditorDataVersion < Kon18Version);

        static void Done18(SpawnableDefinition a)
        {
            if (a == null) return;
            a.EditorSetDataVersion(Kon18Version);
            EditorUtility.SetDirty(a);
        }

        /// <summary>
        /// The skull picture: a sprite or file named "Dead_Skull" anywhere in the project; else the upright skull of
        /// the old pack's Dead.png is cut out of the sheet under that name (frame 7 of the top row).
        /// </summary>
        static Sprite DeadSkull()
        {
            foreach (var guid in AssetDatabase.FindAssets("Dead_Skull"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var named = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(sp => sp.name == "Dead_Skull")
                            ?? AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
                if (named != null) return named;
            }
            var slices = new List<(string, RectInt)>();
            // the sheet is 7 x 2 frames of 128 x 128 (the skull falling, lying, sinking)
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 7; col++)
                slices.Add(($"Dead_{row * 7 + col}", new RectInt(col * 128, (1 - row) * 128, 128, 128)));
            slices.Add(("Dead_Skull", new RectInt(800, 144, 64, 64)));
            var sprites = TilesetSlicer.EnsureNamedSlices(DeadSheet, slices);
            if (sprites.TryGetValue("Dead_Skull", out var skull) && skull != null) return skull;
            Debug.LogWarning("[King of Nothing] Dead_Skull not found and Dead.png could not be cut: the skulls keep their placeholder.");
            return null;
        }

        static void BuildKon18(Spawnables s, Items15 it, GameplaySettings settings)
        {
            var skull = DeadSkull();
            Sprite First(SpawnableDefinition d) => d != null && d.Frames != null && d.Frames.Length > 0 ? d.Frames[0] : null;
            var bone1 = First(s.Bone1);
            var bone2 = First(s.Bone2);

            // The small skull and the giant skull: Dead_Skull (giant x4)
            if (skull != null && Needs18(it.Skull))
            {
                it.Skull.EditorSetFrames(new[] { skull }, false);
                Done18(it.Skull);
            }
            if (skull != null && Needs18(it.GiantSkull))
            {
                it.GiantSkull.EditorSetFrames(new[] { skull }, false);
                it.GiantSkull.EditorSetVisualScale(4f);
                Done18(it.GiantSkull);
            }

            // Giant bones: Bone1 and Bone2 at twice the old giant size (x3 -> x6), on footprints that fit them
            void GiantBoneLook(SpawnableDefinition d, Sprite sprite, Vector2Int footprint)
            {
                if (d == null || sprite == null || !Needs18(d)) return;
                d.EditorSetup("Dev Kemik", WorldObjectKind.Bone, new[] { sprite }, footprint, d.GroundInset, false, true, ResourceType.Bone, d.MaxHealth, d.YieldAmount);
                d.EditorSetPlaceholder("");
                d.EditorSetVisualScale(6f);
                d.EditorSetMovement(false, 1f, new Vector2(footprint.x * 0.9f, footprint.y * 0.7f), new Vector2(0f, -0.1f), true);
                Done18(d);
            }
            var giantBone2 = GiantBone("GiantBone2", "Dev Kemik", PH.GiantBonePile, WorldObjectKind.Bone, new Vector2Int(2, 2), new DiceSpec(5, 20, 20));
            GiantBoneLook(it.GiantBonePile, bone1, new Vector2Int(3, 2));
            GiantBoneLook(giantBone2, bone2, new Vector2Int(2, 2));

            var sp = settings.special;
            if (sp != null)
            {
                if (sp.giantBone2Definition == null || overwrite) sp.giantBone2Definition = giantBone2;
                if (sp.smallBones == null || sp.smallBones.Length == 0 || overwrite) sp.smallBones = new[] { s.Bone1, s.Bone2 };
                EditorUtility.SetDirty(sp);
            }

            // The Chain Guards: the black lancer (idle, run, attack)
            var goblins = AssetDatabase.LoadAssetAtPath<GoblinSettings>(GoblinSettings.DefaultPath);
            if (goblins != null && (overwrite || goblins.looks.All(l => l == null || l.type != GoblinType.ChainGuard)))
            {
                goblins.looks.RemoveAll(l => l != null && l.type == GoblinType.ChainGuard);
                var idle = Frames(BlackLancer + "Lancer_Idle.png");
                if (idle.Length > 0)
                {
                    goblins.looks.Add(new GoblinLook
                    {
                        type = GoblinType.ChainGuard,
                        idle = idle,
                        run = Frames(BlackLancer + "Lancer_Run.png"),
                        attack = Frames(BlackLancer + "Lancer_Right_Attack.png"),
                        scale = 1f,
                        yOffset = 0.5f,
                    });
                    EditorUtility.SetDirty(goblins);
                }
                else Debug.LogWarning("[King of Nothing] Black lancer sprites not found in " + BlackLancer);
            }

            // The map generator's skull rule (a skull with up to 3 bones around): switched on with the skull
            var map = AssetDatabase.LoadAssetAtPath<MapGenerationSettings>(SettingsPath);
            if (map != null && skull != null && it.Skull != null)
            {
                foreach (var rule in map.globalSpawnRules)
                {
                    if (rule == null || rule.label == null || !rule.label.StartsWith("Skulls") || (rule.enabled && !overwrite)) continue;
                    rule.label = "Skulls";
                    rule.enabled = true;
                    rule.variants = Variants(it.Skull);
                    EditorUtility.SetDirty(map);
                }
            }

            BuildKon19(s, it, settings);
        }
    }
}
