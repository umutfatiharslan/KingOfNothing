using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// The Gifts a sheep may carry (Gifts of the Gods 3.5; marked S): Nightmare Paralysis, United Heart, Glory of
    /// Death, Tongue of Mourning, Numb Shell, Frenzy of the Crowd, Last Gift, Flesh Splinter, Sediment of Ages and
    /// Dawn's Might (health only). The sheep's Gift DC is 12.
    /// </summary>
    public static class SheepGifts
    {
        const int DC = 12;

        class State
        {
            public int numbHits;
            public float lastHit = -99f;
            public bool gloryUsed;
            public float gloryUntil;
            public int tongueDay = -1, paralysisDay = -1;
            public float baseMax;
            public int bornDay;
        }

        static readonly Dictionary<Sheep, State> states = new Dictionary<Sheep, State>();

        static bool Has(Sheep s, Gift g) => s != null && s.Gifts.Contains((int)g);

        static State Of(Sheep s)
        {
            if (!states.TryGetValue(s, out var st))
            {
                st = new State { baseMax = s.MaxHealth, bornDay = GameCalendar.Day };
                states[s] = st;
            }
            return st;
        }

        public static void OnBirth(Sheep s)
        {
            var st = Of(s);
            if (Has(s, Gift.NumbShell)) s.SetMaxHealth(s.MaxHealth * 2f, false);
            if (Has(s, Gift.FleshSplinter)) s.SetMaxHealth(s.MaxHealth * 1.3f, false);
            st.baseMax = s.MaxHealth;
        }

        public static float DamageMultiplier(Sheep s)
        {
            if (!Has(s, Gift.FrenzyOfTheCrowd)) return 1f;
            int friends = 0;
            foreach (var o in Sheep.All)
                if (o != null && o != s && o.IsAlive && (o.GroundPoint - s.GroundPoint).sqrMagnitude <= 16f) friends++;
            return 1f + Mathf.Min(0.4f, 0.05f * friends);
        }

        public static int ArmorBonus(Sheep s) => Has(s, Gift.NumbShell) ? 2 : 0;

        public static float Incoming(Sheep s, HitInfo hit, float damage)
        {
            var st = Of(s);
            if (Time.time - st.lastHit > 10f) st.numbHits = 0;
            st.lastHit = Time.time;
            if (Has(s, Gift.NumbShell) && st.numbHits < 3)
            {
                st.numbHits++;
                damage = Mathf.Min(damage, 5f);
            }
            if (Has(s, Gift.UnitedHeart))
            {
                var near = new List<Sheep>();
                foreach (var o in Sheep.All)
                    if (o != null && o != s && o.IsAlive && o.Herd == s.Herd && (o.GroundPoint - s.GroundPoint).sqrMagnitude <= 225f) near.Add(o);
                if (near.Count > 0)
                {
                    int n = Mathf.Min(3, near.Count);
                    float share = damage * 0.5f / n;
                    for (int i = 0; i < n; i++) near[i].TakeStatusDamage(Mathf.Max(1, Mathf.RoundToInt(share)));
                    damage *= 0.5f;
                }
            }
            if (Has(s, Gift.FleshSplinter))
            {
                var attacker = hit.Attacker != null ? hit.Attacker.Villager : null;
                foreach (var v in Villager.All)
                {
                    if (v == null || !v.IsAlive || (v.GroundPoint - s.GroundPoint).sqrMagnitude > 4f) continue;
                    v.ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(damage * (v == attacker && !hit.Ranged ? 0.4f : 0.2f))), null);
                }
            }
            // Nightmare Paralysis: when it is attacked (once a day)
            if (Has(s, Gift.NightmareParalysis) && st.paralysisDay != GameCalendar.Day)
            {
                st.paralysisDay = GameCalendar.Day;
                foreach (var v in Villager.All)
                {
                    if (v == null || !v.IsAlive || (v.GroundPoint - s.GroundPoint).sqrMagnitude > 16f) continue;
                    v.Status.Immobilize(CombatRules.Save(v.SaveBonus(SaveKind.Will), DC) ? 10f : 20f);
                }
                Effects.Play(FxKind.DustBig, s.GroundPoint, 2f, new Color(0.55f, 0.5f, 0.65f, 0.7f));
            }
            // Tongue of Mourning: below 20% a scream, then it flees to the flock
            if (Has(s, Gift.TongueOfMourning) && st.tongueDay != GameCalendar.Day && (s.Health - damage) / Mathf.Max(1f, s.MaxHealth) < 0.2f)
            {
                st.tongueDay = GameCalendar.Day;
                foreach (var v in Villager.All)
                {
                    if (v == null || !v.IsAlive || (v.GroundPoint - s.GroundPoint).sqrMagnitude > 36f) continue;
                    if (!v.ImmuneToStatus) v.Status.Stun(CombatRules.Save(v.SaveBonus(SaveKind.Will), DC) ? 1f : 4f);
                    v.AddMood(-3f * v.NegativeMultiplier);
                }
            }
            return damage;
        }

        /// <summary>Glory of Death: it refuses its death once, stays on 1 HP for 15 s (it flees to its flock), then falls.</summary>
        public static bool Lethal(Sheep s)
        {
            var st = Of(s);
            if (Time.time < st.gloryUntil)
            {
                s.SetHealthValue(1f);
                return true;
            }
            if (!Has(s, Gift.GloryOfDeath) || st.gloryUsed) return false;
            st.gloryUsed = true;
            st.gloryUntil = Time.time + 15f;
            s.SetHealthValue(1f);
            GoblinDirector.Delayed(15f, () =>
            {
                if (s != null && s.IsAlive) s.Die(null);
            });
            return true;
        }

        /// <summary>Last Gift: 1.5 s after death the sheep explodes (3d6, Dex save half). No meat then.</summary>
        public static bool Died(Sheep s)
        {
            states.Remove(s);
            if (!Has(s, Gift.LastGift)) return false;
            var at = s.GroundPoint;
            GoblinDirector.Delayed(1.5f, () => Explosions.Blast(at, 1.5f, Dice.Roll(3, 6, 0), DC, 60, 0.3f, null, true));
            return true;
        }

        /// <summary>Sediment of Ages and Dawn's Might change the sheep's health over time.</summary>
        public static void Tick(Sheep s)
        {
            if (s == null || s.Gifts.Count == 0) return;
            var st = Of(s);
            float max = st.baseMax;
            if (Has(s, Gift.SedimentOfAges))
            {
                int tens = Mathf.Max(0, GameCalendar.Day - st.bornDay) / 10;
                max *= 1f + 0.05f * tens;
            }
            if (Has(s, Gift.DawnsMight))
            {
                var phase = GameCalendar.Phase;
                max *= phase == DayPhase.Dawn || DayPhaseTable.IsDaylight(phase) ? 4f : phase == DayPhase.Dusk ? 2f : 1f;
            }
            if (Mathf.Abs(max - s.MaxHealth) > 0.5f) s.SetMaxHealth(max, true);
        }
    }

    public static partial class GiftEffects
    {
        public static float SheepDamageMultiplier(Sheep s) => SheepGifts.DamageMultiplier(s);
        public static int SheepArmorBonus(Sheep s) => SheepGifts.ArmorBonus(s);
        public static float SheepIncoming(Sheep s, HitInfo hit, float damage) => SheepGifts.Incoming(s, hit, damage);
        public static bool SheepLethal(Sheep s) => SheepGifts.Lethal(s);
        public static bool SheepDied(Sheep s) => SheepGifts.Died(s);
    }
}
