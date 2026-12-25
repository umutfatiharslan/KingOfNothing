using System.Collections.Generic;
using System.Linq;
using KingOfNothing.Characters;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEditor;
using UnityEngine;

namespace KingOfNothing.EditorTools
{
    /// <summary>
    /// kon20 (Assets_2): plants grow stage by stage in their colours — the bushes (1Bush1..3 ... 6Bush1..3) bear berries
    /// (Bush_Berries) after their third stage, the small bushes (1Mini_Bush1..2 ... 7Mini_Bush1..2), the mushrooms
    /// (Red / Blue / Green / Brown, stages 1..3); the cacti of the desert; the bread picture. Each asset is updated
    /// once (data version 20); Inspector changes made afterwards are kept.
    /// </summary>
    public static partial class DefaultMapAssetsBuilder
    {
        const int Kon20Version = 20;
        const string PlantFolder = GameAssets + "Plants/";

        static bool Needs20(SpawnableDefinition a) => a != null && (overwrite || a.EditorDataVersion < Kon20Version);

        static void Done20(SpawnableDefinition a)
        {
            if (a == null) return;
            a.EditorSetDataVersion(Kon20Version);
            EditorUtility.SetDirty(a);
        }

        static void BuildKon20(Spawnables s, Items15 it, GameplaySettings settings)
        {
            var c = settings.characters;

            // Bread: Bread.png instead of the placeholder square
            var bread = Picture(ItemArtFolder + "Bread.png");
            if (bread != null && Needs20(it.Bread))
            {
                it.Bread.EditorSetFrames(new[] { bread }, false);
                it.Bread.EditorSetPlaceholder("");
                Done20(it.Bread);
            }

            // The berries of the bushes (an item, food)
            var berryPicture = Picture(ItemArtFolder + "Berry.png");
            SpawnableDefinition berry = null;
            if (berryPicture != null)
            {
                berry = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/Berry.asset", out bool fresh);
                if (fresh || Needs20(berry))
                {
                    berry.EditorSetup("Yaban Yemişi", WorldObjectKind.Item, new[] { berryPicture }, Vector2Int.one, 0.1f, false, false, ResourceType.None, -1, 1);
                    berry.EditorSetPlaceholder("");
                    berry.EditorSetMovement(true, 1f, new Vector2(0.4f, 0.3f), new Vector2(0f, -0.1f), false);
                    berry.EditorSetGameplay(GameplayDataVersion, -1, new List<DropEntry> { new DropEntry(berry, 1) }, 10, true, null);
                    berry.EditorSetFood(8, false);
                    berry.EditorSetFreshness(3f, 0);
                    Done20(berry);
                }
                if (c != null && (overwrite || c.berry == null))
                {
                    c.berry = berry;
                    EditorUtility.SetDirty(c);
                }
            }

            // A plant drawn with its stages: one canvas for every stage of a colour, its foot at the bottom
            void Grow(SpawnableDefinition d, string displayName, List<GrowthLook> looks, float stageHours, Sprite overlay, SpawnableDefinition fruit)
            {
                if (d == null || looks.Count == 0 || !Needs20(d)) return;
                var first = looks[0].stages[0];
                d.EditorSetup(displayName, d.Kind, new[] { first }, d.Footprint, 0.02f, false, d.BlocksBuilding, d.ResourceType, d.MaxHealth, d.YieldAmount);
                d.EditorSetPlaceholder("");
                d.EditorSetVisualScale(1f);
                d.EditorClearDamagedFrames();
                // the berries sit a little above the middle of the third stage
                d.EditorSetGrowth(looks, stageHours, overlay, new Vector2(0f, 3.5f / 64f), fruit, 3, 36f);
                Done20(d);
            }

            List<GrowthLook> Looks(string folder, IEnumerable<int> colours, string file, int stages)
            {
                var list = new List<GrowthLook>();
                foreach (int n in colours)
                {
                    var frames = Enumerable.Range(1, stages).Select(k => Picture(folder + $"{n}{file}{k}.png")).ToArray();
                    if (frames.All(f => f != null)) list.Add(new GrowthLook { name = $"{n}{file}", stages = frames });
                }
                return list;
            }

            // Bushes: six colours, three stages, berries after the third
            var bushLooks = Looks(PlantFolder + "Bushes/", Enumerable.Range(1, 6), "Bush", 3);
            var berries = Picture(PlantFolder + "Bushes/Bush_Berries.png");
            for (int n = 1; n <= 4; n++) Grow(s.Bushes[n], "Çalı", bushLooks, 24f, berries, berry);

            // Small bushes: seven colours, two stages
            var miniLooks = Looks(PlantFolder + "Mini Bushes/", Enumerable.Range(1, 7), "Mini_Bush", 2);
            for (int n = 1; n <= 3; n++) Grow(s.SmallBushes[n], "Küçük Çalı", miniLooks, 24f, null, null);

            // Mushrooms: four colours, three stages (the picked mushroom, an item, is the small red one)
            var mushroomLooks = new List<GrowthLook>();
            foreach (var colour in new[] { "Red", "Blue", "Green", "Brown" })
            {
                var frames = Enumerable.Range(1, 3).Select(k => Picture(PlantFolder + $"Mushrooms/{colour}_Mushroom{k}.png")).ToArray();
                if (frames.All(f => f != null)) mushroomLooks.Add(new GrowthLook { name = colour + "_Mushroom", stages = frames });
            }
            for (int n = 2; n <= 3; n++) Grow(s.Mushrooms[n], "Mantar", mushroomLooks, 12f, null, null);
            var redSmall = Picture(PlantFolder + "Mushrooms/Red_Mushroom1.png");
            if (redSmall != null && Needs20(s.Mushrooms[1]))
            {
                var m = s.Mushrooms[1];
                m.EditorSetup("Mantar", m.Kind, new[] { redSmall }, m.Footprint, 0.02f, false, m.BlocksBuilding, m.ResourceType, m.MaxHealth, m.YieldAmount);
                m.EditorSetPlaceholder("");
                m.EditorSetVisualScale(1f);
                m.EditorClearDamagedFrames();
                Done20(m);
            }

            // Cacti: only in the desert (the world puts them down)
            var cacti = new List<SpawnableDefinition>();
            void Cactus(string file, string asset, string displayName, Vector2 hitbox)
            {
                var picture = Picture(PlantFolder + "Cacti/" + file);
                if (picture == null) return;
                var d = LoadOrCreate<SpawnableDefinition>($"{SpawnableFolder}/{asset}.asset", out bool fresh);
                if (fresh || Needs20(d))
                {
                    d.EditorSetup(displayName, WorldObjectKind.Decoration, new[] { picture }, Vector2Int.one, 0.02f, false, true, ResourceType.None, 10, 0);
                    d.EditorSetPlaceholder("");
                    d.EditorSetMovement(false, 1f, hitbox, new Vector2(0f, -0.1f), true);
                    Done20(d);
                }
                cacti.Add(d);
            }
            Cactus("Cactus.png", "Cactus", "Kaktüs", new Vector2(0.45f, 0.3f));
            Cactus("Cactus_Flower.png", "CactusFlower", "Çiçekli Kaktüs", new Vector2(0.45f, 0.3f));
            Cactus("Mini_Cactus.png", "MiniCactus", "Küçük Kaktüs", new Vector2(0.35f, 0.25f));
            Cactus("Mini_Cactus_Flower.png", "MiniCactusFlower", "Çiçekli Küçük Kaktüs", new Vector2(0.35f, 0.25f));
            var sp = settings.special;
            if (sp != null && cacti.Count > 0 && (overwrite || sp.cactusDefinitions == null || sp.cactusDefinitions.Length == 0))
            {
                sp.cactusDefinitions = cacti.ToArray();
                EditorUtility.SetDirty(sp);
            }
            BuildKon21(settings);
            BuildKon22();
            BuildKon23(settings);
            BuildKon28(s, settings);
            BuildKon29();
            BuildKon30(s);
        }
    }
}
