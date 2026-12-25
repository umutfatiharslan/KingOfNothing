using KingOfNothing.World;
using UnityEditor;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon23 (third test round): the kingdom starts with more bread (120, about six days for the first three villagers)
    /// so the first bakery can be built in time. A value changed by hand in the Inspector is kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        /// <summary>The data version the builder brings the assets to; RTSMapGenerator runs the builder by itself when it is newer.</summary>
        public const int AssetsVersion = 30;

        const int OldStartingBread = 30;
        const int NewStartingBread = 120;

        const string TowerSheet = GoblinFolder + "Buildings/Wood_Tower/Wood_Tower_Red.png";

        /// <summary>
        /// The goblins' watchtower picture is a strip of four frames (its cloths wave): cut into its frames, so one
        /// tower is drawn as one tower.
        /// </summary>
        static void BuildGoblinTower25()
        {
            var tower = AssetDatabase.LoadAssetAtPath<SpawnableDefinition>($"{SpawnableFolder}/GoblinTower.asset");
            var texture = AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(TowerSheet);
            if (tower == null || texture == null) return;
            const int count = 4;
            int w = texture.width / count;
            var slices = new System.Collections.Generic.List<(string, UnityEngine.RectInt)>();
            for (int i = 0; i < count; i++) slices.Add(($"Wood_Tower_Red_{i}", new UnityEngine.RectInt(i * w, 0, w, texture.height)));
            var cut = TilesetSlicer.EnsureNamedSlices(TowerSheet, slices);
            var frames = new System.Collections.Generic.List<UnityEngine.Sprite>();
            for (int i = 0; i < count; i++)
                if (cut.TryGetValue($"Wood_Tower_Red_{i}", out var sp) && sp != null) frames.Add(sp);
            if (frames.Count == 0) return;
            tower.EditorSetFrames(frames.ToArray(), true);
            EditorUtility.SetDirty(tower);
        }

        static void BuildKon23(GameplaySettings settings)
        {
            BuildGoblinTower25();
            // the watchers side by side on the deck, not in one another
            var goblins = settings != null ? settings.goblins : null;
            if (goblins != null && UnityEngine.Mathf.Approximately(goblins.towerPerchSpread, 0.32f))
            {
                goblins.towerPerchSpread = 0.5f;
                EditorUtility.SetDirty(goblins);
            }
            // the starting bread (120) has to fit into one place of the Castle's store
            if (settings != null && settings.buildMenu != null)
                foreach (var b in settings.buildMenu)
                    if (b != null && b.buildingType == BuildingType.Castle && b.slotCapacity == 100)
                    {
                        b.slotCapacity = 150;
                        EditorUtility.SetDirty(b);
                    }
            var c = settings != null ? settings.characters : null;
            if (c != null && c.startingBread == OldStartingBread)
            {
                c.startingBread = NewStartingBread;
                EditorUtility.SetDirty(c);
            }
            // the small bushes of the green land (the frozen map has none; the world puts them down)
            var sp = settings != null ? settings.special : null;
            if (sp != null && (sp.smallBushDefinitions == null || sp.smallBushDefinitions.Length == 0))
            {
                var small = new System.Collections.Generic.List<SpawnableDefinition>();
                for (int n = 1; n <= 3; n++)
                {
                    var d = AssetDatabase.LoadAssetAtPath<SpawnableDefinition>($"Assets/Data/World/Spawnables/SmallBush{n}.asset");
                    if (d != null) small.Add(d);
                }
                sp.smallBushDefinitions = small.ToArray();
                EditorUtility.SetDirty(sp);
            }
            // an older version of the asset still gave 0.10 for an Ancient Inscription (the rule is +0.15)
            var s = settings != null ? settings.stats : null;
            if (s != null && UnityEngine.Mathf.Approximately(s.inscriptionBonus, 0.1f))
            {
                s.inscriptionBonus = 0.15f;
                EditorUtility.SetDirty(s);
            }
        }
    }
}
