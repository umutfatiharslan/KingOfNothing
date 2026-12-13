using System;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// Bushes, wild vegetables (pumpkin, red mushroom) and fruit bushes (Hayvanlar ve Bitkiler, Zaman: gatherables).
    /// A fruit bush or a wild vegetable is not used up: after picking it grows back (3 days x the season: Spring
    /// x1.33, Winter x0); a plain bush that is cut is gone. In a Summer drought of 5+ an unwatered bush withers (pale
    /// yellow, no fruit, catches fire first). Rain makes it green again.
    /// </summary>
    public class Gatherable : ResourceNode
    {
        [Serializable]
        class State
        {
            public bool picked;
            public float regrowHours;
            public bool withered;
            public int wateredDay = -10;
        }

        State st = new State();
        PlaceholderVisual fruit;
        float lastSaved;
        bool lookDirty = true;

        static readonly Color WitheredTint = new Color(0.79f, 0.71f, 0.42f);
        static WorldRules R => WorldRules.Current;

        public bool IsFruitBush
        {
            get
            {
                var d = Definition;
                var fruitItem = CharacterSettings.Current.fruit;
                if (d == null || d.Kind != WorldObjectKind.Bush || d.Drops == null || fruitItem == null) return false;
                foreach (var drop in d.Drops) if (drop != null && drop.item == fruitItem) return true;
                return false;
            }
        }

        /// <summary>Grows back after picking (fruit bushes and wild vegetables).</summary>
        public bool Regrows => IsFruitBush || (Definition != null && (Definition.Kind == WorldObjectKind.Mushroom || Definition.Kind == WorldObjectKind.Pumpkin));
        public bool Picked => st.picked;
        public bool IsWitheredNow => st.withered;
        public override bool CanBeHit => base.CanBeHit && !st.picked && !st.withered;

        public static bool IsWithered(WorldObject o) => o is Gatherable g && g.st.withered;

        public override void Initialize(SpawnableDefinition source, Vector2Int originCell, Vector2 cellOffset, MapData map)
        {
            base.Initialize(source, originCell, cellOffset, map);
            GameCalendar.DayStarted += OnDayStarted;
            WeatherSystem.FallingChanged += OnFallingChanged;
        }

        protected override void OnDestroy()
        {
            GameCalendar.DayStarted -= OnDayStarted;
            WeatherSystem.FallingChanged -= OnFallingChanged;
            base.OnDestroy();
        }

        protected override void OnDepleted(GameObject instigator)
        {
            if (!Regrows)
            {
                base.OnDepleted(instigator);
                return;
            }
            st.picked = true;
            st.regrowHours = R.gatherRegrowDays * 24f;
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        public void Water()
        {
            st.wateredDay = GameCalendar.Day;
            st.withered = false;
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        void Update()
        {
            if (st.picked && !st.withered)
            {
                st.regrowHours -= GameClock.HoursFromSeconds(Time.deltaTime) * R.Regrowth(GameCalendar.Season);
                if (st.regrowHours <= 0f)
                {
                    st.picked = false;
                    SetHealth(MaxHealth);
                    lookDirty = true;
                    RaiseKeptStateChanged();
                }
                else if (Mathf.Abs(lastSaved - st.regrowHours) >= 2f)
                {
                    lastSaved = st.regrowHours;
                    RaiseKeptStateChanged();
                }
            }
            if (lookDirty) RefreshLook();
        }

        void OnDayStarted(int day)
        {
            if (GameCalendar.Season != Season.Summer || WeatherSystem.CurrentDrought < R.witherDrought) return;
            var kind = Definition != null ? Definition.Kind : WorldObjectKind.Decoration;
            if (kind != WorldObjectKind.Bush) return;
            if (st.withered || st.wateredDay >= day - Mathf.CeilToInt(R.wateredDays)) return;
            st.withered = true;
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        void OnFallingChanged(bool falling)
        {
            if (!falling || !st.withered || !(WeatherSystem.RainingNow)) return;
            st.withered = false;
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        void RefreshLook()
        {
            lookDirty = false;
            var tint = Definition != null ? Definition.Tint : Color.white;
            if (st.withered) tint *= WitheredTint;
            float alpha = st.picked && !IsFruitBush ? 0.35f : 1f;
            foreach (var r in Renderers)
            {
                if (r == null || (fruit != null && r.transform.IsChildOf(fruit.transform))) continue;
                r.color = new Color(tint.r, tint.g, tint.b, alpha);
            }
            if (!IsFruitBush) return;
            bool ripe = !st.picked && !st.withered;
            if (ripe && fruit == null)
            {
                var go = new GameObject("Fruit");
                go.transform.SetParent(transform, false);
                var b = VisualBounds;
                fruit = PlaceholderVisual.Attach(go, PH.FruitOnBush, 1f, Vector2.zero, false, 1);
                go.transform.position = new Vector3(b.center.x, b.center.y, 0f);
                fruit.SetLabelVisible(false);
                InvalidateRenderers();
            }
            if (fruit != null) fruit.SetVisible(ripe);
        }

        public override string SaveKeptState() => !st.picked && !st.withered ? null : JsonUtility.ToJson(st);

        public override void LoadKeptState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var s = JsonUtility.FromJson<State>(json);
                if (s != null) st = s;
            }
            catch (Exception) { }
            if (st.picked && Health > 0) SetHealth(0, false);
            lookDirty = true;
        }
    }
}
