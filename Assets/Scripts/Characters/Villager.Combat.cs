using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public partial class Villager : ICombatant
    {
        float defensePenaltyUntil;
        int defensePenalty;

        /// <summary>A villager lost health to a blow or a hurt (pain wakes the Forest Piper's captives).</summary>
        public static event System.Action<Villager, float> Damaged;

        // ------------------------------------------------------------------ combat target

        public bool IsAlive => this != null && !dead && isActiveAndEnabled && unit != null && !unit.IsHidden && !IsEquipping;
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                return new Rect(p.x - 0.3f, p.y - 0.05f, 0.6f, 0.9f);
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Character;
        public bool Moves => true;
        public bool IsPlayerSide => true;
        public int ArmorClass => CombatRules.ArmorClass(this);
        public int SaveBonus(SaveKind kind) => CombatRules.SaveBonus(this, kind);
        /// <summary>Unshakable (Defense 20): immune to stun, bleed, armor break, burn, knockback, immobility, fear.</summary>
        public bool ImmuneToStatus => stats.Has(StatType.Defense, 20);
        public float StatusIconHeight => 1.2f * Mathf.Max(0.5f, identity.height);

        public float CurrentHealth => needs.Health.current;
        public float MaximumHealth => needs.Health.max;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, 1.05f * Mathf.Max(0.5f, identity.height), 0f);
        public bool BarHidden => unit == null || unit.IsHidden;

        /// <summary>Hit bonus from % bonuses (every 5% = +1).</summary>
        public int HitBonusFromPercent => 0;

        /// <summary>Defense lost to the Flesh Cleaver Gift (-2 per hit for 10 s, max -20; Defense may go below 0).</summary>
        public int DefensePenalty => Time.time < defensePenaltyUntil ? defensePenalty : 0;

        public void AddDefensePenalty(int points, int max, float seconds)
        {
            if (ImmuneToStatus) return;
            if (Time.time >= defensePenaltyUntil) defensePenalty = 0;
            defensePenalty = Mathf.Min(max, defensePenalty + points);
            defensePenaltyUntil = Time.time + seconds;
        }

        public CharacterSettings Config => C;

        public void TakeStatusDamage(int amount)
        {
            if (amount <= 0 || dead) return;
            // Iron Body (Health 15): bleed and burn hurt less
            float a = amount;
            if (stats.Has(StatType.Health, 15)) a *= 1f - S.ironBodyDotCut;
            ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(a)), null);
        }

        public int ReceiveHit(HitInfo hit) => CombatRules.HitVillager(this, hit);

        /// <summary>Executioner's Grace: current HP becomes 1, ignoring every reduction.</summary>
        public void SetHealthToOne()
        {
            if (dead) return;
            needs.Health.Set(1f);
            HealthBar.NotifyUnit(this);
        }

        /// <summary>
        /// Damage after the combat rules. The Iron Body shield absorbs first; a lethal blow can be refused by Ozan's
        /// melody (never below 1 while playing), Last Word (Sword 20, once a day) or Immortal Will (Health 20, once in
        /// 7 days). Surviving with exactly 1 HP earns Born from Ashes.
        /// </summary>
        public int ApplyDamage(float damage, Unit attacker)
        {
            if (damage <= 0f || dead) return 0;
            if (Time.time < memory.invulnerableUntil) return 0;
            if (memory.shieldAmount > 0f)
            {
                float absorbed = Mathf.Min(memory.shieldAmount, damage);
                memory.shieldAmount -= absorbed;
                damage -= absorbed;
            }
            if (damage <= 0f) return 0;
            float before = needs.Health.current;
            float after = before - damage;
            if (after < 1f)
            {
                int today = KingOfNothing.Core.GameCalendar.Day;
                if (MinimumHealth >= 1f) after = 1f;
                else if (stats.Has(StatType.Sword, 20) && memory.lastWordDay != today)
                {
                    memory.lastWordDay = today;
                    memory.invulnerableUntil = Time.time + S.invulnerableSeconds;
                    after = 1f;
                    // Friends within 5 cells take heart
                    foreach (var other in All)
                        if (other != null && other != this && (other.GroundPoint - GroundPoint).sqrMagnitude <= 25f) other.AddMood(5f);
                }
                else if (stats.Has(StatType.Health, 20) && today - memory.immortalDay >= S.immortalWillDays)
                {
                    memory.immortalDay = today;
                    memory.invulnerableUntil = Time.time + S.invulnerableSeconds;
                    after = Mathf.Max(1f, MaxHealth * S.immortalWillHealth);
                }
            }
            if (after <= 0f)
            {
                needs.Health.Set(0f);
                HealthBar.NotifyUnit(this);
                Die("savaş", attacker);
                return Mathf.RoundToInt(before);
            }
            needs.Health.Set(after);
            if (Mathf.Approximately(needs.Health.current, 1f) && before > 1f) EarnTitle(TitleType.BornFromAshes);
            HealthBar.NotifyUnit(this);
            if (before > after) Damaged?.Invoke(this, before - after);
            return Mathf.RoundToInt(before - needs.Health.current);
        }
    }
}
