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
    /// Bushes, small bushes, mushrooms and wild vegetables (Hayvanlar ve Bitkiler, Zaman: gatherables).
    /// A plant whose asset has growth stages grows stage after stage (1Bush1 → 1Bush2 → 1Bush3...), each plant in one
    /// of the asset's colours (chosen by its place). A bush that bears (Bush_Berries) gets its berries some hours after
    /// the last stage: "Topla" then picks the berries (the bush stays and bears again); a bush without berries is cut
    /// (it is gone). A mushroom or a wild vegetable is not used up: after picking it grows again from the first stage.
    /// Growth needs no saving while nothing happens to a plant: its age comes from its place, only a picked or
    /// replanted plant remembers its own times.
    /// </summary>
    public class Gatherable : ResourceNode
    {
        [Serializable]
        class State
        {
            public bool picked;
            public float regrowHours;
            // growth: when the plant started (game hours) and when its fruit was picked last; set = remembered
            public bool timed;
            public float bornAt;
            public float pickedAt = -1f;
        }

        State st = new State();
        float lastSaved;
        bool lookDirty = true;
        GrowthLook look;
        int shownStage = -1;
        SpriteRenderer body;
        SpriteRenderer fruit;
        float pickedFruitAt = -100f;
        float nextGrowthCheck;

        static WorldRules R => WorldRules.Current;

        // ------------------------------------------------------------------ growth

        public bool Grows => Definition != null && Definition.Grows && Look != null;

        /// <summary>The colour of this plant (the same for the same place).</summary>
        GrowthLook Look
        {
            get
            {
                if (look != null || Definition == null || !Definition.Grows) return look;
                var looks = Definition.GrowthLooks;
                int usable = 0;
                foreach (var l in looks) if (l != null && l.stages != null && l.stages.Length > 0) usable++;
                if (usable == 0) return null;
                int pick = (int)(Hash(Cell, 7) * usable) % usable;
                foreach (var l in looks)
                {
                    if (l == null || l.stages == null || l.stages.Length == 0) continue;
                    if (pick-- == 0) { look = l; break; }
                }
                return look;
            }
        }

        static float Hash(Vector2Int c, int salt)
        {
            unchecked
            {
                uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        int StageCount => Look != null ? Look.stages.Length : 0;
        float StageHours => Definition != null ? Mathf.Max(0.1f, Definition.GrowthStageHours) : 24f;
        float GrownAt => (StageCount - 1) * StageHours;

        /// <summary>When the plant started growing: its own time, or for a wild plant an age that comes from its place.</summary>
        float BornAt
        {
            get
            {
                if (st.timed) return st.bornAt;
                // wild plants of the map: of every age, most of them grown, some with berries already
                float span = GrownAt + (Definition != null && Definition.BearsFruit ? Definition.FruitHours * 1.5f : StageHours);
                return -Hash(Cell, 3) * span * 1.4f;
            }
        }

        /// <summary>0 = the first (smallest) stage.</summary>
        public int Stage
        {
            get
            {
                int n = StageCount;
                if (n <= 1) return 0;
                float age = GameClock.Now - BornAt;
                return Mathf.Clamp(Mathf.FloorToInt(age / StageHours), 0, n - 1);
            }
        }

        public bool FullyGrown => !Grows || Stage >= StageCount - 1;

        /// <summary>The bush bears its berries now.</summary>
        public bool HasFruit
        {
            get
            {
                if (!Grows || Definition == null || !Definition.BearsFruit || !FullyGrown) return false;
                // never picked (0): only its age counts, so a wild bush of a new world can bear berries already
                float from = BornAt + GrownAt;
                if (st.pickedAt > 0f) from = Mathf.Max(from, st.pickedAt);
                return GameClock.Now - from >= Definition.FruitHours;
            }
        }

        public override int LookState => base.LookState + (st.picked ? 2 : 0) + (HasFruit ? 4 : 0) + Stage * 8;

        public bool BearsFruit => Grows && Definition != null && Definition.BearsFruit;

        /// <summary>Starts the plant again from its first stage (a picked mushroom, a new plant).</summary>
        public void Replant()
        {
            st.timed = true;
            st.bornAt = GameClock.Now;
            st.pickedAt = -1f;
            st.picked = false;
            SetHealth(MaxHealth, false);
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        // ------------------------------------------------------------------ gathering

        /// <summary>Grows back after picking (mushrooms and wild vegetables).</summary>
        public bool Regrows => Definition != null && (Definition.Kind == WorldObjectKind.Mushroom || Definition.Kind == WorldObjectKind.Pumpkin);
        public bool Picked => st.picked;

        // a growing mushroom is picked only when it is grown; a bush whose berries were just picked is left alone for a
        // moment (the worker's "Topla" ends there instead of cutting the bush)
        public override bool CanBeHit => base.CanBeHit && !st.picked && (!Grows || !Regrows || FullyGrown) && Time.time - pickedFruitAt > 1.5f;

        public override void ApplyHit(int power, GameObject instigator)
        {
            if (power > 0 && HasFruit && CanBeHit)
            {
                PickFruit();
                return;
            }
            base.ApplyHit(power, instigator);
        }

        /// <summary>The berries come off (items on the ground); the bush stays and bears again later.</summary>
        void PickFruit()
        {
            var def = Definition;
            var map = MapData.Instance;
            st.timed = true;
            st.bornAt = BornAt;
            st.pickedAt = GameClock.Now;
            pickedFruitAt = Time.time;
            HitShake.Play(this);
            if (def != null && def.FruitItem != null && map != null && map.IsReady)
                ItemDropper.Drop(new System.Collections.Generic.List<DropEntry> { new DropEntry(def.FruitItem, Mathf.Max(1, def.FruitAmount)) },
                    Area, transform.parent, map);
            lookDirty = true;
            RaiseKeptStateChanged();
        }

        protected override void OnDepleted(GameObject instigator)
        {
            if (!Regrows)
            {
                base.OnDepleted(instigator);
                return;
            }
            // a growing mushroom starts again from its smallest stage
            if (Grows)
            {
                Replant();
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
            // growth is looked at about once a second (thousands of plants)
            if (Grows && Time.time >= nextGrowthCheck)
            {
                nextGrowthCheck = Time.time + 0.8f + UnityEngine.Random.value * 0.4f;
                int stage = Stage;
                bool fruit = HasFruit;
                if (stage != shownStage || fruit != (this.fruit != null && this.fruit.enabled)) lookDirty = true;
            }
            if (lookDirty) RefreshLook();
        }

        void RefreshLook()
        {
            lookDirty = false;
            if (Grows) ShowStage();
            var tint = Definition != null ? Definition.Tint : Color.white;
            float alpha = st.picked ? 0.35f : 1f;
            foreach (var r in Renderers)
            {
                if (r == null) continue;
                r.color = new Color(tint.r, tint.g, tint.b, alpha);
            }
        }

        /// <summary>The picture of the current stage (all stages of a colour share one canvas: the plant stays in place).</summary>
        void ShowStage()
        {
            if (body == null) body = GetComponent<SpriteRenderer>();
            if (body == null) return;
            int stage = Stage;
            var sprite = Look.stages[Mathf.Clamp(stage, 0, Look.stages.Length - 1)];
            if (sprite != null && body.sprite != sprite)
            {
                body.sprite = sprite;
                var p = WorldObjectFactory.SpritePosition(Definition, sprite, Cell, Offset);
                transform.position = new Vector3(p.x, p.y, transform.position.z);
            }
            shownStage = stage;
            bool fruitShown = HasFruit;
            if (fruitShown && fruit == null && Definition.FruitOverlay != null)
            {
                var go = new GameObject("Berries");
                go.transform.SetParent(transform, false);
                fruit = go.AddComponent<SpriteRenderer>();
                fruit.sprite = Definition.FruitOverlay;
                var o = Definition.FruitOverlayOffset;
                float scale = Mathf.Max(0.0001f, Definition.VisualScale);
                go.transform.localPosition = new Vector3(o.x / scale, o.y / scale, 0f);
                InvalidateRenderers();
            }
            if (fruit != null)
            {
                fruit.enabled = fruitShown;
                fruit.sortingOrder = body.sortingOrder + 1;
            }
        }

        void LateUpdate()
        {
            // the berries stay just in front of the bush (sorting can change when the object moves)
            if (fruit != null && body != null && fruit.sortingOrder != body.sortingOrder + 1) fruit.sortingOrder = body.sortingOrder + 1;
        }

        public override string SaveKeptState() => !st.picked && !st.timed ? null : JsonUtility.ToJson(st);

        public override void LoadKeptState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var s = JsonUtility.FromJson<State>(json);
                if (s != null) st = s;
            }
            catch (Exception) { }
            // a bush picked for its fruit in an older save is a plain bush again
            if (st.picked && !Regrows) st = new State();
            // a growing plant: an old "picked" means it starts again from the first stage
            if (st.picked && Grows)
            {
                st.picked = false;
                st.timed = true;
                st.bornAt = GameClock.Now;
            }
            if (st.picked && Health > 0) SetHealth(0, false);
            lookDirty = true;
        }
    }
}
