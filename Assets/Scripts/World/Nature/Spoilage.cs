using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// Freshness of a food pile lying on the ground (Zaman: food spoilage). The pile's colour fades as it ages; a
    /// rotten pile is greyish green and gives off a little green smoke. Stocked into a store, the pile keeps its days.
    /// </summary>
    public class ItemFreshness : MonoBehaviour
    {
        public float DaysLeft = -1f;
        public bool Rotten;
        WorldObject pile;
        float nextSmoke;

        static readonly Color RottenTint = new Color(0.486f, 0.518f, 0.388f);

        void Awake() => pile = GetComponent<WorldObject>();

        public void Age(float days)
        {
            if (Rotten || DaysLeft < 0f) return;
            DaysLeft -= days;
            if (DaysLeft <= 0f)
            {
                DaysLeft = 0f;
                Rotten = true;
            }
            Refresh();
        }

        public void Refresh()
        {
            if (pile == null || pile.Definition == null) return;
            float fresh = pile.Definition.FreshDays > 0f ? Mathf.Clamp01(DaysLeft / pile.Definition.FreshDays) : 1f;
            var baseTint = pile.Definition.Tint;
            var c = Rotten ? baseTint * RottenTint : Color.Lerp(baseTint * new Color(0.82f, 0.8f, 0.74f), baseTint, fresh);
            foreach (var r in pile.Renderers)
                if (r != null) r.color = new Color(c.r, c.g, c.b, r.color.a);
            var ph = GetComponent<PlaceholderVisual>();
            if (ph != null) ph.SetTint(Rotten ? RottenTint : Color.Lerp(new Color(0.82f, 0.8f, 0.74f), Color.white, fresh));
        }

        void Update()
        {
            if (!Rotten || pile == null || pile.IsCarried || Time.time < nextSmoke) return;
            nextSmoke = Time.time + UnityEngine.Random.Range(1.5f, 3f);
            Effects.RotSmoke(pile.GroundPoint + new Vector2(0f, 0.2f));
        }
    }

    /// <summary>
    /// Food spoilage (Zaman): every day at 00:00 every food batch in the stores and every food pile on the ground
    /// loses freshness (Autumn and Spring 1 day, Winter 0.5, Summer 1.25, White Winter 0.25). Rotten food fills half
    /// and only an Iron Stomach eats it. Flowing Load (Efficiency 15) keeps what its villager carries fresh.
    /// </summary>
    public static class Spoilage
    {
        [Serializable]
        class SavedPile
        {
            public int uid;
            public float days;
            public bool rotten;
        }

        [Serializable]
        class SavedState
        {
            public List<SavedPile> piles = new List<SavedPile>();
        }

        static bool hooked;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.DayStarted += OnDay;
            WorldObject.AnyCreated += OnCreated;
            CharacterSave.Saving += OnSaving;
            CharacterSave.Loaded += OnLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hooked = false;

        static void OnCreated(WorldObject o)
        {
            if (o == null || o.Definition == null || !o.Definition.Spoils || o.Definition.Kind != WorldObjectKind.Item) return;
            if (o.GetComponent<ItemFreshness>() != null) return;
            var f = o.gameObject.AddComponent<ItemFreshness>();
            f.DaysLeft = o.Definition.FreshDays;
        }

        /// <summary>Days left of a pile (for stocking it), or -1 = fresh.</summary>
        public static float DaysOf(WorldObject pile)
        {
            var f = pile != null ? pile.GetComponent<ItemFreshness>() : null;
            return f == null ? -1f : f.Rotten ? 0f : f.DaysLeft;
        }

        /// <summary>A pile made from stored food keeps the days of that food.</summary>
        public static void SetDays(WorldObject pile, float days)
        {
            if (pile == null || days < 0f) return;
            var f = pile.GetComponent<ItemFreshness>();
            if (f == null) f = pile.gameObject.AddComponent<ItemFreshness>();
            f.DaysLeft = days;
            f.Rotten = days <= 0f;
            f.Refresh();
        }

        static void OnDay(int day)
        {
            float days = WorldRules.Current.SpoilPerDay(GameCalendar.Season);
            foreach (var b in Building.All)
                if (b != null && b.IsUsable && b.Inventory != null) b.Inventory.Spoil(days);
            var map = MapData.Instance;
            if (map == null) return;
            foreach (var o in map.AllObjects)
            {
                var f = o != null ? o.GetComponent<ItemFreshness>() : null;
                if (f == null) continue;
                if (o.IsCarried && CarriedByFlowingLoad(o)) continue;
                f.Age(days);
            }
        }

        static bool CarriedByFlowingLoad(WorldObject pile)
        {
            foreach (var u in KingOfNothing.Units.Unit.All)
                if (u != null && u.Carrier != null && u.Carrier.Held == pile)
                    return u.Villager != null && u.Villager.Stats.Has(StatType.Efficiency, 15);
            return false;
        }

        static void OnSaving(CharacterSave.Data data)
        {
            var map = MapData.Instance;
            if (map == null) return;
            var s = new SavedState();
            foreach (var o in map.AllObjects)
            {
                var f = o != null ? o.GetComponent<ItemFreshness>() : null;
                if (f == null || o.Definition == null) continue;
                if (!f.Rotten && Mathf.Approximately(f.DaysLeft, o.Definition.FreshDays)) continue;
                s.piles.Add(new SavedPile { uid = o.Uid, days = f.DaysLeft, rotten = f.Rotten });
            }
            data.Set("freshness", s.piles.Count > 0 ? JsonUtility.ToJson(s) : null);
        }

        static void OnLoaded(CharacterSave.Data data)
        {
            var json = data.Get("freshness");
            var map = MapData.Instance;
            if (string.IsNullOrEmpty(json) || map == null) return;
            SavedState s;
            try { s = JsonUtility.FromJson<SavedState>(json); }
            catch (Exception) { return; }
            if (s == null || s.piles == null) return;
            foreach (var p in s.piles)
            {
                var o = map.FindObject(p.uid);
                if (o == null) continue;
                SetDays(o, p.rotten ? 0f : p.days);
            }
        }
    }
}
