using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
using KingOfNothing.Units;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    public enum GroupKind
    {
        Wandering = 0,
        CampRaid = 1,
        Babies = 2,
        MotherRaid = 3,
        Camp = 4,
        Lake = 5,
    }

    /// <summary>A band of goblins that moves together (a wandering group, a raid, a camp's people).</summary>
    [Serializable]
    public class GoblinGroup
    {
        public int id;
        public int kind;
        public float gx, gy;
        public bool raiding;
        public float tx, ty;
        public int camp = -1;
        public int initialCount;
        public float nextGoalAt;
        public Vector2 Goal
        {
            get => new Vector2(gx, gy);
            set
            {
                gx = value.x;
                gy = value.y;
            }
        }
    }

    /// <summary>
    /// The goblin side of the world (Goblinler 6): wandering groups appear every 3 days (at most 5) in a ring 40-70
    /// cells from the nearest player unit or building, out of sight; they roam, attack the living things they see and
    /// turn into a raid when they see the village. Groups grow with time (+1 every 30 days, at most +3) and their
    /// goblins with the Weight of Time. The first days (GoblinSettings.peaceDays, the first two seasons) bring no
    /// groups and no raids. Raids that are wiped out count as repelled. All goblins and groups are saved with the game.
    /// </summary>
    public class GoblinDirector : MonoBehaviour
    {
        [Serializable]
        class SavedState
        {
            public List<GoblinSave> goblins = new List<GoblinSave>();
            public List<GoblinGroup> groups = new List<GoblinGroup>();
            public float nextWanderingDay = -1f;
            public int nextGroupId = 1;
        }

        static GoblinDirector instance;
        static readonly Dictionary<int, GoblinGroup> groups = new Dictionary<int, GoblinGroup>();
        static int nextGroupId = 1;
        static float nextWanderingDay = -1f;
        static readonly List<(float at, Action action)> delayed = new List<(float, Action)>();
        float nextGoalUpdate;
        Camera cam;

        static GoblinSettings S => GoblinSettings.Current;

        public static IEnumerable<GoblinGroup> Groups => groups.Values;

        public static GoblinDirector Ensure()
        {
            if (instance != null) return instance;
            var host = GameClock.Ensure().gameObject;
            instance = host.GetComponent<GoblinDirector>();
            if (instance == null) instance = host.AddComponent<GoblinDirector>();
            return instance;
        }

        void OnEnable()
        {
            instance = this;
            GameCalendar.HourStarted += OnHour;
            CharacterSave.Saving += OnSaving;
            CharacterSave.Loaded += OnLoaded;
            CharacterSave.NewGameStarted += OnNewGame;
            Goblin.Died += OnGoblinDied;
        }

        void OnDisable()
        {
            GameCalendar.HourStarted -= OnHour;
            CharacterSave.Saving -= OnSaving;
            CharacterSave.Loaded -= OnLoaded;
            CharacterSave.NewGameStarted -= OnNewGame;
            Goblin.Died -= OnGoblinDied;
            if (instance == this) instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            groups.Clear();
            delayed.Clear();
            nextGroupId = 1;
            nextWanderingDay = -1f;
            instance = null;
        }

        /// <summary>Runs an action later (Last Gift, Glory of Death...).</summary>
        public static void Delayed(float seconds, Action action)
        {
            Ensure();
            delayed.Add((Time.time + seconds, action));
        }

        void Update()
        {
            for (int i = delayed.Count - 1; i >= 0; i--)
            {
                if (Time.time < delayed[i].at) continue;
                var a = delayed[i].action;
                delayed.RemoveAt(i);
                try { a?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (Time.time < nextGoalUpdate) return;
            nextGoalUpdate = Time.time + 2f;
            UpdateGroups();
        }

        // ------------------------------------------------------------------ groups

        public static GoblinGroup NewGroup(GroupKind kind, Vector2 goal, int camp = -1)
        {
            var g = new GoblinGroup { id = nextGroupId++, kind = (int)kind, camp = camp, Goal = goal };
            groups[g.id] = g;
            return g;
        }

        public static GoblinGroup GroupOf(Goblin g) => g != null && groups.TryGetValue(g.Group, out var grp) ? grp : null;

        public static List<Goblin> Members(int groupId)
        {
            var list = new List<Goblin>();
            foreach (var g in Goblin.All) if (g != null && !g.IsDead && g.Group == groupId) list.Add(g);
            return list;
        }

        /// <summary>Where a goblin of a group walks when it has nothing to fight (spread around the group's goal).</summary>
        public static Vector2? GoalOf(Goblin g)
        {
            var grp = GroupOf(g);
            if (grp == null) return null;
            int index = Mathf.Abs(g.Id.GetHashCode()) % 9;
            var offset = new Vector2(index % 3 - 1, index / 3 - 1) * 1.2f;
            return (grp.raiding ? new Vector2(grp.tx, grp.ty) : grp.Goal) + offset;
        }

        void UpdateGroups()
        {
            var center = Settlement.Center;
            var remove = new List<int>();
            foreach (var grp in groups.Values)
            {
                var members = Members(grp.id);
                if (members.Count == 0)
                {
                    remove.Add(grp.id);
                    continue;
                }
                var kind = (GroupKind)grp.kind;
                if (kind == GroupKind.Camp || kind == GroupKind.Lake) continue;
                if (grp.raiding)
                {
                    // The target is gone: the next structure in the village
                    var near = GoblinBrain.NearestStructure(new Vector2(grp.tx, grp.ty), 30f);
                    if (near != null && (new Vector2(grp.tx, grp.ty) - near.GroundPoint).sqrMagnitude > 9f)
                    {
                        grp.tx = near.GroundPoint.x;
                        grp.ty = near.GroundPoint.y;
                    }
                    continue;
                }
                if (Time.time < grp.nextGoalAt) continue;
                grp.nextGoalAt = Time.time + UnityEngine.Random.Range(15f, 30f);
                // Roaming: a new point nearby, drifting towards the kingdom now and then
                var c = Centroid(members);
                var dir = UnityEngine.Random.insideUnitCircle.normalized;
                if (UnityEngine.Random.value < 0.4f && center != Vector2.zero) dir = (center - c).normalized;
                var goal = c + dir * UnityEngine.Random.Range(8f, 15f);
                var map = MapData.Instance;
                if (map != null && map.IsWalkable(MapData.WorldToCell(goal))) grp.Goal = goal;
            }
            foreach (var id in remove) EndGroup(id, true);
        }

        static Vector2 Centroid(List<Goblin> members)
        {
            var sum = Vector2.zero;
            foreach (var m in members) sum += m.GroundPoint;
            return members.Count > 0 ? sum / members.Count : Vector2.zero;
        }

        static void EndGroup(int id, bool wipedOut)
        {
            if (!groups.TryGetValue(id, out var grp)) return;
            groups.Remove(id);
            if (wipedOut && grp.raiding) RaidRepelled(grp.initialCount >= 8);
        }

        /// <summary>A raid fell apart: the village breathes again.</summary>
        static void RaidRepelled(bool big)
        {
            GameSession.RaidRepelled(big);
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead) continue;
                v.AddMood(v.Config.raidRepelledMood * v.PositiveMultiplier);
                if (UnityEngine.Random.value < 0.3f) v.AddJournal(JournalLines.RaidRepelled);
            }
        }

        /// <summary>The group saw the village: every member walks there and attacks.</summary>
        public static void StartRaid(int groupId, Vector2 target)
        {
            if (!groups.TryGetValue(groupId, out var grp) || grp.raiding) return;
            if (grp.kind == (int)GroupKind.Camp || grp.kind == (int)GroupKind.Lake) return;
            grp.raiding = true;
            grp.tx = target.x;
            grp.ty = target.y;
            foreach (var m in Members(groupId))
                if (m.Brain != null && m.Brain.Current == GoblinBrain.Mode.Roam) m.Brain.Current = GoblinBrain.Mode.Raid;
        }

        /// <summary>A goblin was attacked: its brothers nearby join the fight.</summary>
        public static void Alarm(Goblin g, Vector2 near)
        {
            if (g == null) return;
            ICombatTarget foe = null;
            float best = 64f;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                float d = (v.GroundPoint - near).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    foe = v;
                }
            }
            if (foe == null) return;
            foreach (var m in Goblin.All)
            {
                if (m == null || m == g || m.IsDead || m.Brain == null) continue;
                bool brother = (g.Group >= 0 && m.Group == g.Group) || (g.Camp >= 0 && m.Camp == g.Camp);
                if (!brother || (m.GroundPoint - g.GroundPoint).sqrMagnitude > 225f) continue;
                m.Brain.Engage(foe);
            }
            GoblinCamps.Wake(g.Camp);
        }

        // ------------------------------------------------------------------ spawning

        void OnHour(int hour)
        {
            if (nextWanderingDay < 0f) nextWanderingDay = GameCalendar.Day + Interval();
            if (GameCalendar.Day < nextWanderingDay || hour != 12) return;
            nextWanderingDay = GameCalendar.Day + Interval();
            // the first days are quiet: no wandering groups at all
            if (InPeace) return;
            int wandering = 0;
            foreach (var g in groups.Values) if (g.kind == (int)GroupKind.Wandering) wandering++;
            if (wandering >= S.maxGroups) return;
            // no free place around the kingdom at the moment: the next noon tries again
            if (SpawnWanderingGroup() == null) nextWanderingDay = GameCalendar.Day + 1;
        }

        static float Interval() => S.groupEveryDays;

        /// <summary>The first days of the world (peaceDays): no goblin band comes for the kingdom.</summary>
        public static bool InPeace => GameCalendar.Day < S.peaceDays;

        /// <summary>A new wandering group in the spawn ring (1d10 + time, type by d20).</summary>
        public static GoblinGroup SpawnWanderingGroup()
        {
            if (!RingPoint(out var at)) return null;
            var s = S;
            int size = Mathf.Max(1, s.groupSize.Roll()) + Mathf.Min(s.groupGrowthMax, GameCalendar.Day / Mathf.Max(1, s.groupGrowthDays));
            var grp = NewGroup(GroupKind.Wandering, at);
            var members = new List<Goblin>();
            for (int i = 0; i < size; i++)
            {
                int d = Dice.D20();
                var type = d <= s.wanderingMix.x ? GoblinType.Normal : d <= s.wanderingMix.y ? GoblinType.Torch : d <= s.wanderingMix.z ? GoblinType.Dynamite : GoblinType.TNT;
                var g = Goblin.Spawn(type, at + UnityEngine.Random.insideUnitCircle * 2f, grp.id);
                members.Add(g);
            }
            grp.initialCount = members.Count;
            GiftEffects.FormBonds(members);
            return grp;
        }

        /// <summary>Developer mode: a goblin raid comes for the village at once (from the spawn ring, the peace days ignored).</summary>
        public static GoblinGroup DeveloperRaid()
        {
            if (!RingPoint(out var at)) return null;
            var s = S;
            int size = Mathf.Max(3, s.groupSize.Roll()) + Mathf.Min(s.groupGrowthMax, GameCalendar.Day / Mathf.Max(1, s.groupGrowthDays));
            return SpawnRaid(at, size, s.campRaidMix, GroupKind.Wandering, false);
        }

        /// <summary>A raid of a given make-up (camp raids, the Mother's Children, the Overflowing Shadow).</summary>
        public static GoblinGroup SpawnRaid(Vector2 from, int count, Vector3 mix, GroupKind kind, bool motherChildren, int camp = -1)
        {
            var grp = NewGroup(kind, from, camp);
            var members = new List<Goblin>();
            for (int i = 0; i < count; i++)
            {
                float d = UnityEngine.Random.Range(0f, 100f);
                var type = d < mix.x ? GoblinType.Normal : d < mix.x + mix.y ? GoblinType.Torch : d < mix.x + mix.y + mix.z ? GoblinType.Dynamite : GoblinType.TNT;
                members.Add(Goblin.Spawn(type, from + UnityEngine.Random.insideUnitCircle * 2f, grp.id, camp, motherChildren));
            }
            grp.initialCount = members.Count;
            GiftEffects.FormBonds(members);
            var target = GoblinBrain.NearestStructure(from, 999f);
            if (target != null) StartRaid(grp.id, target.GroundPoint);
            return grp;
        }

        /// <summary>Call Scream: baby goblins run in from the spawn ring to the screamer.</summary>
        public static void CallBabies(Goblin caller, int count)
        {
            if (caller == null || !RingPoint(out var at)) return;
            var grp = NewGroup(GroupKind.Babies, caller.GroundPoint);
            grp.raiding = true;
            grp.tx = caller.GroundPoint.x;
            grp.ty = caller.GroundPoint.y;
            for (int i = 0; i < count; i++)
            {
                var b = Goblin.Spawn(GoblinType.Baby, at + UnityEngine.Random.insideUnitCircle * 1.5f, grp.id);
                if (b.Brain != null) b.Brain.Current = GoblinBrain.Mode.Raid;
            }
            grp.initialCount = count;
        }

        /// <summary>A point 40-70 cells from the nearest player unit or building, on walkable land, out of the camera's view.</summary>
        public static bool RingPoint(out Vector2 point)
        {
            point = Vector2.zero;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return false;
            var anchors = new List<Vector2>();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) anchors.Add(v.GroundPoint);
            foreach (var b in Building.All) if (b != null && !b.IsDepleted && !b.IsAbandoned) anchors.Add(b.GroundPoint);
            if (anchors.Count == 0) return false;
            var cam = Camera.main;
            var s = S;
            for (int tries = 0; tries < 40; tries++)
            {
                var anchor = anchors[UnityEngine.Random.Range(0, anchors.Count)];
                var p = anchor + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(s.ringMin, s.ringMax);
                var cell = MapData.WorldToCell(p);
                if (!map.InBounds(cell) || !map.IsWalkable(cell) || !map.IsLand(cell)) continue;
                // not closer than the ring's inner edge to any other unit or building
                bool tooClose = false;
                foreach (var a in anchors) if ((a - p).sqrMagnitude < s.ringMin * s.ringMin) { tooClose = true; break; }
                if (tooClose) continue;
                if (cam != null)
                {
                    var vp = cam.WorldToViewportPoint(p);
                    if (vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f) continue;
                }
                point = MapData.CellCenter(cell);
                return true;
            }
            return false;
        }

        void OnGoblinDied(Goblin g, Component killer)
        {
            // the camp leader or the Mother falls: their half-transformed slaves come to the kingdom
            if (g.Type == GoblinType.CampChief || g.Type == GoblinType.GreatChief) GoblinCamps.LeaderDied(g.Camp);
        }

        // ------------------------------------------------------------------ save

        void OnSaving(CharacterSave.Data data)
        {
            var s = new SavedState { nextWanderingDay = nextWanderingDay, nextGroupId = nextGroupId };
            foreach (var g in Goblin.All) if (g != null && !g.IsDead) s.goblins.Add(g.Capture());
            s.groups.AddRange(groups.Values);
            data.Set("goblins", JsonUtility.ToJson(s));
        }

        void OnLoaded(CharacterSave.Data data)
        {
            Clear();
            var json = data.Get("goblins");
            if (string.IsNullOrEmpty(json)) return;
            SavedState s;
            try { s = JsonUtility.FromJson<SavedState>(json); }
            catch (Exception) { return; }
            if (s == null) return;
            nextWanderingDay = s.nextWanderingDay;
            nextGroupId = Mathf.Max(1, s.nextGroupId);
            if (s.groups != null) foreach (var g in s.groups) if (g != null) groups[g.id] = g;
            if (s.goblins != null)
                foreach (var gs in s.goblins)
                {
                    var g = Goblin.Restore(gs);
                    if (g == null) continue;
                    var grp = GroupOf(g);
                    if (grp != null && grp.raiding && g.Brain != null) g.Brain.Current = GoblinBrain.Mode.Raid;
                    if (g.Camp >= 0 && g.Brain != null && !g.Watcher) g.Brain.Current = GoblinBrain.Mode.Camp;
                }
        }

        void OnNewGame()
        {
            Clear();
            nextWanderingDay = GameCalendar.Day + Interval();
        }

        static void Clear()
        {
            foreach (var g in new List<Goblin>(Goblin.All)) if (g != null) g.Despawn();
            groups.Clear();
            delayed.Clear();
        }
    }
}
