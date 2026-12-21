using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using UnityEngine;

namespace KingOfNothing.World.Features
{
    /// <summary>Keys of the named places of a world.</summary>
    public static class FeatureKeys
    {
        public const string SilverWillow = "silver_willow";
        public const string RedLake = "red_lake";
        public const string PurplePlain = "purple_plain";
        public const string SealedJars = "sealed_jars";
        public const string HillOfTheLiving = "hill_of_the_living";
        public const string FirstDeathScream = "first_death_scream";
        public const string ForestPiper = "forest_piper";
        public const string GruksDictionary = "gruk_dictionary";
        public const string GiantSheep = "giant_sheep";
        public const string LastJudgement = "last_judgement";
        public const string StrayCamp = "stray_camp";
        public const string Mercy = "mercy";
        public const string Ruin = "ruin";
        public const string GiantSkull = "giant_skull";
        public const string LanternBed = "lantern_bed";
        public const string SheepPleas = "sheep_pleas";
        public const string GiantBonePile = "giant_bone_pile";
        public const string BoneField = "giant_bone_field";
    }

    /// <summary>One named place of the world (a zone centre with its radius).</summary>
    [Serializable]
    public class FeaturePlace
    {
        public string key;
        public string name;
        public float x, y;
        public float radius;
        public int index;
        public Vector2 Center => new Vector2(x, y);
        public bool Contains(Vector2 p) => (p - Center).sqrMagnitude <= radius * radius;
    }

    /// <summary>
    /// The places a new world gets (rolled from the world seed by the generator and saved with the game): the
    /// exploration zones, the Red Lake, the First Death's Scream, the Forest Piper's woods, ruins, camps... Map scrolls
    /// reveal them, zone rules ask them.
    /// </summary>
    public static class WorldFeatures
    {
        [Serializable]
        class State
        {
            public List<FeaturePlace> places = new List<FeaturePlace>();
            public bool generated;
        }

        static State st = new State();
        static bool hooked;
        public static event Action Loaded;

        public static bool Generated => st.generated;
        public static IReadOnlyList<FeaturePlace> All => st.places;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("features", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("features");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                Loaded?.Invoke();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            Loaded = null;
        }

        public static void Clear()
        {
            st = new State();
        }

        public static void MarkGenerated() => st.generated = true;

        /// <summary>A new world's places were generated: systems that draw them rebuild (same as after loading).</summary>
        public static void NotifyLoaded() => Loaded?.Invoke();

        public static FeaturePlace Add(string key, string name, Vector2 at, float radius)
        {
            int index = 0;
            foreach (var p in st.places) if (p.key == key) index++;
            var place = new FeaturePlace { key = key, name = name, x = at.x, y = at.y, radius = radius, index = index };
            st.places.Add(place);
            return place;
        }

        public static FeaturePlace Find(string key)
        {
            foreach (var p in st.places) if (p.key == key) return p;
            return null;
        }

        public static List<FeaturePlace> FindAll(string key)
        {
            var list = new List<FeaturePlace>();
            foreach (var p in st.places) if (p.key == key) list.Add(p);
            return list;
        }

        /// <summary>The zone a point is in (first match), or null.</summary>
        public static FeaturePlace ZoneAt(Vector2 p, string key)
        {
            foreach (var place in st.places) if (place.key == key && place.Contains(p)) return place;
            return null;
        }
    }
}
