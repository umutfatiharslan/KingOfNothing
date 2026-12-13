using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Animals
{
    /// <summary>The five sheep colours (Hayvanlar ve Bitkiler 3.1), rolled at birth.</summary>
    public enum SheepColor
    {
        DirtyWhite = 0,
        DarkChestnut = 1,
        AshGrey = 2,
        NightBlack = 3,
        Copper = 4,
    }

    /// <summary>A behaviour that takes a sheep over (Ancient Giant White Sheep, Sheep's Pleas).</summary>
    public interface ISheepBehaviour
    {
        /// <summary>Returns true when it handled this frame (the normal sheep logic is skipped).</summary>
        bool Tick(Sheep sheep, float dt);
        void OnHit(Sheep sheep, HitInfo hit, int damage);
        /// <summary>Changes the damage of a hit before it lands (thick wool...).</summary>
        float ModifyIncoming(Sheep sheep, HitInfo hit, float damage);
        void OnDeath(Sheep sheep, Unit killer);
        string Save();
        void Load(string json);
    }

    /// <summary>
    /// A sheep: grazes around its home, flees from hunters (the rest of the flock runs too), headbutts back when
    /// attacked (1d4), dies into raw meat. Its colour is rolled at birth and inherited by lambs (1d20: 1-18 a parent's
    /// colour, 19-20 a new one): Dark Chestnut +25% HP and slower, Ash Grey +30% meat, Night Black faster and skittish,
    /// Copper sometimes lambs by itself. Fences stop sheep and they never pass through gates. Some sheep carry a Gift.
    /// </summary>
    public class Sheep : MonoBehaviour, ICombatant, IStatusHost, IHealthDisplay, KingOfNothing.Special.IBookSubject, KingOfNothing.Special.ILowBookPriority
    {
        public static readonly List<Sheep> All = new List<Sheep>();

        enum State
        {
            Idle,
            Graze,
            Walk,
            Flee,
            LookBack,
            Follow,
            Retaliate,
        }

        string id;
        float health, maxHealth;
        int herd;
        Vector2 home;
        bool markedForHunt;
        SheepColor color;
        float scale = 1f;
        float growth = 1f;
        SpriteRenderer body;
        SpriteRenderer mark;
        State state;
        float stateUntil;
        Vector2 target;
        Unit threat;
        Component attacker;
        float nextHeadbutt;
        Unit leader;
        Vector2 leaderDestination;
        float animationTime;
        float nextThreatCheck;
        StatusEffects status;
        bool moving;
        bool pendingLookBack;
        ISheepBehaviour special;
        readonly HashSet<int> seenBy = new HashSet<int>();

        public string Id => id;
        public int Herd => herd;
        public Vector2 Home => home;
        public bool MarkedForHunt => markedForHunt;
        public float Health => health;
        public float MaxHealth => maxHealth;
        public SheepColor Color => color;
        public bool IsLamb => growth < 1f;
        /// <summary>A special creature (giant, Pleas): attacks need hit rolls and special rules apply.</summary>
        public bool IsSpecial => special != null;
        public ISheepBehaviour Special => special;
        /// <summary>Saved by the herd list (special sheep save themselves with their world features).</summary>
        public bool SavedWithHerds { get; set; } = true;
        public SpriteRenderer Body => body;
        public float Scale => scale * Mathf.Lerp(0.6f, 1f, growth);
        public int ArmorClassOverride { get; set; } = 10;
        /// <summary>Gifts the sheep carries (ids of the Gifts system).</summary>
        public readonly List<int> Gifts = new List<int>();

        static CharacterSettings C => CharacterSettings.Current;

        public static string ColorName(SheepColor c)
        {
            switch (c)
            {
                case SheepColor.DarkChestnut: return "Koyu Kestane";
                case SheepColor.AshGrey: return "Kül Gri";
                case SheepColor.NightBlack: return "Gece Siyahı";
                case SheepColor.Copper: return "Bakır";
                default: return "Kirli Beyaz";
            }
        }

        /// <summary>Tint of each colour (multiplied with the white sheep sprite).</summary>
        public static Color Tint(SheepColor c)
        {
            switch (c)
            {
                case SheepColor.DarkChestnut: return new Color(0.42f, 0.243f, 0.149f);
                case SheepColor.AshGrey: return new Color(0.549f, 0.549f, 0.533f);
                case SheepColor.NightBlack: return new Color(0.137f, 0.137f, 0.169f);
                case SheepColor.Copper: return new Color(0.722f, 0.451f, 0.239f);
                default: return new Color(0.914f, 0.894f, 0.831f);
            }
        }

        /// <summary>Colour chances: Dirty White 40%, Dark Chestnut 25%, Ash Grey 17%, Night Black 10%, Copper 8%.</summary>
        public static SheepColor RollColor(System.Random rng = null)
        {
            int d = Dice.Range(1, 100, rng);
            if (d <= 40) return SheepColor.DirtyWhite;
            if (d <= 65) return SheepColor.DarkChestnut;
            if (d <= 82) return SheepColor.AshGrey;
            if (d <= 92) return SheepColor.NightBlack;
            return SheepColor.Copper;
        }

        /// <summary>A lamb's colour: 1d20 1-18 one parent's (1d2 between two), 19-20 a new random colour.</summary>
        public static SheepColor InheritColor(SheepColor a, SheepColor b)
        {
            if (Dice.D20() >= 19) return RollColor();
            return Dice.Range(1, 2) == 1 ? a : b;
        }

        public static Sheep Create(Vector2 position, int herdId, Vector2 herdHome, Transform parent, SheepColor sheepColor, bool lamb = false)
        {
            var go = new GameObject("Sheep");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var sheep = go.AddComponent<Sheep>();
            sheep.id = Guid.NewGuid().ToString("N");
            sheep.herd = herdId;
            sheep.home = herdHome;
            sheep.color = sheepColor;
            sheep.growth = lamb ? 0f : 1f;
            sheep.maxHealth = Mathf.Max(1, C.sheepHealthDice.Roll()) * (sheepColor == SheepColor.DarkChestnut ? 1.25f : 1f);
            sheep.health = sheep.maxHealth;
            sheep.ApplyLook();
            // 5% carry one of the sheep-allowed Gifts
            KingOfNothing.Goblins.GiftRoller.RollForSheep(sheep);
            return sheep;
        }

        void Awake()
        {
            var visual = new GameObject("Body");
            visual.transform.SetParent(transform, false);
            body = visual.AddComponent<SpriteRenderer>();
            status = StatusEffects.Of(this);
            animationTime = UnityEngine.Random.Range(0f, 1f);
            SetState(State.Graze, UnityEngine.Random.Range(2f, 6f));
        }

        void OnEnable()
        {
            All.Add(this);
            KingOfNothing.Special.BookSubjects.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            KingOfNothing.Special.BookSubjects.Remove(this);
        }

        // ------------------------------------------------------------------ its small book (a click on it)

        string KingOfNothing.Special.IBookSubject.BookTitle => DisplayName;

        List<string> KingOfNothing.Special.IBookSubject.BookLines()
        {
            var lines = new List<string> { $"Can: {Mathf.CeilToInt(health)}/{Mathf.CeilToInt(maxHealth)}" };
            lines.Add(IsLamb ? "Kuzu; daha büyüyor." : "Yetişkin.");
            lines.Add(IsHerded ? "Bir çobanın peşinde." : "Sürüsüyle otluyor.");
            if (markedForHunt) lines.Add("Av için işaretlendi.");
            return lines;
        }

        List<(string label, Action action)> KingOfNothing.Special.IBookSubject.BookActions() => new List<(string, Action)>();
        void KingOfNothing.Special.IBookSubject.OnBookOpened() { }
        bool KingOfNothing.Special.IBookSubject.BookHit(Vector2 world) => IsAlive && Hitbox.Contains(world);
        bool KingOfNothing.Special.IBookSubject.NeedsVisitor => false;
        Vector2 KingOfNothing.Special.IBookSubject.BookAnchor => transform.position;
        string KingOfNothing.Special.IBookSubject.BookPicture => null;
        Sprite KingOfNothing.Special.ILowBookPriority.BookSprite => body != null ? body.sprite : null;

        // ------------------------------------------------------------------ for special behaviours

        /// <summary>Walks towards a point (true when there or blocked), with the walk animation.</summary>
        public bool WalkTowards(Vector2 point, float speed)
        {
            bool done = StepTowards(point, speed);
            Animate(done ? C.sheepIdle : C.sheepMove);
            return done;
        }

        public void PlayIdle() => Animate(C.sheepIdle);
        public void PlayGraze() => Animate(C.sheepGrass);
        public void FaceTowards(Vector2 point) => Face(point.x - transform.position.x);

        /// <summary>The attack animation of the sheep is a placeholder: a short lunge of the body.</summary>
        public void Lunge(Vector2 direction, float distance)
        {
            if (body != null) body.transform.localPosition += (Vector3)(direction.normalized * distance);
        }

        /// <summary>Moves the grazing home (white sheep gather around the giant).</summary>
        public void SetHome(Vector2 point) => home = point;

        public void ApplyLook()
        {
            float s = C.sheepScale * Scale;
            body.transform.localScale = new Vector3(s, s, 1f);
            body.transform.localPosition = new Vector3(0f, 0.4f * s, 0f);
            TintController.Of(this).BaseColor = Tint(color);
            var bl = GetComponent<BodyLanguage>();
            if (bl != null) bl.Rebind();
        }

        /// <summary>Turns this sheep into a special creature (giant, Pleas...).</summary>
        public void SetSpecial(ISheepBehaviour behaviour, float newScale, float newMaxHealth, int armorClass, Color tint)
        {
            special = behaviour;
            scale = newScale;
            maxHealth = newMaxHealth;
            health = newMaxHealth;
            ArmorClassOverride = armorClass;
            ApplyLook();
            TintController.Of(this).BaseColor = tint;
            SavedWithHerds = false;
        }

        public void SetScale(float newScale)
        {
            scale = newScale;
            ApplyLook();
        }

        /// <summary>Sets the health directly (Gifts: Glory of Death keeps it on 1).</summary>
        public void SetHealthValue(float value)
        {
            health = Mathf.Clamp(value, 0f, maxHealth);
            HealthBar.NotifyUnit(this);
        }

        public void SetMaxHealth(float newMax, bool keepRatio)
        {
            float ratio = maxHealth > 0f ? health / maxHealth : 1f;
            maxHealth = Mathf.Max(1f, newMax);
            health = keepRatio ? maxHealth * ratio : Mathf.Min(health, maxHealth);
        }

        // ------------------------------------------------------------------ marks and herding

        public void SetMarked(bool marked)
        {
            markedForHunt = marked;
            if (marked && mark == null)
            {
                var go = new GameObject("Hunt Mark");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                mark = go.AddComponent<SpriteRenderer>();
                mark.sortingOrder = short.MaxValue - 40;
            }
            if (mark != null)
            {
                mark.enabled = marked;
                mark.sprite = C.huntMark != null ? C.huntMark : KingOfNothing.Utilities.ProceduralSprites.Dot;
                float s = C.markScale;
                mark.transform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Shepherd (Hunting 10): follows the shepherd to a point.</summary>
        public void Follow(Unit shepherd, Vector2 destination)
        {
            if (special != null) return;
            leader = shepherd;
            leaderDestination = destination;
            SetState(State.Follow, 120f);
            NoteSeenBy(shepherd != null ? shepherd.Villager : null);
        }

        public bool IsHerded => state == State.Follow && leader != null;

        void NoteSeenBy(Villager v)
        {
            if (v == null || color == SheepColor.DirtyWhite) return;
            // The first time a villager herds or hunts this colour: a line in the journal
            int key = (int)color;
            if (KingOfNothing.Game.GameSession.Flag("sheepcolor" + key)) return;
            KingOfNothing.Game.GameSession.SetFlag("sheepcolor" + key);
            v.AddJournal(JournalLines.Format(JournalLines.FirstSheepColor, ColorName(color)));
        }

        // ------------------------------------------------------------------ behaviour

        void SetState(State newState, float seconds)
        {
            state = newState;
            stateUntil = Time.time + seconds;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (growth < 1f)
            {
                growth = Mathf.Min(1f, growth + GameClock.HoursFromSeconds(dt) / (C.lambGrowDays * 24f));
                if (Mathf.Repeat(Time.time, 2f) < dt) ApplyLook();
            }
            if (Gifts.Count > 0 && Mathf.Repeat(Time.time, 1f) < dt) KingOfNothing.Goblins.SheepGifts.Tick(this);
            if (special != null && special.Tick(this, dt))
            {
                UpdateSorting();
                return;
            }
            if (status != null && (status.Disabled || status.IsImmobile))
            {
                Animate(C.sheepIdle);
                UpdateSorting();
                return;
            }
            if (Time.time >= nextThreatCheck)
            {
                nextThreatCheck = Time.time + 0.25f;
                CheckThreat();
            }
            var c = C;
            float speedColor = color == SheepColor.DarkChestnut ? 0.9f : color == SheepColor.NightBlack ? 1.2f : 1f;
            float slow = status != null ? status.SlowMultiplier : 1f;
            switch (state)
            {
                case State.Flee:
                    if (Time.time >= stateUntil || threat == null) SetState(State.Idle, UnityEngine.Random.Range(1f, 2f));
                    else
                    {
                        var away = (Vector2)transform.position - (Vector2)threat.transform.position;
                        if (away.sqrMagnitude < 0.0001f) away = UnityEngine.Random.insideUnitCircle;
                        StepTowards((Vector2)transform.position + away.normalized * 2f, c.sheepFleeSpeed * speedColor * slow);
                    }
                    break;
                case State.Retaliate:
                    UpdateRetaliate(dt);
                    break;
                case State.LookBack:
                    if (threat != null) Face(threat.transform.position.x - transform.position.x);
                    if (Time.time >= stateUntil) SetState(State.Idle, 0.5f);
                    break;
                case State.Follow:
                    UpdateFollow();
                    break;
                case State.Walk:
                    if (Time.time >= stateUntil || StepTowards(target, c.sheepWalkSpeed * speedColor * slow)) SetState(State.Graze, UnityEngine.Random.Range(3f, 8f));
                    break;
                default:
                    if (Time.time >= stateUntil) ChooseNext();
                    break;
            }
            bool walking = state == State.Flee || state == State.Walk || state == State.Retaliate || (state == State.Follow && moving);
            Animate(walking ? c.sheepMove : state == State.Graze ? c.sheepGrass : c.sheepIdle);
            UpdateSorting();
        }

        void ChooseNext()
        {
            if (UnityEngine.Random.value < 0.6f)
            {
                target = home + UnityEngine.Random.insideUnitCircle * 4f;
                SetState(State.Walk, 8f);
            }
            else SetState(UnityEngine.Random.value < 0.6f ? State.Graze : State.Idle, UnityEngine.Random.Range(2f, 6f));
        }

        void UpdateFollow()
        {
            if (leader == null)
            {
                SetState(State.Idle, 1f);
                return;
            }
            Vector2 leaderPos = leader.transform.position;
            bool leaderArrived = (leaderPos - leaderDestination).sqrMagnitude < 1.5f * 1.5f && !leader.IsMoving;
            var behind = leaderPos + ((Vector2)transform.position - leaderPos).normalized * 1.2f;
            moving = ((Vector2)transform.position - leaderPos).sqrMagnitude > 1.6f * 1.6f;
            if (moving) StepTowards(behind, Mathf.Max(C.sheepWalkSpeed * 2.5f, leader.CurrentSpeed), true);
            if (leaderArrived && !moving || Time.time >= stateUntil)
            {
                home = transform.position;
                leader = null;
                SetState(State.Graze, UnityEngine.Random.Range(2f, 5f));
            }
        }

        /// <summary>The attacked sheep headbutts back (1d4); the flock flees.</summary>
        void UpdateRetaliate(float dt)
        {
            var target = attacker as ICombatTarget;
            if (attacker == null || target == null || !target.IsAlive || Time.time >= stateUntil)
            {
                SetState(State.Flee, C.sheepFleeSeconds);
                return;
            }
            Vector2 to = target.GroundPoint - (Vector2)transform.position;
            if (to.magnitude > 0.9f)
            {
                StepTowards(target.GroundPoint, C.sheepFleeSpeed);
                return;
            }
            Face(to.x);
            if (Time.time < nextHeadbutt) return;
            nextHeadbutt = Time.time + 1.2f;
            var hit = new HitInfo
            {
                Damage = Dice.Roll(C.sheepHeadbutt.count, C.sheepHeadbutt.sides, C.sheepHeadbutt.bonus),
                DicePart = Dice.Roll(1, Mathf.Max(1, C.sheepHeadbutt.sides)),
                Source = this,
                HitBonus = 0,
                Multiplier = KingOfNothing.Goblins.GiftEffects.SheepDamageMultiplier(this),
            };
            hit.DicePart = Mathf.Min(hit.DicePart, hit.Damage);
            // The headbutt (the sheep attack animation is a placeholder: a short lunge)
            body.transform.localPosition += (Vector3)(to.normalized * 0.12f);
            target.ReceiveHit(hit);
        }

        void LateUpdate()
        {
            if (pendingLookBack && state != State.Flee)
            {
                pendingLookBack = false;
                if (threat != null) SetState(State.LookBack, 2.5f);
            }
            if (body != null)
            {
                float s = C.sheepScale * Scale;
                body.transform.localPosition = Vector3.MoveTowards(body.transform.localPosition, new Vector3(0f, 0.4f * s, 0f), Time.deltaTime * 2f);
            }
        }

        void CheckThreat()
        {
            if (state == State.Follow || state == State.Retaliate) return;
            Unit nearest = null;
            float best = float.MaxValue;
            foreach (var v in Villager.All)
            {
                if (v == null || v.Movement == null || v.Movement.IsHidden) continue;
                if (!ReferenceEquals(v.Movement.CurrentTarget, this) && !(v.Movement.CurrentTarget is Sheep other && other.herd == herd)) continue;
                // Hunting Party (15): the skittish flee distance does not apply to him
                int hunting = v.Stats.Get(StatType.Hunting);
                float flee = StatEffects.FleeDistance(hunting);
                if (color == SheepColor.NightBlack && !v.Stats.Has(StatType.Hunting, 15)) flee *= 1.5f;
                float d = Vector2.Distance(v.transform.position, transform.position);
                if (d < flee && d < best)
                {
                    best = d;
                    nearest = v.Movement;
                }
            }
            if (nearest != null && state != State.Flee && state != State.LookBack) StartFleeing(nearest);
        }

        void StartFleeing(Unit from)
        {
            threat = from;
            float seconds = C.sheepFleeSeconds;
            var v = from != null ? from.Villager : null;
            NoteSeenBy(v);
            // Curious Prey (Hunting 5): stops after a few seconds and looks back
            bool curious = v != null && v.Stats.Has(StatType.Hunting, 5);
            if (curious) seconds = Mathf.Min(seconds, StatSettings.Current.curiousSeconds);
            SetState(State.Flee, seconds);
            if (curious) pendingLookBack = true;
        }

        /// <summary>Steps towards a point; fences block, and gates never let sheep through.</summary>
        bool StepTowards(Vector2 point, float speed, bool herded = false)
        {
            Vector2 p = transform.position;
            var to = point - p;
            float step = speed * Time.deltaTime;
            if (to.magnitude <= step) return true;
            var next = p + to.normalized * step;
            if (!CanStand(next))
            {
                // Blocked (water, a solid object, a fence or a gate): try sideways, else give up
                var side = new Vector2(-to.y, to.x).normalized * step;
                if (CanStand(p + side)) next = p + side;
                else if (CanStand(p - side)) next = p - side;
                else return true;
            }
            transform.position = new Vector3(next.x, next.y, 0f);
            Face(to.x);
            return false;
        }

        static bool CanStand(Vector2 point)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return true;
            var cell = MapData.WorldToCell(point);
            return map.IsWalkable(cell) && !KingOfNothing.World.Buildings.Fences.BlocksAnimals(cell);
        }

        void Face(float dx)
        {
            if (body != null && Mathf.Abs(dx) > 0.01f) body.flipX = dx < 0f;
        }

        void Animate(Sprite[] frames)
        {
            if (body == null || frames == null || frames.Length == 0) return;
            animationTime += Time.deltaTime;
            body.sprite = frames[(int)(animationTime * 8f) % frames.Length];
        }

        void UpdateSorting()
        {
            int order = MapSorting.Order(transform.position.x, transform.position.y);
            if (body != null) body.sortingOrder = order;
        }

        // ------------------------------------------------------------------ combat target

        public bool IsAlive => this != null && health > 0f;
        public string DisplayName => special is KingOfNothing.Animals.INamedCreature named ? named.CreatureName
            : (IsLamb ? "Kuzu" : "Koyun") + " (" + ColorName(color) + ")" + (markedForHunt ? " · avlanacak" : "");
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                // the box follows the drawn size (sheep scale 0.5 was the original size)
                float s = Scale * C.sheepScale / 0.5f;
                return new Rect(p.x - 0.35f * s, p.y - 0.05f, 0.7f * s, 0.5f * s);
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Animal;
        public bool Moves => true;
        public bool IsPlayerSide => false;
        public int ArmorClass => ArmorClassOverride + KingOfNothing.Goblins.GiftEffects.SheepArmorBonus(this);
        public int SaveBonus(SaveKind kind) => 0;
        public bool ImmuneToStatus => false;
        public float StatusIconHeight => 0.8f * Scale;
        public float CurrentHealth => health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, 0.75f * Scale, 0f);
        public bool BarHidden => false;

        public void TakeStatusDamage(int amount)
        {
            if (health <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            HealthBar.NotifyUnit(this);
            if (health <= 0f) Die(null);
        }

        public int ReceiveHit(HitInfo hit)
        {
            if (health <= 0f || hit.Training) return 0;
            if (!hit.AutoHit || IsSpecial)
            {
                if (!CombatRules.RollToHit(ref hit, ArmorClass, status != null && status.Helpless))
                {
                    CombatRules.Miss(this, hit);
                    return 0;
                }
            }
            float damage = CombatRules.RolledDamage(ref hit, 0);
            damage = KingOfNothing.Goblins.GiftEffects.SheepIncoming(this, hit, damage);
            if (special != null) damage = special.ModifyIncoming(this, hit, damage);
            int dealt = Mathf.Max(damage > 0f ? 1 : 0, Mathf.RoundToInt(damage));
            if (dealt <= 0) return 0;
            float before = health;
            health = Mathf.Max(0f, health - dealt);
            HealthBar.NotifyUnit(this);
            CombatRules.ApplyStatus(this, hit);
            CombatRules.Feedback(this, hit, false);
            var hunter = hit.Attacker != null ? hit.Attacker.Villager : null;
            if (hunter != null) hunter.GainXp(StatType.Hunting, before - health);
            special?.OnHit(this, hit, dealt);
            if (health <= 0f)
            {
                if (KingOfNothing.Goblins.GiftEffects.SheepLethal(this)) return dealt;
                Die(hit.Attacker);
                return Mathf.RoundToInt(before);
            }
            if (special == null)
            {
                // The attacked sheep headbutts back; the rest of the flock flees
                var src = hit.Source != null ? hit.Source : hit.Attacker;
                if (src != null && !hit.Ranged)
                {
                    attacker = src;
                    SetState(State.Retaliate, 6f);
                }
                else if (hit.Attacker != null) StartFleeing(hit.Attacker);
                foreach (var s in All)
                    if (s != null && s != this && s.herd == herd && s.special == null && hit.Attacker != null) s.StartFleeing(hit.Attacker);
            }
            return dealt;
        }

        public void Die(Unit killer)
        {
            if (this == null) return;
            health = 0f;
            var map = MapData.Instance;
            var c = C;
            var killerVillager = killer != null ? killer.Villager : null;
            if (killerVillager != null)
            {
                killerVillager.GainXp(StatType.Hunting, maxHealth);
                killerVillager.CountTitle(TitleCounter.AnimalsHunted);
            }
            bool exploded = KingOfNothing.Goblins.GiftEffects.SheepDied(this);
            if (special != null) special.OnDeath(this, killer);
            else if (!exploded && map != null && map.IsReady && c.rawMeat != null)
            {
                float meat = c.sheepMeat.Roll();
                if (color == SheepColor.AshGrey) meat *= 1.3f;
                meat *= 1f + StatEffects.LootBonus(killerVillager);
                var cell = MapData.WorldToCell(transform.position);
                ItemDropper.Drop(new List<DropEntry> { new DropEntry(c.rawMeat, Dice.RoundByChance(meat)) }, new RectInt(cell, Vector2Int.one), Edits, map);
            }
            KingOfNothing.Special.OldestTale.NotifyDeath(maxHealth, 0f);
            Destroy(gameObject);
        }

        static Transform Edits
        {
            get
            {
                var generator = UnityEngine.Object.FindAnyObjectByType<MapGenerator>();
                return generator != null ? generator.EditsRoot : null;
            }
        }

        // ------------------------------------------------------------------ save

        public CharacterSave.SheepSave Capture() => new CharacterSave.SheepSave
        {
            id = id,
            x = transform.position.x,
            y = transform.position.y,
            homeX = home.x,
            homeY = home.y,
            health = health,
            maxHealth = maxHealth,
            herd = herd,
            marked = markedForHunt,
            color = (int)color + (IsLamb ? 100 : 0),
            extra = KingOfNothing.Goblins.GiftRoller.SaveGifts(Gifts),
        };

        public void Restore(CharacterSave.SheepSave s)
        {
            id = s.id;
            herd = s.herd;
            home = new Vector2(s.homeX, s.homeY);
            color = (SheepColor)(s.color % 100);
            growth = s.color >= 100 ? 0.5f : 1f;
            maxHealth = s.maxHealth > 0f ? s.maxHealth : maxHealth;
            health = Mathf.Clamp(s.health, 1f, maxHealth);
            Gifts.Clear();
            Gifts.AddRange(KingOfNothing.Goblins.GiftRoller.LoadGifts(s.extra));
            SetMarked(s.marked);
            ApplyLook();
        }
    }

    /// <summary>A creature with its own name (giant sheep, Pleas) shown instead of "Koyun".</summary>
    public interface INamedCreature
    {
        string CreatureName { get; }
    }
}
