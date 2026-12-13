using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    /// <summary>
    /// A part of a building that only some building types have (a house's hearth, a field's crop, the fire of a
    /// campfire...). Features live next to the Building component, keep their own saved state (stored with the
    /// building's items, outside the undo history) and may add lines to the building's info window.
    /// </summary>
    public abstract class BuildingFeature : MonoBehaviour
    {
        public Building Host { get; private set; }

        /// <summary>Name of the saved state (unique per building).</summary>
        public abstract string Key { get; }

        /// <summary>The saved state (JSON) or null when there is nothing to keep.</summary>
        public virtual string Save() => null;

        public virtual void Load(string json) { }

        /// <summary>Lines for the building window (Turkish).</summary>
        public virtual void Describe(List<string> lines) { }

        internal void Bind(Building host)
        {
            Host = host;
            OnAttached();
        }

        protected virtual void OnAttached() { }

        /// <summary>The saved state changed: the map file is written again soon.</summary>
        protected void Changed()
        {
            if (Host != null) Host.MarkKeptChanged();
        }

        protected static T FromJson<T>(string json) where T : class
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (Exception) { return null; }
        }
    }

    /// <summary>Adds the features of a building type (called once when the building is created).</summary>
    public static class BuildingFeatures
    {
        public static void Attach(Building b)
        {
            if (b == null || b.Info == null) return;
            switch (b.Type)
            {
                case BuildingType.House: Add<Hearth>(b); break;
                case BuildingType.Furnace: Add<BakeryFire>(b); break;
                case BuildingType.Campfire:
                case BuildingType.TorchPole: Add<FuelFire>(b); break;
                case BuildingType.Field: Add<FieldPlot>(b); break;
                case BuildingType.Fence:
                case BuildingType.Gate: Add<FencePiece>(b); break;
                case BuildingType.Scarecrow: Add<TrainingDummy>(b); break;
            }
        }

        static void Add<T>(Building b) where T : BuildingFeature
        {
            var f = b.GetComponent<T>();
            if (f == null) f = b.gameObject.AddComponent<T>();
            f.Bind(b);
        }

        public static T Of<T>(Building b) where T : BuildingFeature => b != null ? b.GetComponent<T>() : null;
    }
}
