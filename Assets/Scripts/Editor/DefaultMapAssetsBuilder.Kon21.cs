using System.Collections.Generic;
using KingOfNothing.World;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon21 (fixes after the first test round): the left-over files of removed systems are deleted (the old trait
    /// data, the empty book skin, the removed weather / heat / tint / footprint scripts), and the things the world and
    /// the characters put down (cacti, berries, torches, giant skulls and bones) join the developer palette, so they can
    /// be placed by hand and the edited map can rebuild them.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        static readonly string[] Kon21Obsolete =
        {
            "Assets/Data/Characters/Traits",
            "Assets/Scripts/Characters/TraitDefinition.cs",
            "Assets/Scripts/Characters/BookSkin.cs",
            "Assets/Scripts/Visuals/Footprints.cs",
            "Assets/Scripts/Visuals/WeatherVisuals.cs",
            "Assets/Scripts/Visuals/TintController.cs",
            "Assets/Scripts/Visuals/LightingOverlay.cs",
            "Assets/Scripts/World/Nature/WhiteWinterEffects.cs",
            "Assets/Scripts/World/Buildings/Features/Hearth.cs",
            "Assets/Scripts/World/Weather",
            "Assets/Scripts/World/Climate",
            // items that are not in the game any more (nothing drops, sells or uses them)
            "Assets/Data/World/Spawnables/BoneDust.asset",
            "Assets/Data/World/Spawnables/Wool.asset",
        };

        static void BuildKon21(GameplaySettings settings)
        {
            // 1) removed systems: their files go
            var gone = new List<string>();
            foreach (var path in Kon21Obsolete)
            {
                if (!AssetDatabase.IsValidFolder(path) && AssetDatabase.LoadMainAssetAtPath(path) == null) continue;
                if (AssetDatabase.DeleteAsset(path)) gone.Add(path);
            }
            if (gone.Count > 0) Debug.Log("[King of Nothing] Left-over files of removed systems deleted: " + string.Join(", ", gone));

            // 2) the developer palette knows what the world and the characters put down
            var map = AssetDatabase.LoadAssetAtPath<MapGenerationSettings>(SettingsPath);
            if (map == null) return;
            var extra = new List<SpawnableDefinition>();
            var sp = settings.special;
            if (sp != null)
            {
                if (sp.cactusDefinitions != null) extra.AddRange(sp.cactusDefinitions);
                extra.Add(sp.giantSkullDefinition);
            }
            var c = settings.characters;
            if (c != null)
            {
                extra.Add(c.berry);
                extra.Add(c.torchUnlit);
                extra.Add(c.torch);
                extra.Add(c.torchBurned);
                extra.Add(c.skull);
            }
            bool changed = false;
            foreach (var d in extra)
            {
                if (d == null || map.extraDeveloperObjects.Contains(d)) continue;
                map.extraDeveloperObjects.Add(d);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(map);
        }
    }
}
