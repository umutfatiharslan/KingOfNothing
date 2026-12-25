using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>A boss that drives its goblin itself (the Last Judgement, the Mother of the Red Lake).</summary>
    public interface IBossBrain
    {
        string Save();
        void Load(string json);
        void OnHit(HitInfo hit);
    }

    /// <summary>
    /// The Last Judgement and the Chained Convoy (Goblinler 4.4; "the Last King of the Goblins"): one per world. It
    /// wanders the open land very slowly and never attacks first; four mad lancers in pale iron orbit it on chains
    /// (a shared health pool). While they live its health is at most a tenth of its maximum. When the four fall the
    /// chains break: it roots, a shield makes it immune for 1d7 days while its health fills up, then the shield
    /// breaks as a wave and it hunts every player unit and structure of the map. Old Blood: it never ages, heals 100
    /// health a day even in a fight, bleeding does not hurt it; Sediment of Ages: every 10 days +10% health, +6%
    /// damage; every 35 days AC and hit +1. Its whisper weighs on villagers within 8 cells.
    /// </summary>
    public class LastJudgement : MonoBehaviour, IBossBrain
    {
        [Serializable]
        class State
        {
            public int phase;
            public float pool, poolMax;
            public float shieldDays;
            public float shieldStart = -1f;
            public int createdDay;
            public float rolledHealth;
            public List<string> guards = new List<string>();
            public float wanderX, wanderY;
            public float nextWander;
        }

        public static LastJudgement Instance { get; private set; }

        State st = new State();
        Goblin g;
        readonly List<Goblin> guards = new List<Goblin>();
        float orbit;
        float whisperCarry;
        float nextAttack;
        float nextImmuneText;

        static GoblinSettings S => GoblinSettings.Current;

        public bool InConvoy => st.phase == 0;
        public bool IsShielded => st.phase == 1;
        public bool Awakened => st.phase == 2;
        int TimeSteps10 => Mathf.Max(0, GameCalendar.Day - st.createdDay) / 10;
        int TimeSteps35 => Mathf.Max(0, GameCalendar.Day - st.createdDay) / Mathf.Max(1, S.judgementArmorEveryDays);

        /// <summary>Creates the convoy at world creation.</summary>
        public static LastJudgement Spawn(Vector2 at)
        {
            var g = Goblin.Spawn(GoblinType.LastJudgement, at);
            var lj = g.gameObject.AddComponent<LastJudgement>();
            lj.st.createdDay = GameCalendar.Day;
            lj.st.rolledHealth = S.judgementHealth.Roll();
            lj.st.poolMax = lj.st.pool = S.guardPool.Roll();
            lj.st.shieldDays = S.shieldDays.Roll();
            g.Carried.Clear();
            g.Carried.Add(Gift.OldBlood);
            g.Carried.Add(Gift.SedimentOfAges);
            g.SetBaseMaxHealth(lj.st.rolledHealth);
            lj.SpawnGuards();
            return lj;
        }

        void Awake()
        {
            Instance = this;
            g = GetComponent<Goblin>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void SpawnGuards()
        {
            st.guards.Clear();
            for (int i = 0; i < 4; i++)
            {
                var guard = Goblin.Spawn(GoblinType.ChainGuard, g.GroundPoint + new Vector2(Mathf.Cos(i * 1.57f), Mathf.Sin(i * 1.57f)) * 1.5f);
                guard.SetBaseMaxHealth(st.poolMax);
                guard.Extra = "guard";
                st.guards.Add(guard.Id);
            }
        }

        // ------------------------------------------------------------------ static helpers for the Gifts code

        public static bool Shielded(Goblin g)
        {
            var lj = g != null ? g.GetComponent<LastJudgement>() : null;
            return lj != null && lj.IsShielded;
        }

        public static int ArmorOf(Goblin g, int baseArmor)
        {
            var lj = g != null ? g.GetComponent<LastJudgement>() : null;
            if (lj == null) return baseArmor;
            return (lj.Awakened ? 16 : 13) + lj.TimeSteps35;
        }

        public static void ShowImmune(Goblin g)
        {
            var lj = g != null ? g.GetComponent<LastJudgement>() : null;
            if (lj == null || Time.time < lj.nextImmuneText) return;
            lj.nextImmuneText = Time.time + 1f;
            SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.3f, "Bağışık", BubbleStyle.LastJudgement);
            Effects.Play(FxKind.Dust, g.GroundPoint + new Vector2(0f, 0.8f), 0.5f, new Color(0.8f, 0.8f, 0.85f, 0.9f));
        }

        /// <summary>A guard was struck: the four share one pool; at 0 all four fall and the chains break.</summary>
        public static void GuardHit(Goblin guard, float taken)
        {
            var lj = Instance;
            if (lj == null || taken <= 0f) return;
            lj.st.pool = Mathf.Max(0f, lj.st.pool - taken);
            foreach (var x in lj.Guards()) if (x != guard) x.SetHealth(Mathf.Min(x.MaxHealth, lj.st.pool));
            guard.SetHealth(Mathf.Min(guard.MaxHealth, lj.st.pool));
            if (lj.st.pool <= 0f)
            {
                foreach (var x in lj.Guards()) x.Die(null);
                lj.BreakChains();
            }
        }

        List<Goblin> Guards()
        {
            guards.Clear();
            foreach (var id in st.guards)
            {
                var x = Goblin.Find(id);
                if (x != null && !x.IsDead) guards.Add(x);
            }
            return guards;
        }

        // ------------------------------------------------------------------ phases

        void BreakChains()
        {
            if (st.phase != 0) return;
            st.phase = 1;
            st.shieldStart = GameClock.Now;
            g.Stop();
            g.SetHealth(g.MaxHealth * Dice.Range(5, 10) / 100f);
            Effects.Play(FxKind.DustBig, g.GroundPoint, 1.8f, new Color(0.7f, 0.7f, 0.72f, 0.9f));
        }

        void WakeUp()
        {
            st.phase = 2;
            g.SetHealth(g.MaxHealth);
            SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.35f, "You", BubbleStyle.LastJudgement);
            // the shield breaks as a wave: everybody near is thrown back 2 cells
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - g.GroundPoint).sqrMagnitude <= 25f) CombatRules.Knockback(v.Movement, g.GroundPoint, 2f);
            Effects.Play(FxKind.ExplosionBig, g.GroundPoint + new Vector2(0f, 0.5f), 2f, new Color(0.5f, 1f, 0.2f, 0.7f));
            g.Brain.Current = GoblinBrain.Mode.Boss;
        }

        void Update()
        {
            if (g == null || g.IsDead) return;
            float hours = GameClock.HoursFromSeconds(Time.deltaTime);
            // Time makes it stronger; Old Blood heals it every day, fight or not
            float max = st.rolledHealth * (1f + S.judgementHealthPer10 * TimeSteps10);
            if (Mathf.Abs(max - g.BaseMaxHealth) > 1f) g.SetBaseMaxHealth(max);
            if (Mathf.Abs(g.MaxHealth - max) > 1f) g.SetMaxHealth(max, true);
            switch (st.phase)
            {
                case 0:
                    // in the convoy: at most a tenth of its health
                    if (g.Health > g.MaxHealth * 0.1f) g.SetHealth(g.MaxHealth * 0.1f);
                    else g.Heal(S.oldBloodPerDay / 24f * hours);
                    Wander();
                    OrbitGuards();
                    break;
                case 1:
                    g.Stop();
                    float shieldHours = Mathf.Max(1f, st.shieldDays * 24f);
                    float done = Mathf.Clamp01((GameClock.Now - st.shieldStart) / shieldHours);
                    g.SetHealth(Mathf.Max(g.Health, Mathf.Lerp(g.MaxHealth * 0.05f, g.MaxHealth, done)));
                    if (done >= 1f) WakeUp();
                    break;
                default:
                    g.Heal(S.oldBloodPerDay / 24f * hours);
                    Hunt();
                    break;
            }
            Whisper(hours);
        }

        void Wander()
        {
            if (Time.time < st.nextWander && g.IsMoving) return;
            st.nextWander = Time.time + UnityEngine.Random.Range(60f, 120f);
            var map = MapData.Instance;
            for (int i = 0; i < 10 && map != null; i++)
            {
                var p = g.GroundPoint + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(10f, 25f);
                var cell = MapData.WorldToCell(p);
                if (!map.InBounds(cell) || !map.IsLand(cell) || !map.IsWalkable(cell)) continue;
                g.MoveTo(p);
                break;
            }
        }

        void OrbitGuards()
        {
            var list = Guards();
            if (list.Count == 0) return;
            orbit += Time.deltaTime * 0.6f;
            for (int i = 0; i < list.Count; i++)
            {
                var guard = list[i];
                // a guard that is fighting leaves its orbit
                if (guard.Brain != null && guard.Brain.Target != null && CombatTargets.Valid(guard.Brain.Target)) continue;
                float a = orbit + i * Mathf.PI * 0.5f;
                guard.Teleport(g.GroundPoint + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * 1.6f);
            }
        }

        /// <summary>Awakened: it seeks the nearest player unit or structure anywhere on the map.</summary>
        void Hunt()
        {
            ICombatTarget target = null;
            float best = float.MaxValue;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                float d = (v.GroundPoint - g.GroundPoint).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    target = v;
                }
            }
            foreach (var b in Building.All)
            {
                if (b == null || !b.CanBeHit || b.IsTemplate || b.IsAbandoned) continue;
                float d = (b.GroundPoint - g.GroundPoint).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    target = b;
                }
            }
            if (target == null) return;
            float dist = Mathf.Sqrt(best);
            if (dist > g.Reach + 0.4f)
            {
                g.MoveTo(target.GroundPoint);
                return;
            }
            g.Stop();
            if (Time.time < nextAttack) return;
            nextAttack = Time.time + 1.5f;
            float mult = 1f + S.judgementDamagePer10 * TimeSteps10;
            int damage = Mathf.RoundToInt(Dice.Roll(5, 10, 5) * mult);
            g.Brain.Strike(target, damage);
        }

        /// <summary>The Edict Whisper: villagers within 8 cells lose 5 mood an hour (Ozan's music silences it).</summary>
        void Whisper(float hours)
        {
            whisperCarry += hours;
            if (whisperCarry < 0.25f) return;
            float h = whisperCarry;
            whisperCarry = 0f;
            float r2 = S.edictWhisperRadius * S.edictWhisperRadius;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead || (v.GroundPoint - g.GroundPoint).sqrMagnitude > r2) continue;
                if (KingOfNothing.Special.Ozan.Protects(v.GroundPoint)) continue;
                v.AddMood(S.edictWhisperMood * h * v.NegativeMultiplier);
            }
        }

        public void OnHit(HitInfo hit)
        {
            // attacking it (or its guards) starts the fight of the guards
            foreach (var x in Guards())
            {
                var attacker = hit.Attacker != null ? hit.Attacker.Villager : null;
                if (attacker != null) x.Brain?.Engage(attacker);
            }
        }

        public string Save() => JsonUtility.ToJson(st);

        public void Load(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { st = JsonUtility.FromJson<State>(json) ?? st; }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// The Mother of the Red Lake (Kızıl Gölün Anası; Goblinler 4.5): in a lake of blood water in the middle of a swamp.
    /// Every slave the Red Merchant could not sell is fed to her: +1 Satiation and one new goblin in the lake (up to 30
    /// Satiation she eats all; after that half, the other half become half-transformed around the lake). Her health
    /// and claws grow 5% per Satiation; she grows up to x2.5. At 5 Satiation her arms hit everything within 2 cells
    /// every 6 s; at 15 two baby goblins come every 20 s of a fight; at 30 an 8-goblin raid leaves the lake every 5
    /// days. She never leaves the lake out of a fight (she chases 15 cells, then returns). Six of her children together
    /// march on the kingdom. Killed: the lake calms and the whole village rejoices.
    /// </summary>
    public class MotherOfRedLake : MonoBehaviour, IBossBrain
    {
        [Serializable]
        class State
        {
            public int satiation;
            public float lakeX, lakeY;
            public float baseHealth;
            public int lastShadowDay = -1;
            public int lakeGroup = -1;
        }

        public static MotherOfRedLake Instance { get; private set; }

        State st = new State();
        Goblin g;
        float nextArms, nextWave, nextAttack;
        float lastFight = -99f;

        static GoblinSettings S => GoblinSettings.Current;
        public Vector2 Lake => new Vector2(st.lakeX, st.lakeY);
        public int Satiation => st.satiation;
        float Mult => 1f + S.motherPerSatiation * st.satiation;

        public static MotherOfRedLake Spawn(Vector2 lake)
        {
            var g = Goblin.Spawn(GoblinType.Mother, lake);
            var m = g.gameObject.AddComponent<MotherOfRedLake>();
            m.st.lakeX = lake.x;
            m.st.lakeY = lake.y;
            m.st.baseHealth = S.motherHealth.Roll();
            g.Carried.Clear();
            g.Carried.Add(Gift.BottomlessWomb);
            m.ApplyGrowth(true);
            return m;
        }

        void Awake()
        {
            Instance = this;
            g = GetComponent<Goblin>();
            if (g != null && g.Brain != null) g.Brain.Current = GoblinBrain.Mode.Boss;
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (g != null && g.IsDead) Killed();
        }

        void ApplyGrowth(bool fill)
        {
            g.SetBaseMaxHealth(st.baseHealth * Mult);
            g.SetMaxHealth(st.baseHealth * Mult, !fill);
            if (fill) g.SetHealth(g.MaxHealth);
            float scale = Mathf.Min(S.motherMaxScale, 1f + S.motherPerSatiation * Mathf.Min(30, st.satiation));
            g.SetSize(scale);
        }

        /// <summary>The Red Merchant leaves: every unsold slave goes into the lake.</summary>
        public static void Feed(int slaves)
        {
            var m = Instance;
            if (m == null || slaves <= 0) return;
            int eaten = m.st.satiation < 30 ? slaves : Mathf.CeilToInt(slaves / 2f);
            int halves = slaves - eaten;
            for (int i = 0; i < eaten; i++)
            {
                m.st.satiation++;
                m.SpawnChild();
            }
            for (int i = 0; i < halves; i++)
            {
                var h = Goblin.Spawn(GoblinType.HalfTransformed, m.Lake + UnityEngine.Random.insideUnitCircle * 5f, m.LakeGroup());
                if (h.Brain != null)
                {
                    h.Brain.Current = GoblinBrain.Mode.Work;
                    h.Brain.Home = h.GroundPoint;
                    h.Brain.Leashed = true;
                }
            }
            m.ApplyGrowth(false);
        }

        int LakeGroup()
        {
            if (st.lakeGroup >= 0 && GoblinDirector.Members(st.lakeGroup).Count >= 0 && GroupExists(st.lakeGroup)) return st.lakeGroup;
            st.lakeGroup = GoblinDirector.NewGroup(GroupKind.Lake, Lake).id;
            return st.lakeGroup;
        }

        static bool GroupExists(int id)
        {
            foreach (var grp in GoblinDirector.Groups) if (grp.id == id) return true;
            return false;
        }

        void SpawnChild()
        {
            float d = UnityEngine.Random.Range(0f, 100f);
            var mix = S.motherChildMix;
            var type = d < mix.x ? GoblinType.Normal : d < mix.x + mix.y ? GoblinType.Torch : d < mix.x + mix.y + mix.z ? GoblinType.Dynamite : GoblinType.TNT;
            var child = Goblin.Spawn(type, Lake + UnityEngine.Random.insideUnitCircle * 4f, LakeGroup(), -1, true);
            if (child.Brain != null)
            {
                child.Brain.Current = GoblinBrain.Mode.Camp;
                child.Brain.Home = Lake;
                child.Brain.Leashed = true;
            }
            // six children together march on the kingdom
            var children = new List<Goblin>();
            foreach (var x in GoblinDirector.Members(LakeGroup())) if (x.MotherChild) children.Add(x);
            if (children.Count < S.childrenMarchAt || GoblinDirector.InPeace) return;
            var raid = GoblinDirector.NewGroup(GroupKind.MotherRaid, Lake);
            foreach (var x in children)
            {
                x.Group = raid.id;
                if (x.Brain != null)
                {
                    x.Brain.Leashed = false;
                    x.Brain.Current = GoblinBrain.Mode.Raid;
                }
            }
            raid.initialCount = children.Count;
            var target = GoblinBrain.NearestStructure(Lake, 999f);
            if (target != null) GoblinDirector.StartRaid(raid.id, target.GroundPoint);
        }

        void Update()
        {
            if (g == null || g.IsDead) return;
            bool fighting = Time.time - lastFight < 15f;
            // Overflowing Shadow (30): a raid every 5 days without waiting
            if (st.satiation >= S.motherShadowAt && GameCalendar.Day - st.lastShadowDay >= S.motherShadowDays && !GoblinDirector.InPeace)
            {
                st.lastShadowDay = GameCalendar.Day;
                GoblinDirector.SpawnRaid(Lake, S.motherShadowGroup, S.motherChildMix, GroupKind.MotherRaid, true);
            }
            var foe = NearestFoe(fighting ? S.motherChaseCells : 6f);
            if (foe == null)
            {
                if ((g.GroundPoint - Lake).sqrMagnitude > 4f) g.MoveTo(Lake);
                return;
            }
            lastFight = Time.time;
            // never farther than 15 cells from the lake
            if ((foe.GroundPoint - Lake).sqrMagnitude > S.motherChaseCells * S.motherChaseCells)
            {
                g.MoveTo(Lake);
                return;
            }
            if (st.satiation >= S.motherArmsAt && Time.time >= nextArms)
            {
                nextArms = Time.time + S.motherArmsSeconds;
                int dmg = Mathf.RoundToInt(S.motherArmsDamage.Roll() * Mult);
                foreach (var v in new List<Villager>(Villager.All))
                    if (v != null && v.IsAlive && (v.GroundPoint - g.GroundPoint).sqrMagnitude <= 4f)
                        v.ReceiveHit(HitInfo.Area(dmg, g, SaveKind.Dex, S.motherArmsDC));
                g.PlayAttack(0.5f);
            }
            if (st.satiation >= S.motherWaveAt && Time.time >= nextWave)
            {
                nextWave = Time.time + S.motherWaveSeconds;
                for (int i = 0; i < 2; i++)
                {
                    var baby = Goblin.Spawn(GoblinType.Baby, Lake + UnityEngine.Random.insideUnitCircle * 2f, LakeGroup(), -1, true);
                    baby.Brain?.Engage(foe);
                }
            }
            float dist = Vector2.Distance(foe.GroundPoint, g.GroundPoint);
            if (dist > g.Reach + 0.4f)
            {
                g.MoveTo(foe.GroundPoint);
                return;
            }
            g.Stop();
            if (Time.time < nextAttack) return;
            nextAttack = Time.time + g.Interval;
            g.Brain.Strike(foe, Mathf.RoundToInt(g.BaseDamage * Mult));
        }

        ICombatTarget NearestFoe(float radius)
        {
            ICombatTarget best = null;
            float bestD = radius * radius;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                float d = (v.GroundPoint - g.GroundPoint).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = v;
                }
            }
            return best;
        }

        public void OnHit(HitInfo hit) => lastFight = Time.time;

        void Killed()
        {
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead) v.AddMood(10f * v.PositiveMultiplier);
            // her half-transformed come to the kingdom; her children scatter or make a last attack
            foreach (var x in new List<Goblin>(Goblin.All))
            {
                if (x == null || x.IsDead) continue;
                if (x.Type == GoblinType.HalfTransformed && x.Group == st.lakeGroup) GoblinConversions.JoinKingdom(x);
                else if (x.MotherChild && x.Brain != null)
                {
                    x.Brain.Leashed = false;
                    x.Brain.Current = Dice.Chance(0.5f) ? GoblinBrain.Mode.Raid : GoblinBrain.Mode.Roam;
                }
            }
        }

        public string Save() => JsonUtility.ToJson(st);

        public void Load(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { st = JsonUtility.FromJson<State>(json) ?? st; }
            catch (Exception) { }
        }
    }
}
