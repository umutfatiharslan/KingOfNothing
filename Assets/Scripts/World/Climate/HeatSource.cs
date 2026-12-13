using System.Collections.Generic;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.World.Climate
{
    /// <summary>How warm a place is for the cold rules (Zaman 3.4).</summary>
    public enum Warmth
    {
        /// <summary>Outdoors, no heat around.</summary>
        Open,
        /// <summary>Inside a building without fire.</summary>
        Indoors,
        /// <summary>Next to a heat source (campfire, torch pole, fire carrier, burning object, bakery's surroundings).</summary>
        NextToHeat,
        /// <summary>Inside a house with a burning hearth, or inside a running bakery.</summary>
        WarmHouse,
    }

    /// <summary>
    /// Something that warms (Zaman 3.4): a house hearth with fuel, a running bakery, a campfire, a torch pole, a fire
    /// carrier's torch, a burning tree / building. The Night Lantern is not real heat: they
    /// only multiply the cold gain around them (half / none).
    /// </summary>
    public class HeatSource : MonoBehaviour
    {
        public static readonly List<HeatSource> All = new List<HeatSource>();

        [Tooltip("Cells around the source that count as 'next to heat'.")]
        public float radius = 3f;
        [Tooltip("Burning now (fuel, running, lit).")]
        public bool lit = true;
        [Tooltip("The inside of this building is a warm house while lit (hearth, bakery).")]
        public Building interior;
        [Tooltip("Not real heat: multiplies the cold gain in the radius (Night Lantern 0.5).")]
        public bool onlyColdMultiplier;
        [Range(0f, 1f)] public float coldMultiplier = 1f;
        public Vector2 offset;

        public Vector2 Point => (Vector2)transform.position + offset;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static HeatSource Add(GameObject host, float radius, Building interior = null)
        {
            var h = host.GetComponent<HeatSource>();
            if (h == null) h = host.AddComponent<HeatSource>();
            h.radius = radius;
            h.interior = interior;
            return h;
        }

        /// <summary>Warmth at a point for a character (inside the given building or outdoors).</summary>
        public static Warmth WarmthAt(Vector2 point, Building host, out float coldMultiplier)
        {
            coldMultiplier = 1f;
            var best = host != null ? Warmth.Indoors : Warmth.Open;
            foreach (var h in All)
            {
                if (h == null || !h.isActiveAndEnabled) continue;
                if (h.onlyColdMultiplier)
                {
                    if (!h.lit) continue;
                    if ((h.Point - point).sqrMagnitude <= h.radius * h.radius) coldMultiplier = Mathf.Min(coldMultiplier, h.coldMultiplier);
                    continue;
                }
                if (!h.lit) continue;
                if (host != null && h.interior == host)
                {
                    best = Warmth.WarmHouse;
                    continue;
                }
                if (best < Warmth.NextToHeat && (h.Point - point).sqrMagnitude <= h.radius * h.radius) best = Warmth.NextToHeat;
            }
            return best;
        }

        /// <summary>Nearest lit real heat source (freezing villagers walk there by themselves).</summary>
        public static HeatSource Nearest(Vector2 point, float maxDistance = 60f)
        {
            HeatSource best = null;
            float bestD = maxDistance * maxDistance;
            foreach (var h in All)
            {
                if (h == null || !h.lit || h.onlyColdMultiplier) continue;
                float d = (h.Point - point).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = h;
                }
            }
            return best;
        }
    }
}
