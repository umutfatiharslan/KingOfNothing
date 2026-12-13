using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Lore
{
    /// <summary>One Universe Lore entry of the Archive (Evren Bilgisi; opened by the scrolls named in it).</summary>
    public sealed class LoreEntry
    {
        public string Section;
        public string Title;
        public string Text;
        public string Where;
        public int[] Scrolls;
    }

    public static partial class LoreDatabase
    {
        static List<LoreEntry> cache;

        public static IReadOnlyList<LoreEntry> Entries
        {
            get
            {
                if (cache == null) cache = new List<LoreEntry>(All());
                return cache;
            }
        }
    }

    /// <summary>
    /// The Archive (Arşiv): what the village has read and learned. Read scrolls (re-readable here, without effect),
    /// the Universe Lore entries they opened, the creatures met, the places marked on the map. Each scroll is found
    /// only once per world. Saved with the game.
    /// </summary>
    public static class Archive
    {
        [Serializable]
        public class Marker
        {
            public string name;
            public float x, y;
        }

        [Serializable]
        class State
        {
            public List<int> read = new List<int>();
            public List<int> found = new List<int>();
            public List<string> lore = new List<string>();
            public List<string> creatures = new List<string>();
            public List<Marker> markers = new List<Marker>();
            public List<string> facts = new List<string>();
        }

        static State st = new State();
        static bool hooked;
        static readonly List<GameObject> markerObjects = new List<GameObject>();
        public static event Action Changed;

        public static IReadOnlyList<int> Read => st.read;
        public static bool HasRead(int number) => st.read.Contains(number);
        public static bool WasFound(int number) => st.found.Contains(number);
        public static bool LoreOpen(string title) => st.lore.Contains(title);
        public static IReadOnlyList<string> Creatures => st.creatures;
        public static IReadOnlyList<Marker> Markers => st.markers;
        public static IReadOnlyList<string> Facts => st.facts;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("archive", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("archive");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                RebuildMarkers();
                Changed?.Invoke();
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                RebuildMarkers();
                Changed?.Invoke();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            Changed = null;
            markerObjects.Clear();
        }

        /// <summary>A scroll appeared in the world (it never appears twice).</summary>
        public static void MarkFound(int number)
        {
            if (!st.found.Contains(number)) st.found.Add(number);
        }

        /// <summary>A scroll was read: into the Archive, with the lore entries it opens.</summary>
        public static void MarkRead(int number)
        {
            MarkFound(number);
            if (!st.read.Contains(number)) st.read.Add(number);
            foreach (var e in LoreDatabase.Entries)
                if (e.Scrolls != null && Array.IndexOf(e.Scrolls, number) >= 0) UnlockLore(e.Title);
            Changed?.Invoke();
        }

        public static void UnlockLore(string title)
        {
            if (string.IsNullOrEmpty(title) || st.lore.Contains(title)) return;
            st.lore.Add(title);
            Changed?.Invoke();
        }

        /// <summary>A creature the village has met (the Archive's creature rows).</summary>
        public static void Meet(string creature)
        {
            if (string.IsNullOrEmpty(creature) || st.creatures.Contains(creature)) return;
            st.creatures.Add(creature);
            Changed?.Invoke();
        }

        /// <summary>A hidden rule the village now knows (an edict, a document).</summary>
        public static void LearnFact(string fact)
        {
            if (string.IsNullOrEmpty(fact) || st.facts.Contains(fact)) return;
            st.facts.Add(fact);
            Changed?.Invoke();
        }

        /// <summary>A place marked on the map (a red pin with its name above it).</summary>
        public static void Mark(string name, Vector2 where)
        {
            foreach (var m in st.markers) if (m.name == name) return;
            st.markers.Add(new Marker { name = name, x = where.x, y = where.y });
            MakeMarker(name, where);
            Changed?.Invoke();
        }

        static void RebuildMarkers()
        {
            foreach (var o in markerObjects) if (o != null) UnityEngine.Object.Destroy(o);
            markerObjects.Clear();
            foreach (var m in st.markers) MakeMarker(m.name, new Vector2(m.x, m.y));
        }

        static void MakeMarker(string name, Vector2 where)
        {
            var go = new GameObject("Map Marker " + name);
            go.transform.position = where;
            var pinHost = new GameObject("Pin");
            pinHost.transform.SetParent(go.transform, false);
            var pin = pinHost.AddComponent<SpriteRenderer>();
            pin.sprite = KingOfNothing.Utilities.ProceduralSprites.BottomSquare;
            pin.color = new Color(0.75f, 0.22f, 0.17f, 0.9f);
            pin.sortingOrder = short.MaxValue - 15;
            pinHost.transform.localScale = new Vector3(0.15f, 0.9f, 1f);
            WorldText.CreateShadowed(go.transform, "Label", name, new Vector3(0f, 1.1f, 0f), 0.12f, Color.white, short.MaxValue - 14);
            markerObjects.Add(go);
        }
    }
}
