using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// A character from outside the kingdom (Özel Karakterler): the Smiling Knight, the Oldest Tale, the Mercy of the
    /// God. A placeholder figure with stats, health, a melee blow and a book of its own (clicking opens it; the game
    /// pauses). Not a member of the kingdom; its death is not a kingdom death.
    /// </summary>
    public abstract class SpecialBeing : MonoBehaviour, ICombatant, IStatusHost, IHealthDisplay, IBookSubject
    {
        public static readonly List<SpecialBeing> All = new List<SpecialBeing>();

        protected PlaceholderVisual look;
        protected StatusEffects status;
        protected float health = 50f, maxHealth = 50f;
        protected int armor = 10, hit;
        protected DiceSpec damage = new DiceSpec(1, 8, 1);
        protected float interval = 1.2f, reach = 1f, speed = 2f;
        protected ICombatTarget foe;
        protected float nextAttack;
        Vector2 destination;
        bool moving;
        protected bool dead;

        public abstract string BeingName { get; }
        /// <summary>Lines of its book (name, stats, its journal).</summary>
        public abstract List<string> BookLines();
        /// <summary>A villager of the kingdom attacked it.</summary>
        protected virtual void OnAttacked(HitInfo hit) { }
        protected virtual bool Lethal(HitInfo hit) => false;
        protected virtual void OnDied(Component killer) { }
        /// <summary>Health was lost (before the lethal check).</summary>
        protected virtual void AfterDamaged(float amount) { }
        public virtual bool Immune => false;
        /// <summary>Buttons of its book (the Smiling Knight's duel...).</summary>
        public virtual List<(string label, Action action)> BookActions() => new List<(string, Action)>();
        /// <summary>The book was opened (first meeting).</summary>
        public virtual void OnBookOpened() { }
        public bool IsDeadBeing => dead;

        // ------------------------------------------------------------------ book subject
        public string BookTitle => BeingName;
        public bool BookHit(Vector2 world) => !dead && Hitbox.Contains(world);
        public virtual bool NeedsVisitor => false;
        public Vector2 BookAnchor => GroundPoint;
        public string BookPicture => look != null ? look.Entry.id : null;

        protected void Build(string placeholderId, float scale, Color? color = null)
        {
            look = PlaceholderVisual.Attach(gameObject, placeholderId, scale, Vector2.zero, true);
            look.SetLabelText(BeingName);
            if (color.HasValue) look.SetColor(color.Value);
            status = StatusEffects.Of(this);
            if (!All.Contains(this)) All.Add(this);
            if (!CombatTargets.Enemies.Contains(this)) CombatTargets.Enemies.Add(this);
            BookSubjects.Add(this);
        }

        protected virtual void OnDestroy()
        {
            All.Remove(this);
            CombatTargets.Enemies.Remove(this);
            BookSubjects.Remove(this);
        }

        public void MoveTo(Vector2 p)
        {
            destination = p;
            moving = true;
        }

        public void Stop() => moving = false;

        protected virtual void Update()
        {
            if (dead) return;
            if (status != null && (status.Disabled || status.IsImmobile)) return;
            if (moving)
            {
                Vector2 p = transform.position;
                var to = destination - p;
                float step = speed * (status != null ? status.SlowMultiplier : 1f) * Time.deltaTime;
                if (to.magnitude <= step) moving = false;
                else
                {
                    var next = p + to.normalized * step;
                    var map = MapData.Instance;
                    if (map == null || !map.IsReady || map.IsWalkable(MapData.WorldToCell(next))) transform.position = new Vector3(next.x, next.y, 0f);
                    else moving = false;
                }
            }
            look?.UpdateSorting();
        }

        /// <summary>Hits its foe when it is in reach (it never chases unless the subclass moves it).</summary>
        protected bool FightFoe(bool chase)
        {
            if (foe == null || !CombatTargets.Valid(foe)) return false;
            float d = Vector2.Distance(foe.GroundPoint, GroundPoint);
            if (d > reach + 0.4f)
            {
                if (chase) MoveTo(foe.GroundPoint);
                return true;
            }
            Stop();
            if (Time.time < nextAttack) return true;
            nextAttack = Time.time + interval;
            int dmg = damage.Roll();
            var h = new HitInfo { Damage = dmg, DicePart = Mathf.Max(0, dmg - damage.bonus), HitBonus = hit, Source = this, Multiplier = AttackMultiplier, BuildingMultiplier = 1f };
            foe.ReceiveHit(h);
            return true;
        }

        protected virtual float AttackMultiplier => 1f;

        // ------------------------------------------------------------------ combat target

        public bool IsAlive => this != null && !dead && health > 0f;
        public string DisplayName => BeingName;
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                float s = look != null && look.Entry != null ? look.Entry.size.y : 1f;
                return new Rect(p.x - 0.35f, p.y - 0.05f, 0.7f, Mathf.Max(0.8f, s));
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Enemy;
        public bool Moves => true;
        public virtual int ArmorClass => armor;
        public virtual int SaveBonus(SaveKind kind) => 0;
        public bool IsPlayerSide => false;
        public bool ImmuneToStatus => Immune;
        public float StatusIconHeight => Hitbox.height + 0.1f;
        public float CurrentHealth => health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, Hitbox.height + 0.12f, 0f);
        public bool BarHidden => FogOfWar.IsHidden(transform.position);

        public void TakeStatusDamage(int amount) => Hurt(amount, null);

        public virtual int ReceiveHit(HitInfo h)
        {
            if (dead || h.Training) return 0;
            if (h.Attacker != null && h.Attacker.Villager != null)
            {
                OnAttacked(h);
                if (foe == null || !CombatTargets.Valid(foe)) foe = h.Attacker.Villager;
            }
            if (Immune) return 0;
            if (!CombatRules.RollToHit(ref h, ArmorClass, status != null && status.Helpless))
            {
                CombatRules.Miss(this, h);
                return 0;
            }
            float dmg = CombatRules.RolledDamage(ref h, SaveBonus(h.Save));
            int dealt = Mathf.Max(1, Mathf.RoundToInt(dmg));
            CombatRules.Feedback(this, h, h.Crit);
            return Hurt(dealt, h.Attacker != null ? (Component)h.Attacker : h.Source, h);
        }

        protected int Hurt(float amount, Component by, HitInfo h = default)
        {
            if (dead || amount <= 0f) return 0;
            float before = health;
            health = Mathf.Max(0f, health - amount);
            HealthBar.NotifyUnit(this);
            AfterDamaged(before - health);
            if (dead) return Mathf.RoundToInt(before - health);
            if (health <= 0f)
            {
                if (Lethal(h)) return Mathf.RoundToInt(before - health);
                Kill(by);
            }
            return Mathf.RoundToInt(before - health);
        }

        public void Kill(Component by)
        {
            if (dead) return;
            dead = true;
            health = 0f;
            OnDied(by);
            OldestTale.NotifyDeath(maxHealth, damage.Average, this);
            Destroy(gameObject);
        }

        public void SetHealth(float value)
        {
            health = Mathf.Clamp(value, 0f, maxHealth);
            HealthBar.NotifyUnit(this);
        }
    }
}
