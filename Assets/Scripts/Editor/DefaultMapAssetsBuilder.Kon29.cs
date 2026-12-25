using KingOfNothing.Goblins;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon29: six of ten goblins leave a skull (before: one of ten). Only the four common kinds that still have the old
    /// value change; chiefs always leave one, babies never do. A value changed by hand in the Inspector is kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const float OldGoblinSkull = 0.1f;

        static void BuildKon29()
        {
            var g = AssetDatabase.LoadAssetAtPath<GoblinSettings>(GoblinSettings.DefaultPath);
            if (g == null) return;
            bool changed = false;
            foreach (var type in new[] { GoblinType.Normal, GoblinType.Torch, GoblinType.Dynamite, GoblinType.TNT })
            {
                var block = g.Stats(type);
                if (block == null || !Mathf.Approximately(block.skullChance, OldGoblinSkull)) continue;
                block.skullChance = GoblinStatBlock.CommonSkullChance;
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(g);
        }
    }
}
