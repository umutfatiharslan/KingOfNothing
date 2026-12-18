using System;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// Bushes, wild vegetables (pumpkin, red mushroom) and fruit bushes (Hayvanlar ve Bitkiler, Zaman: gatherables).
    /// A fruit bush or a wild vegetable is not used up: after picking it grows back in 3 days (all year); a plain
    /// bush that is cut is gone.
    /// </summary>
    public class Gatherable : ResourceNode
    {
        [Serializable]
        class State
        {
            public bool picked;
            public float regrowHours;
        }

        State st = new State();
        PlaceholderVisual fruit;
        float lastSaved;
        bool lookDirty = true;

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
        public override bool CanBeHit => base.CanBeHit && !st.picked;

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

        void Update()
        {
            if (st.picked)
            {
                st.regrowHours -= GameClock.HoursFromSeconds(Time.deltaTime);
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

        void RefreshLook()
        {
            lookDirty = false;
            var tint = Definition != null ? Definition.Tint : Color.white;
            float alpha = st.picked && !IsFruitBush ? 0.35f : 1f;
            foreach (var r in Renderers)
            {
                if (r == null || (fruit != null && r.transform.IsChildOf(fruit.transform))) continue;
                r.color = new Color(tint.r, tint.g, tint.b, alpha);
            }
            if (!IsFruitBush) return;
            bool ripe = !st.picked;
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

        public override string SaveKeptState() => !st.picked ? null : JsonUtility.ToJson(st);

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
