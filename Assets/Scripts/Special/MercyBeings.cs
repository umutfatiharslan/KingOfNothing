using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    public enum MercyKind
    {
        Silence,
        Blindness,
        Deafness,
    }

    /// <summary>
    /// The Mercy of the God (Gifts of the Gods 3.1): three pure white beings that never walk, arms open, no face. Each
    /// is born with 10% in a world, far from the kingdom and under the fog. The fight starts when a player unit comes
    /// within 10 cells and ends when none is that close (the being resets). Goblins keep 10 cells away; no save and no
    /// immunity protects against them. Their clocks run in real seconds (game speed does not matter, pause stops them).
    /// While a fight goes on the settings menu does not pause the game; when it ends the settings come back.
    /// </summary>
    public abstract class MercyBeing : SpecialBeing
    {
        public static readonly List<MercyBeing> AllMercy = new List<MercyBeing>();
        static bool hooked;

        /// <summary>Real seconds that pass only while the game is not paused.</summary>
        public static float Clock { get; private set; }
        static int clockFrame = -1;

        protected bool fighting;
        protected static SpecialSettings S => SpecialSettings.Current;
        public abstract MercyKind Kind { get; }
        public bool Fighting => fighting;
        public static bool AnyFighting
        {
            get
            {
                foreach (var m in AllMercy) if (m != null && m.fighting) return true;
                return false;
            }
        }

        public static string FlagOf(MercyKind kind) => "mercy_dead_" + (int)kind;

        public static MercyBeing Create(MercyKind kind, Vector2 at)
        {
            if (KingOfNothing.Game.GameSession.Flag(FlagOf(kind))) return null;
            foreach (var m in AllMercy) if (m != null && m.Kind == kind) return m;
            var go = new GameObject(kind.ToString());
            go.transform.position = at;
            MercyBeing being;
            switch (kind)
            {
                case MercyKind.Silence: being = go.AddComponent<Silence>(); break;
                case MercyKind.Blindness: being = go.AddComponent<Blindness>(); break;
                default: being = go.AddComponent<Deafness>(); break;
            }
            being.Setup();
            return being;
        }

        protected abstract void Setup();

        protected void BuildMercy(string id, float health, int armorClass)
        {
            maxHealth = this.health = health;
            armor = armorClass;
            Build(id, 1f);
            if (!AllMercy.Contains(this)) AllMercy.Add(this);
            if (!hooked)
            {
                hooked = true;
                GoblinNoGo.Rules.Add(NoGo);
            }
        }

        static Vector2? NoGo(Vector2 p)
        {
            float r = S.mercyGoblinAvoid;
            foreach (var m in AllMercy)
                if (m != null && (m.GroundPoint - p).sqrMagnitude <= r * r) return m.GroundPoint;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AllMercy.Clear();
            hooked = false;
            Clock = 0f;
            clockFrame = -1;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            AllMercy.Remove(this);
            if (fighting) EndFight();
        }

        static void TickClock()
        {
            if (clockFrame == Time.frameCount) return;
            clockFrame = Time.frameCount;
            if (!TimeControl.IsPaused) Clock += Mathf.Min(0.1f, Time.unscaledDeltaTime);
        }

        /// <summary>Real seconds turned into game-time seconds for the status effects (they run on scaled time).</summary>
        protected static float Scaled(float realSeconds) => realSeconds * Mathf.Max(1f, TimeControl.Speed);

        protected override void Update()
        {
            TickClock();
            look?.UpdateSorting();
            if (dead) return;
            bool near = AnyPlayerWithin(GroundPoint, S.mercyFightRadius);
            if (near && !fighting)
            {
                fighting = true;
                StartFight();
            }
            else if (!near && fighting)
            {
                fighting = false;
                EndFight();
                health = maxHealth;
                HealthBar.NotifyUnit(this);
            }
            if (fighting && !TimeControl.IsPaused) TickFight(Mathf.Min(0.1f, Time.unscaledDeltaTime));
        }

        protected virtual void StartFight() { }
        protected virtual void EndFight() { }
        protected abstract void TickFight(float dt);

        protected static bool AnyPlayerWithin(Vector2 p, float r)
        {
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - p).sqrMagnitude <= r * r) return true;
            return false;
        }

        protected static void PlayersWithin(Vector2 p, float r, List<Villager> into)
        {
            into.Clear();
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - p).sqrMagnitude <= r * r) into.Add(v);
        }

        protected override void OnDied(Component killer)
        {
            KingOfNothing.Game.GameSession.SetFlag(FlagOf(Kind));
            Archive.Meet(BeingName);
        }

        public override List<string> BookLines() => new List<string>
        {
            "Saf beyaz. Kolları açık, yüzü yok.",
            $"Can {Mathf.CeilToInt(health)} / {Mathf.RoundToInt(maxHealth)}",
        };

        public override void OnBookOpened() => Archive.Meet(BeingName);
    }

    // ====================================================================== Silence

    /// <summary>
    /// Silence (3.1.2): HP 1500, AC 15, never below 1 HP. Every 6 seconds a 1d7 die appears in the air and its word
    /// works at once: Heal (full), Damage (6d10+20 to every player unit within 10, Defense reduces), Silence (8 s no
    /// orders), Fall (no walking 20 s), Slow (every unit x0.5 for 30 s), Die (closed until the third rule-breaking Heal:
    /// at or below 20% Silence dies, else a random player character within 10 dies), Burn (1d4+2 units or structures
    /// catch fire). Below 20% it breaks the rules and heals fully, at most 3 times. Reward: scroll No.41.
    /// </summary>
    public class Silence : MercyBeing
    {
        int ruleHeals;
        bool dieOpen;
        float nextRoll;
        static float silencedUntil = -1f;
        readonly List<Villager> near = new List<Villager>();

        public override MercyKind Kind => MercyKind.Silence;
        public override string BeingName => "Sessizlik";

        /// <summary>The order interface is closed (only the settings menu opens).</summary>
        public static bool OrdersSilenced => silencedUntil > Clock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSilence() => silencedUntil = -1f;

        protected override void Setup() => BuildMercy(PH.Silence, S.silenceHealth, S.silenceArmor);

        protected override void StartFight()
        {
            ruleHeals = 0;
            dieOpen = false;
            nextRoll = Clock + S.silenceDieSeconds;
            // its only word, when the fight begins
            SpeechBubble.ShowText(transform, 2.4f, "You!", BubbleStyle.Silence);
        }

        protected override void EndFight()
        {
            ruleHeals = 0;
            dieOpen = false;
            silencedUntil = -1f;
        }

        protected override void TickFight(float dt)
        {
            if (Clock < nextRoll) return;
            nextRoll = Clock + S.silenceDieSeconds;
            int face = Dice.Range(1, 7);
            while (face == 6 && !dieOpen) face = Dice.Range(1, 7);
            Apply(face);
        }

        /// <summary>
        /// Silence says one word only ("You!" when the fight begins) and shows no die: the d7 is only the hidden rule of
        /// its power. Its acts are felt (a shake of the screen, the effect itself).
        /// </summary>
        void Pulse() => ScreenShake.Shake(S.silenceShake, 0.3f);

        void Apply(int face)
        {
            var s = S;
            Pulse();
            PlayersWithin(GroundPoint, s.mercyFightRadius, near);
            switch (face)
            {
                case 1:
                    health = maxHealth;
                    HealthBar.NotifyUnit(this);
                    Effects.HealRing(transform, 1f);
                    break;
                case 2:
                    foreach (var v in near)
                        v.ReceiveHit(new HitInfo { Damage = s.silenceDamage.Roll(), AutoHit = true, Source = this, Multiplier = 1f, BuildingMultiplier = 1f });
                    break;
                case 3:
                    silencedUntil = Clock + s.silenceOrderSeconds;
                    break;
                case 4:
                    foreach (var v in near) v.Status?.Immobilize(Scaled(s.silenceFallSeconds), true);
                    break;
                case 5:
                    foreach (var v in Villager.All)
                        if (v != null && v.IsAlive) v.Status?.Slow(s.silenceSlow, Scaled(s.silenceSlowSeconds), true);
                    break;
                case 6:
                    if (health <= maxHealth * s.silenceHealBelow) Kill(this);
                    else if (near.Count > 0)
                    {
                        var victim = near[Dice.Range(0, near.Count - 1)];
                        victim.Die("Sessizlik", null);
                    }
                    break;
                case 7:
                    Burn(s.silenceBurnCount.Roll());
                    break;
            }
        }

        void Burn(int count)
        {
            var r = S.mercyFightRadius;
            var targets = new List<Component>();
            foreach (var v in near) targets.Add(v);
            foreach (var b in Building.All)
                if (b != null && !b.IsTemplate && (b.GroundPoint - GroundPoint).sqrMagnitude <= r * r) targets.Add(b);
            for (int i = 0; i < count && targets.Count > 0; i++)
            {
                int k = Dice.Range(0, targets.Count - 1);
                var t = targets[k];
                targets.RemoveAt(k);
                if (t is Villager v) v.Status?.Burn(6f, 2, true);
                else if (t is WorldObject o) FireSystem.Ignite(o, false);
            }
        }

        protected override void AfterDamaged(float amount)
        {
            var s = S;
            // The rule-breaking Heal: below 20% it heals at once (at most 3 times); the third opens Die
            if (health < maxHealth * s.silenceHealBelow && ruleHeals < s.silenceRuleHeals)
            {
                ruleHeals++;
                health = maxHealth;
                HealthBar.NotifyUnit(this);
                Pulse();
                if (ruleHeals >= s.silenceRuleHeals) dieOpen = true;
                nextRoll = Clock + s.silenceDieSeconds;
            }
        }

        /// <summary>It ignores lethal blows: never below 1 HP.</summary>
        protected override bool Lethal(HitInfo hit)
        {
            health = 1f;
            HealthBar.NotifyUnit(this);
            return true;
        }

        protected override void OnDied(Component killer)
        {
            base.OnDied(killer);
            ScrollDrops.Give(S.silenceRewardScroll, GroundPoint, null);
        }
    }

    // ====================================================================== Blindness

    /// <summary>
    /// Blindness (3.1.3): untouchable and healing 20 HP a second while the brightness setting is below 100%. At 100%
    /// it can be hurt (HP 100, AC 12). Once hurt it panics and pulls the brightness down by 10% every 1 + 8 x (HP/100)
    /// seconds. It never moves; every 2 seconds it hits the nearest player unit within 2 cells for 4d10+20. Below 100%
    /// brightness player units within 12 cells are blind (disadvantage; archers shoot at random); at 50% or less they
    /// also lose 2 HP a second. Reward: an Archive entry.
    /// </summary>
    public class Blindness : MercyBeing
    {
        float savedBrightness = 1f;
        bool panicking;
        float nextPanic;
        float nextBlow;
        float drainCarry;
        float nextBlindTick;
        readonly List<Villager> near = new List<Villager>();

        public override MercyKind Kind => MercyKind.Blindness;
        public override string BeingName => "Körlük";
        static bool Bright => ScreenBrightness.Brightness >= 0.999f;
        public override bool Immune => !Bright;

        protected override void Setup() => BuildMercy(PH.Blindness, S.blindnessHealth, S.blindnessArmor);

        protected override void StartFight()
        {
            savedBrightness = ScreenBrightness.Brightness;
            panicking = false;
            nextBlow = Clock + S.blindnessInterval;
        }

        protected override void EndFight()
        {
            // The settings come back when the fight ends
            ScreenBrightness.Brightness = savedBrightness;
            panicking = false;
        }

        protected override void TickFight(float dt)
        {
            var s = S;
            if (!Bright && health < maxHealth)
            {
                health = Mathf.Min(maxHealth, health + s.blindnessRegen * dt);
                HealthBar.NotifyUnit(this);
            }
            if (panicking && Clock >= nextPanic)
            {
                ScreenBrightness.Brightness = Mathf.Max(0f, ScreenBrightness.Brightness - s.blindnessPanicStep);
                nextPanic = Clock + PanicInterval;
            }
            // Blinding dark
            if (Clock >= nextBlindTick)
            {
                nextBlindTick = Clock + 0.5f;
                PlayersWithin(GroundPoint, s.blindnessRadius, near);
                if (!Bright)
                    foreach (var v in near) v.Status?.Blind(Scaled(0.75f));
            }
            if (ScreenBrightness.Brightness <= s.blindnessDrainBelow)
            {
                drainCarry += s.blindnessDrain * dt;
                if (drainCarry >= 1f)
                {
                    int whole = Mathf.FloorToInt(drainCarry);
                    drainCarry -= whole;
                    foreach (var v in near) if (v != null && v.IsAlive) v.ApplyDamage(whole, null);
                }
            }
            // The blow
            if (Clock >= nextBlow)
            {
                nextBlow = Clock + s.blindnessInterval;
                Villager target = null;
                float best = s.blindnessReach * s.blindnessReach;
                foreach (var v in Villager.All)
                {
                    if (v == null || !v.IsAlive) continue;
                    float d = (v.GroundPoint - GroundPoint).sqrMagnitude;
                    if (d <= best)
                    {
                        best = d;
                        target = v;
                    }
                }
                if (target != null)
                    target.ReceiveHit(new HitInfo { Damage = s.blindnessDamage.Roll(), AutoHit = true, Source = this, Multiplier = 1f, BuildingMultiplier = 1f });
            }
        }

        float PanicInterval
        {
            get
            {
                var s = S;
                return s.blindnessPanicBase + s.blindnessPanicPerHealth * Mathf.Clamp01(health / Mathf.Max(1f, maxHealth));
            }
        }

        protected override void AfterDamaged(float amount)
        {
            if (panicking || amount <= 0f) return;
            panicking = true;
            nextPanic = Clock + PanicInterval;
        }

        protected override void OnDied(Component killer)
        {
            base.OnDied(killer);
            ScreenBrightness.Brightness = savedBrightness;
        }
    }

    // ====================================================================== Deafness

    /// <summary>
    /// Deafness (3.1.4): a 16x16 Deaf Area around it. Player units inside do not hear new orders; they carry on with
    /// the order they got outside, and the ones without an order wander, get stuck or strike at random. No attack made
    /// inside hurts it: each hangs in the air and is added to the Echo (at most 40); attacks from outside fall silently.
    /// When no player unit is inside any more the Echo bursts on it: with 12 or more stored attacks twice their total
    /// damage, else it swallows them. Max HP 600, only the Echo hurts it. Every 3 seconds every player unit inside takes
    /// 2d10+5. An attack order on Deafness is used up after 3 stored blows, so the next queued order (Shift) can lead the
    /// unit out. Reward: an Archive entry.
    /// </summary>
    public class Deafness : MercyBeing
    {
        int echoCount;
        float echoTotal;
        float nextPulse;
        readonly Dictionary<Unit, int> stored = new Dictionary<Unit, int>();
        readonly List<GameObject> marks = new List<GameObject>();
        readonly List<Villager> inside = new List<Villager>();
        GameObject areaMarker;
        static Sprite ringSprite;
        static bool hookedOrders;

        public override MercyKind Kind => MercyKind.Deafness;
        public override string BeingName => "Sağırlık";
        public override bool Immune => true;

        protected override void Setup()
        {
            BuildMercy(PH.Deafness, S.deafnessHealth, 10);
            if (!hookedOrders)
            {
                hookedOrders = true;
                UnitWorker.CannotHear += Deafened;
            }
            areaMarker = new GameObject("Deaf Area");
            areaMarker.transform.SetParent(transform, false);
            var sr = areaMarker.AddComponent<SpriteRenderer>();
            sr.sprite = Unit.RingSprite;
            sr.color = new Color(1f, 1f, 1f, 0.12f);
            sr.sortingOrder = -4;
            float side = S.deafnessArea;
            float size = sr.sprite != null ? Mathf.Max(0.01f, sr.sprite.bounds.size.x) : 1f;
            areaMarker.transform.localScale = new Vector3(side / size, side / size, 1f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDeafness() => hookedOrders = false;

        bool InArea(Vector2 p)
        {
            float half = S.deafnessArea * 0.5f;
            Vector2 c = GroundPoint;
            return Mathf.Abs(p.x - c.x) <= half && Mathf.Abs(p.y - c.y) <= half;
        }

        /// <summary>Is the unit inside a Deaf Area (it does not hear the player)?</summary>
        static bool Deafened(Unit u)
        {
            if (u == null || u.Villager == null) return false;
            foreach (var m in AllMercy)
                if (m is Deafness d && d.InArea(u.transform.position)) return true;
            return false;
        }

        public override int ReceiveHit(HitInfo h)
        {
            if (dead || h.Training) return 0;
            var attacker = h.Attacker;
            // Attacks from outside fall silently
            if (attacker == null || !InArea(attacker.transform.position)) return 0;
            if (echoCount >= S.deafnessMaxEcho) return 0;
            if (!CombatRules.RollToHit(ref h, ArmorClass, false))
            {
                CombatRules.Miss(this, h);
                return 0;
            }
            float dmg = CombatRules.RolledDamage(ref h, 0);
            echoCount++;
            echoTotal += dmg;
            AddMark(Hitbox.center + UnityEngine.Random.insideUnitCircle * 0.8f);
            if (attacker.Villager != null)
            {
                var mem = attacker.Villager.Memory;
                mem.inFight = true;
                mem.lastCombatTime = Time.time;
                stored.TryGetValue(attacker, out int n);
                stored[attacker] = ++n;
                // The order is used up: the next queued order (if any) runs
                if (n >= S.deafnessHitsPerOrder && attacker.Worker != null && attacker.Worker.Current is AttackJob aj && ReferenceEquals(aj.TargetObject, this))
                {
                    stored[attacker] = 0;
                    attacker.Worker.EndCurrent();
                }
            }
            return 0;
        }

        void AddMark(Vector2 p)
        {
            var go = new GameObject("Echo");
            go.transform.position = p;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = KingOfNothing.Utilities.ProceduralSprites.Dot;
            sr.color = new Color(0.92f, 0.94f, 1f, 0.75f);
            sr.sortingOrder = short.MaxValue - 70;
            go.transform.localScale = new Vector3(0.18f, 0.18f, 1f);
            go.AddComponent<EchoMark>();
            marks.Add(go);
        }

        void ClearMarks()
        {
            foreach (var m in marks) if (m != null) Destroy(m);
            marks.Clear();
        }

        protected override void EndFight()
        {
            if (echoCount > 0) Burst();
            stored.Clear();
        }

        protected override void TickFight(float dt)
        {
            var s = S;
            inside.Clear();
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && InArea(v.GroundPoint)) inside.Add(v);
            if (inside.Count == 0)
            {
                if (echoCount > 0) Burst();
                return;
            }
            if (Clock < nextPulse) return;
            nextPulse = Clock + s.deafnessPulse;
            Effects.Puff(GroundPoint, new Color(1f, 1f, 1f, 0.25f), 0.5f, s.deafnessArea * 0.5f, 0.8f, Vector2.zero);
            foreach (var v in inside)
            {
                v.ReceiveHit(new HitInfo { Damage = s.deafnessPulseDamage.Roll(), AutoHit = true, Source = this, Multiplier = 1f, BuildingMultiplier = 1f });
                if (v.IsDead) continue;
                // Without an order of the player they are on their own: wander, stuck or a random blow
                var job = v.Movement.Worker != null ? v.Movement.Worker.Current : null;
                if (job != null && !job.IsRoutine) continue;
                int d6 = Dice.Range(1, 6);
                if (d6 <= 3)
                {
                    var to = v.GroundPoint + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 7f);
                    v.Movement.MoveTo(to);
                }
                else if (d6 <= 5) v.Status?.Immobilize(Scaled(2f), true);
                else
                {
                    var blow = new AttackJob(new List<ICombatTarget> { this }) { IsRoutine = true };
                    v.Movement.Worker?.Assign(blow);
                }
                v.Say(PH.SymQuestion, 0.4f);
            }
        }

        /// <summary>The Echo bursts on Deafness (12+ stored attacks: twice their damage; fewer: swallowed).</summary>
        void Burst()
        {
            var s = S;
            int count = echoCount;
            float total = echoTotal;
            echoCount = 0;
            echoTotal = 0f;
            stored.Clear();
            ClearMarks();
            if (count < s.deafnessMinEcho)
            {
                Effects.Puff(GroundPoint, new Color(1f, 1f, 1f, 0.2f), 1.2f, 0.2f, 0.8f, Vector2.zero);
                return;
            }
            Effects.Play(FxKind.ExplosionBig, Hitbox.center, 1.4f, new Color(0.9f, 0.92f, 1f));
            ScreenShake.Shake(0.18f, 0.5f);
            Hurt(total * s.deafnessEchoMultiplier, null);
        }

        protected override void OnDestroy()
        {
            ClearMarks();
            base.OnDestroy();
        }
    }

    /// <summary>A stored attack hanging in the air (bobs slowly).</summary>
    public class EchoMark : MonoBehaviour
    {
        Vector3 origin;
        float phase;

        void Start()
        {
            origin = transform.position;
            phase = UnityEngine.Random.value * 6f;
        }

        void Update() => transform.position = origin + new Vector3(0f, Mathf.Sin(Time.unscaledTime * 2f + phase) * 0.06f, 0f);
    }
}
