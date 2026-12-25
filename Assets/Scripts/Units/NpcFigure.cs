using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// A simple figure that is not a member of the kingdom (a merchant, a slave of a convoy, a stray warrior, an escorted
    /// traveller): a placeholder square (or a sprite) with its name, walking on the map, with health. Goblins can hunt
    /// it; the kingdom can attack it (the owners decide what that means).
    /// </summary>
    public class NpcFigure : MonoBehaviour, ICombatant, IStatusHost, IHealthDisplay, KingOfNothing.Special.IBookSubject, KingOfNothing.Special.ILowBookPriority
    {
        public static readonly List<NpcFigure> All = new List<NpcFigure>();

        public string Name = "Yolcu";
        public string PlaceholderId = PH.Traveller;
        public float Speed = 2f;
        public int Armor = 10;
        public bool GoblinPrey = true;
        /// <summary>Several figures sharing one health pool (a caravan): the owner keeps it.</summary>
        public Func<float> SharedHealth;
        public Action<float> SharedDamage;
        public event Action<NpcFigure, HitInfo, int> Struck;
        public event Action<NpcFigure> Died;

        float health = 20f, maxHealth = 20f;
        Vector2 destination;
        bool moving;
        PlaceholderVisual look;
        StatusEffects status;
        bool dead;

        public static NpcFigure Create(string name, string placeholderId, Vector2 at, float hp, float scale = 1f, Color? tint = null)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(at.x, at.y, 0f);
            var f = go.AddComponent<NpcFigure>();
            f.Name = name;
            f.PlaceholderId = placeholderId;
            f.maxHealth = f.health = Mathf.Max(1f, hp);
            f.look = PlaceholderVisual.Attach(go, placeholderId, scale, Vector2.zero, true);
            f.look.SetLabelText(name);
            if (tint.HasValue) f.look.SetColor(tint.Value);
            f.status = StatusEffects.Of(f);
            return f;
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

        // ------------------------------------------------------------------ its book (a click on it)

        /// <summary>The book of the group it belongs to (a Stray Warrior camp...); null = its own small book.</summary>
        public KingOfNothing.Special.IBookSubject Owner { get; set; }
        /// <summary>It opens a window of its own on a click (the merchant's shop): no book then.</summary>
        public bool HasOwnWindow { get; set; }

        string KingOfNothing.Special.IBookSubject.BookTitle => Owner != null ? Owner.BookTitle : Name;

        List<string> KingOfNothing.Special.IBookSubject.BookLines()
        {
            if (Owner != null) return Owner.BookLines();
            return new List<string> { $"Can: {Mathf.CeilToInt(CurrentHealth)}/{Mathf.CeilToInt(maxHealth)}", moving ? "Yolda." : "Bekliyor." };
        }

        List<(string label, Action action)> KingOfNothing.Special.IBookSubject.BookActions() =>
            Owner != null ? Owner.BookActions() : new List<(string, Action)>();

        void KingOfNothing.Special.IBookSubject.OnBookOpened() => Owner?.OnBookOpened();
        bool KingOfNothing.Special.IBookSubject.BookHit(Vector2 world)
        {
            if (!IsAlive || HasOwnWindow) return false;
            Vector2 p = transform.position;
            return new Rect(p.x - 0.35f, p.y - 0.05f, 0.7f, 1.1f).Contains(world);
        }
        bool KingOfNothing.Special.IBookSubject.NeedsVisitor => Owner != null && Owner.NeedsVisitor;
        Vector2 KingOfNothing.Special.IBookSubject.BookAnchor => transform.position;
        string KingOfNothing.Special.IBookSubject.BookPicture => Owner != null ? Owner.BookPicture : PlaceholderId;
        Sprite KingOfNothing.Special.ILowBookPriority.BookSprite => null;

        public PlaceholderVisual Look => look;
        public bool IsMoving => moving;

        public void SetColor(Color c) => look?.SetColor(c);
        public void SetLabel(string text) => look?.SetLabelText(text);

        // ------------------------------------------------------------------ drawn with a pack's character sprites

        SpriteRenderer body;
        PawnAnimationSet animations;
        InteractionTool weapon;
        float animTime, attackUntil;
        bool facingLeft;

        /// <summary>
        /// Draws the figure with the animations of a class (idle, run and the weapon's blow) instead of the
        /// placeholder: merchants as villagers, the stray warriors as black warriors, lancers and archers.
        /// </summary>
        public void UseAnimations(PawnAnimationSet set, InteractionTool weaponTool = InteractionTool.Auto)
        {
            if (set == null || set.idle == null || set.idle.Length == 0) return;
            animations = set;
            weapon = weaponTool;
            if (body == null)
            {
                var go = new GameObject("Body");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                body = go.AddComponent<SpriteRenderer>();
            }
            body.sprite = set.idle[0];
            look?.SetVisible(false);
        }

        /// <summary>A blow of its weapon (shown for the given seconds).</summary>
        public void PlayAttack(float seconds) => attackUntil = Time.time + Mathf.Max(0.2f, seconds);

        public void Face(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f) facingLeft = direction.x < 0f;
        }

        void Animate()
        {
            if (body == null || animations == null) return;
            animTime += Time.deltaTime;
            bool hidden = FogOfWar.IsHidden(transform.position);
            body.enabled = !hidden;
            if (hidden) return;
            Sprite[] frames = animations.idle;
            if (Time.time < attackUntil)
            {
                var tool = animations.ForTool(weapon);
                if (tool != null && tool.interact != null && tool.interact.Length > 0) frames = tool.interact;
            }
            else if (moving && animations.run != null && animations.run.Length > 0) frames = animations.run;
            if (frames != null && frames.Length > 0) body.sprite = frames[(int)(animTime * animations.framesPerSecond) % frames.Length];
            body.flipX = facingLeft;
            body.sortingOrder = MapSorting.Order(transform.position.x, transform.position.y);
        }

        public void MoveTo(Vector2 point)
        {
            destination = point;
            moving = true;
        }

        public void Stop() => moving = false;

        void Update()
        {
            Animate();
            if (dead || !moving) return;
            if (status != null && (status.Disabled || status.IsImmobile)) return;
            Vector2 p = transform.position;
            var to = destination - p;
            float step = Speed * (status != null ? status.SlowMultiplier : 1f) * Time.deltaTime;
            if (to.magnitude <= step)
            {
                transform.position = new Vector3(destination.x, destination.y, 0f);
                moving = false;
                return;
            }
            Face(to);
            var next = p + to.normalized * step;
            var map = MapData.Instance;
            if (map != null && map.IsReady && !map.IsWalkable(MapData.WorldToCell(next)))
            {
                var side = new Vector2(-to.y, to.x).normalized * step;
                if (map.IsWalkable(MapData.WorldToCell(p + side))) next = p + side;
                else if (map.IsWalkable(MapData.WorldToCell(p - side))) next = p - side;
                else
                {
                    moving = false;
                    return;
                }
            }
            transform.position = new Vector3(next.x, next.y, 0f);
            look?.UpdateSorting();
        }

        // ------------------------------------------------------------------ combat

        public bool IsAlive => this != null && !dead && CurrentHealth > 0f;
        public string DisplayName => Name;
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - 0.35f, p.y - 0.05f, 0.7f, 1f);
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Character;
        public bool Moves => true;
        public int ArmorClass => Armor;
        public int SaveBonus(SaveKind kind) => 0;
        public bool IsPlayerSide => false;
        public bool ImmuneToStatus => false;
        public float StatusIconHeight => 1.1f;
        public float CurrentHealth => SharedHealth != null ? SharedHealth() : health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, 1.15f, 0f);
        public bool BarHidden => FogOfWar.IsHidden(transform.position);

        public void SetMaxHealth(float value)
        {
            maxHealth = Mathf.Max(1f, value);
            health = Mathf.Min(health, maxHealth);
        }

        public void TakeStatusDamage(int amount) => Damage(amount);

        public int ReceiveHit(HitInfo hit)
        {
            if (dead || hit.Training) return 0;
            if (!CombatRules.RollToHit(ref hit, ArmorClass, status != null && status.Helpless))
            {
                CombatRules.Miss(this, hit);
                return 0;
            }
            int dealt = Mathf.Max(1, Mathf.RoundToInt(CombatRules.RolledDamage(ref hit, 0)));
            CombatRules.Feedback(this, hit, hit.Crit);
            Damage(dealt);
            Struck?.Invoke(this, hit, dealt);
            return dealt;
        }

        public void Damage(float amount)
        {
            if (dead || amount <= 0f) return;
            if (SharedDamage != null) SharedDamage(amount);
            else health = Mathf.Max(0f, health - amount);
            HealthBar.NotifyUnit(this);
            if (CurrentHealth <= 0f) Die();
        }

        public void Die()
        {
            if (dead) return;
            dead = true;
            Died?.Invoke(this);
            KingOfNothing.Visuals.DeathEffect.Play(GroundPoint);
            Destroy(gameObject);
        }

        public void Leave() => Destroy(gameObject);
    }
}
