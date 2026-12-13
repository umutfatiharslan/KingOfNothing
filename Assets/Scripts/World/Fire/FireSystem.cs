using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Climate;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.World.Fire
{
    public enum FireStage
    {
        Smoldering,
        Burning,
    }

    /// <summary>One object on fire: smoke first, then flames that hurt it, warm and light the area and spread.</summary>
    public class Burning : MonoBehaviour
    {
        public WorldObject Target { get; private set; }
        public FireStage Stage { get; private set; }
        public int BucketsLeft { get; set; }
        public float SmolderLeftHours { get; set; }
        float nextTick;
        float nextSmoke;
        SpriteRenderer flame;
        HeatSource heat;
        LightSource glow;

        public void Setup(WorldObject target, FireStage stage, int buckets, float smolderHours)
        {
            Target = target;
            BucketsLeft = buckets;
            SmolderLeftHours = smolderHours;
            SetStage(stage);
        }

        public void SetStage(FireStage stage)
        {
            Stage = stage;
            if (stage != FireStage.Burning) return;
            var box = Target != null ? Target.VisualBounds : new Bounds(transform.position, Vector3.one);
            float size = Mathf.Clamp(Mathf.Max(box.size.x, box.size.y) * 0.45f, 0.4f, 1.6f);
            if (flame == null) flame = Effects.Loop(transform, size > 0.9f ? FxKind.FireBig : FxKind.Fire, new Vector2(0f, Mathf.Max(0.2f, box.extents.y * 0.6f)), size, null, 3);
            heat = HeatSource.Add(gameObject, WorldRules.Current.burningHeatRadius);
            glow = LightSource.Add(gameObject, WorldRules.Current.burningHeatRadius + 1f, 1f);
            heat.lit = true;
            glow.lit = true;
            nextTick = Time.time + TickSeconds;
        }

        static float TickSeconds => WorldRules.Current.spreadIntervalMinutes / 60f * GameClockSettings.HourSeconds;

        void Update()
        {
            if (Target == null)
            {
                Destroy(this);
                return;
            }
            if (Stage == FireStage.Smoldering)
            {
                SmolderLeftHours -= GameClock.HoursFromSeconds(Time.deltaTime);
                if (Time.time >= nextSmoke)
                {
                    nextSmoke = Time.time + UnityEngine.Random.Range(0.5f, 0.9f);
                    Effects.SmolderSmoke(Target.GroundPoint + new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f), 0.2f));
                }
                if (SmolderLeftHours <= 0f) FireSystem.Flare(this);
                return;
            }
            if (Time.time < nextTick) return;
            nextTick = Time.time + TickSeconds;
            FireSystem.Tick(this);
        }

        void OnDestroy()
        {
            if (flame != null) Destroy(flame.gameObject);
            if (heat != null) Destroy(heat);
            if (glow != null) Destroy(glow);
        }
    }

    /// <summary>Hour length helper (the fire works in game minutes).</summary>
    static class GameClockSettings
    {
        public static float HourSeconds => MapData.Instance != null ? MapData.Instance.Gameplay.HourSeconds : 60f;
    }

    /// <summary>
    /// Summer fires and drought (Zaman). Every game hour from 11:00 to 17:00 in Summer, three random flammable
    /// objects of the explored land within 30 cells of a villager roll d20 >= 23 - Drought (at least 17): the winner
    /// smoulders for an hour (thin grey smoke); a villager pouring a bucket of water puts it out, otherwise it bursts
    /// into flames. A burning object loses health every 10 game minutes and rolls d20 against every flammable
    /// neighbour (Summer 8+, Autumn / Spring 11+, Winter 14+). Rain puts fires out. A wetted object does not catch
    /// fire that day. Priority of the fire: dry bushes and withered fields, then trees, then wooden buildings.
    /// </summary>
    public class FireSystem : MonoBehaviour
    {
        [Serializable]
        class SavedFire
        {
            public int uid;
            public int stage;
            public int buckets;
            public float smolder;
        }

        [Serializable]
        class SavedState
        {
            public List<SavedFire> fires = new List<SavedFire>();
            public List<int> wetUids = new List<int>();
            public int wetDay;
        }

        static FireSystem instance;
        static readonly Dictionary<WorldObject, Burning> fires = new Dictionary<WorldObject, Burning>();
        static readonly HashSet<int> wetToday = new HashSet<int>();
        static int wetDay = -1;
        static readonly List<WorldObject> Nearby = new List<WorldObject>();

        public static IEnumerable<Burning> All => fires.Values;
        public static int Count => fires.Count;
        static WorldRules R => WorldRules.Current;

        public static FireSystem Ensure()
        {
            if (instance != null) return instance;
            var host = GameClock.Ensure().gameObject;
            instance = host.GetComponent<FireSystem>();
            if (instance == null) instance = host.AddComponent<FireSystem>();
            return instance;
        }

        void OnEnable()
        {
            instance = this;
            GameCalendar.HourStarted += OnHour;
            GameCalendar.DayStarted += OnDay;
            WeatherSystem.FallingChanged += OnFallingChanged;
            CharacterSave.Saving += OnSaving;
            CharacterSave.Loaded += OnLoaded;
            CharacterSave.NewGameStarted += Clear;
        }

        void OnDisable()
        {
            GameCalendar.HourStarted -= OnHour;
            GameCalendar.DayStarted -= OnDay;
            WeatherSystem.FallingChanged -= OnFallingChanged;
            CharacterSave.Saving -= OnSaving;
            CharacterSave.Loaded -= OnLoaded;
            CharacterSave.NewGameStarted -= Clear;
            if (instance == this) instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            fires.Clear();
            wetToday.Clear();
            wetDay = -1;
            instance = null;
        }

        // ------------------------------------------------------------------ queries

        public static bool IsOnFire(WorldObject o) => o != null && fires.ContainsKey(o);
        public static Burning FireOf(WorldObject o) => o != null && fires.TryGetValue(o, out var b) ? b : null;
        public static bool IsWet(WorldObject o) => o != null && wetDay == GameCalendar.Day && wetToday.Contains(o.Uid);

        /// <summary>Stone, rock, soil, water, ore and stone buildings never burn; nor anything wetted today.</summary>
        public static bool IsFlammable(WorldObject o)
        {
            if (o == null || o.IsCarried || IsWet(o)) return false;
            if (o is Building b)
            {
                if (b.IsDepleted || b.IsTemplate) return false;
                switch (b.Type)
                {
                    case BuildingType.House:
                    case BuildingType.Storage:
                    case BuildingType.Fence:
                    case BuildingType.Gate:
                    case BuildingType.Scarecrow:
                    case BuildingType.TorchPole:
                    case BuildingType.School:
                    case BuildingType.ArmyHouse:
                        return true;
                    case BuildingType.Field:
                        var field = BuildingFeatures.Of<FieldPlot>(b);
                        return field != null && field.Flammable;
                    default:
                        return false;
                }
            }
            if (o is ResourceNode node && (node.IsDepleted || node.IsCollectable)) return false;
            var d = o.Definition;
            if (d == null) return false;
            if (d.Flammable) return true;
            return d.Kind == WorldObjectKind.Tree || d.Kind == WorldObjectKind.Bush;
        }

        static int Priority(WorldObject o)
        {
            if (o is Building b) return b.Type == BuildingType.Field ? 3 : 1;
            var kind = o.Definition != null ? o.Definition.Kind : WorldObjectKind.Decoration;
            if (kind == WorldObjectKind.Bush) return KingOfNothing.World.Nature.Gatherable.IsWithered(o) ? 4 : 3;
            if (kind == WorldObjectKind.Tree) return 2;
            return 1;
        }

        static int BucketsFor(WorldObject o)
        {
            if (o is Building b) return b.Type == BuildingType.Field ? R.bucketsBush : R.bucketsBuilding;
            var kind = o.Definition != null ? o.Definition.Kind : WorldObjectKind.Decoration;
            return kind == WorldObjectKind.Tree ? R.bucketsTree : R.bucketsBush;
        }

        /// <summary>The nearest fire within a distance (fire fighting work), or null.</summary>
        public static Burning Nearest(Vector2 from, float maxDistance)
        {
            Burning best = null;
            float bestD = maxDistance * maxDistance;
            foreach (var f in fires.Values)
            {
                if (f == null || f.Target == null) continue;
                float d = (f.Target.GroundPoint - from).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = f;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ starting and stopping

        /// <summary>Sets an object on fire: smouldering first (a bucket puts it out) or burning at once.</summary>
        public static bool Ignite(WorldObject target, bool smolder)
        {
            if (target == null || IsOnFire(target) || !IsFlammable(target)) return false;
            Ensure();
            var burning = target.gameObject.AddComponent<Burning>();
            burning.Setup(target, smolder ? FireStage.Smoldering : FireStage.Burning, smolder ? 1 : BucketsFor(target), R.smolderHours);
            fires[target] = burning;
            if (smolder) Witnesses(target.GroundPoint);
            return true;
        }

        /// <summary>The smoke turns into flames.</summary>
        internal static void Flare(Burning b)
        {
            if (b == null || b.Target == null) return;
            b.BucketsLeft = BucketsFor(b.Target);
            b.SetStage(FireStage.Burning);
            Witnesses(b.Target.GroundPoint);
        }

        /// <summary>A villager pours a bucket of water. True when the fire is out.</summary>
        public static bool Pour(WorldObject target, Villager by)
        {
            var b = FireOf(target);
            Effects.Play(FxKind.WaterSplash, target != null ? target.GroundPoint + new Vector2(0f, 0.3f) : Vector2.zero, 0.8f);
            if (b == null) return true;
            b.BucketsLeft--;
            by?.GainXp(StatType.Efficiency, 15f);
            if (b.BucketsLeft > 0) return false;
            Extinguish(target, true);
            by?.Say(PH.SymCheck, 0.4f);
            return true;
        }

        public static void Extinguish(WorldObject target, bool wet)
        {
            if (target == null) return;
            if (fires.TryGetValue(target, out var b))
            {
                fires.Remove(target);
                if (b != null) Destroy(b);
            }
            if (wet) MarkWet(target);
            Effects.Puff(target.GroundPoint + new Vector2(0f, 0.4f), new Color(0.7f, 0.7f, 0.72f, 0.6f), 0.3f, 1.1f, 1.6f, new Vector2(0f, 0.5f));
        }

        static void MarkWet(WorldObject o)
        {
            if (wetDay != GameCalendar.Day)
            {
                wetToday.Clear();
                wetDay = GameCalendar.Day;
            }
            wetToday.Add(o.Uid);
        }

        /// <summary>People nearby stop and look; sometimes a "!".</summary>
        static void Witnesses(Vector2 point)
        {
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead || v.Movement == null || v.Movement.IsHidden) continue;
                if (((Vector2)v.transform.position - point).sqrMagnitude > 36f) continue;
                BodyLanguage.Play(v, BodyCue.LookAround);
                v.Say(PH.SymAlert, 0.4f);
            }
        }

        // ------------------------------------------------------------------ burning

        internal static void Tick(Burning b)
        {
            var target = b.Target;
            if (target == null || !IsFlammable(target) && !(target is Building))
            {
                if (target != null) Extinguish(target, false);
                return;
            }
            // Rain puts the flames out bit by bit
            if (WeatherSystem.Falling)
            {
                b.BucketsLeft--;
                if (b.BucketsLeft <= 0)
                {
                    Extinguish(target, true);
                    return;
                }
            }
            Damage(target);
            if (target == null || !fires.ContainsKey(target)) return;
            Spread(target);
        }

        static void Damage(WorldObject target)
        {
            if (target is Building building)
            {
                if (building.Type == BuildingType.Field)
                {
                    BuildingFeatures.Of<FieldPlot>(building)?.Burn();
                    Extinguish(building, false);
                    return;
                }
                int dmg = Mathf.Max(1, Mathf.RoundToInt(building.MaxHealth * R.burnDamageShare));
                building.ApplyHit(dmg, null);
                if (building == null || building.Phase == BuildingPhase.Destroyed || building.IsDepleted) Extinguish(building, false);
                return;
            }
            if (target is ResourceNode node)
            {
                int dmg = Mathf.Max(1, Mathf.RoundToInt(node.MaxHealth * R.burnDamageShare * 2f));
                if (node.Health <= dmg)
                {
                    BurnAway(node);
                    return;
                }
                node.ApplyHit(dmg, null);
            }
        }

        /// <summary>Burnt down: a tree leaves its stump (it can sprout again), a bush is gone. Nothing is dropped.</summary>
        static void BurnAway(ResourceNode node)
        {
            fires.Remove(node);
            if (node is TreeResource tree) tree.BurnDown();
            else node.Remove();
        }

        static void Spread(WorldObject source)
        {
            var map = MapData.Instance;
            if (map == null) return;
            var area = source.Area;
            Nearby.Clear();
            map.CollectObjects(new RectInt(area.xMin - 1, area.yMin - 1, area.width + 2, area.height + 2), Nearby);
            int need = R.SpreadThreshold(GameCalendar.Season);
            foreach (var o in Nearby)
            {
                if (o == null || o == source || IsOnFire(o) || !IsFlammable(o)) continue;
                if (Dice.D20() >= need) Ignite(o, false);
            }
        }

        // ------------------------------------------------------------------ the summer roll

        void OnHour(int hour)
        {
            if (GameCalendar.Season != Season.Summer) return;
            if (hour < R.ignitionStartHour || hour >= R.ignitionEndHour) return;
            int drought = WeatherSystem.CurrentDrought;
            int need = Mathf.Max(R.ignitionMinimum, R.ignitionThreshold - drought);
            if (need > 20 || WeatherSystem.Falling) return;
            var candidates = Candidates();
            for (int i = 0; i < R.ignitionTries && candidates.Count > 0; i++)
            {
                var weights = new List<float>(candidates.Count);
                foreach (var c in candidates) weights.Add(Priority(c));
                var pick = candidates[Mathf.Clamp(Dice.Weighted(weights), 0, candidates.Count - 1)];
                candidates.Remove(pick);
                // A natural 20 is not an automatic success here: only the threshold counts
                if (Dice.D20() >= need) Ignite(pick, true);
            }
        }

        static List<WorldObject> Candidates()
        {
            var list = new List<WorldObject>();
            var map = MapData.Instance;
            if (map == null) return list;
            var seen = new HashSet<WorldObject>();
            int r = Mathf.CeilToInt(R.ignitionRadius);
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead) continue;
                var c = MapData.WorldToCell(v.transform.position);
                Nearby.Clear();
                map.CollectObjects(new RectInt(c.x - r, c.y - r, r * 2, r * 2), Nearby);
                foreach (var o in Nearby)
                {
                    if (o == null || seen.Contains(o) || IsOnFire(o) || !IsFlammable(o)) continue;
                    if (!FogOfWar.IsExplored(o.GroundPoint)) continue;
                    seen.Add(o);
                    list.Add(o);
                }
            }
            return list;
        }

        void OnDay(int day)
        {
            wetToday.Clear();
            wetDay = day;
        }

        void OnFallingChanged(bool falling)
        {
            if (!falling) return;
            // Rain or snow: smouldering objects go out at once
            var smoldering = new List<WorldObject>();
            foreach (var kv in fires) if (kv.Value != null && kv.Value.Stage == FireStage.Smoldering) smoldering.Add(kv.Key);
            foreach (var o in smoldering) Extinguish(o, true);
        }

        // ------------------------------------------------------------------ save

        void OnSaving(CharacterSave.Data data)
        {
            var s = new SavedState { wetDay = wetDay };
            foreach (var kv in fires)
                if (kv.Key != null && kv.Value != null)
                    s.fires.Add(new SavedFire { uid = kv.Key.Uid, stage = (int)kv.Value.Stage, buckets = kv.Value.BucketsLeft, smolder = kv.Value.SmolderLeftHours });
            s.wetUids.AddRange(wetToday);
            data.Set("fire", JsonUtility.ToJson(s));
        }

        void OnLoaded(CharacterSave.Data data)
        {
            Clear();
            var json = data.Get("fire");
            if (string.IsNullOrEmpty(json)) return;
            SavedState s;
            try { s = JsonUtility.FromJson<SavedState>(json); }
            catch (Exception) { return; }
            if (s == null) return;
            wetDay = s.wetDay;
            if (s.wetUids != null) foreach (var u in s.wetUids) wetToday.Add(u);
            var map = MapData.Instance;
            if (map == null || s.fires == null) return;
            foreach (var f in s.fires)
            {
                var o = map.FindObject(f.uid);
                if (o == null || IsOnFire(o)) continue;
                var b = o.gameObject.AddComponent<Burning>();
                b.Setup(o, (FireStage)f.stage, Mathf.Max(1, f.buckets), f.smolder);
                fires[o] = b;
            }
        }

        static void Clear()
        {
            foreach (var b in fires.Values) if (b != null) Destroy(b);
            fires.Clear();
            wetToday.Clear();
        }
    }
}
