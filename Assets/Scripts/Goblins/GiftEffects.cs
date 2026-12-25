using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// What the 32 Gifts do to a goblin (Gifts of the Gods 3.5). Every value is relative to the carrier's own rolled
    /// stats. A Gift never shows itself: no glow, no icon; only its effects and the villagers' reactions.
    /// </summary>
    public static partial class GiftEffects
    {
        static readonly List<ICombatTarget> Around = new List<ICombatTarget>();
        static GoblinSettings S => GoblinSettings.Current;

        static GiftEffects()
        {
            CombatTargets.IsHidden = t => t is Goblin g && InSmoke(g);
        }

        // ------------------------------------------------------------------ birth and bonds

        public static void OnBirth(Goblin g)
        {
            var d = g.GiftData;
            float hp = g.BaseMaxHealth;
            if (g.Has(Gift.BloodyObsession))
            {
                d.obsessionDie = Dice.Range(1, 6);
                hp *= 1.3f;
            }
            if (g.Has(Gift.FourthSeal)) d.sealDice = Dice.Roll(4, 6, 0);
            if (g.Has(Gift.NumbShell)) hp *= 1.5f;
            if (g.Has(Gift.FleshSplinter)) hp *= 1.3f;
            if (g.Has(Gift.CallScream)) d.babies = Dice.Roll(1, 3, 1);
            if (g.Has(Gift.BloodFortress))
            {
                // the damage drops to 5; what was cut goes into its health (x 2d6+4)
                int cut = Mathf.Max(0, g.BaseDamage - 5);
                int mult = Dice.Roll(2, 6, 4);
                d.fortressCut = cut * mult;
                hp += d.fortressCut;
                g.SetBaseDamage(5);
            }
            g.SetBaseMaxHealth(hp);
        }

        /// <summary>United Heart, Ruler's Might and Echo of One Soul bind a carrier to brothers of its group.</summary>
        public static void FormBonds(List<Goblin> group)
        {
            foreach (var g in group)
            {
                if (g == null) continue;
                if (g.Has(Gift.UnitedHeart) && g.GiftData.heartBond.Count == 0) Bond(g, group, g.GiftData.heartBond);
                if (g.Has(Gift.RulersMight) && g.GiftData.rulerBond.Count == 0)
                {
                    Bond(g, group, g.GiftData.rulerBond);
                    // the bond members share the same list
                    foreach (var id in g.GiftData.rulerBond)
                    {
                        var other = Goblin.Find(id);
                        if (other == null || other.GiftData.rulerBond.Count > 0) continue;
                        other.GiftData.rulerBond.Add(g.Id);
                        foreach (var x in g.GiftData.rulerBond) if (x != id) other.GiftData.rulerBond.Add(x);
                    }
                }
                if (g.Has(Gift.EchoOfOneSoul) && string.IsNullOrEmpty(g.GiftData.echoPartner))
                {
                    Goblin partner = null;
                    foreach (var o in group)
                        if (o != null && o != g && string.IsNullOrEmpty(o.GiftData.echoPartner)) { partner = o; break; }
                    if (partner == null) continue;
                    if (!partner.Carried.Contains(Gift.EchoOfOneSoul)) partner.Carried.Add(Gift.EchoOfOneSoul);
                    g.GiftData.echoPartner = partner.Id;
                    g.GiftData.echoRole = 1;
                    partner.GiftData.echoPartner = g.Id;
                    partner.GiftData.echoRole = 2;
                    g.SetBaseMaxHealth(g.BaseMaxHealth * 1.7f);
                    partner.SetBaseMaxHealth(1f);
                }
            }
        }

        static void Bond(Goblin g, List<Goblin> group, List<string> into)
        {
            int n = Dice.Range(1, 3);
            var others = new List<Goblin>();
            foreach (var o in group) if (o != null && o != g) others.Add(o);
            Dice.Shuffle(others);
            for (int i = 0; i < n && i < others.Count; i++) into.Add(others[i].Id);
        }

        static Goblin Strongest(Goblin g)
        {
            var best = g;
            foreach (var id in g.GiftData.rulerBond)
            {
                var o = Goblin.Find(id);
                if (o == null || o.IsDead) continue;
                if (o.Level > best.Level || (o.Level == best.Level && o.BaseMaxHealth > best.BaseMaxHealth)) best = o;
            }
            return best;
        }

        // ------------------------------------------------------------------ stats

        public static int HitBonus(Goblin g)
        {
            int bonus = 0;
            var d = g.GiftData;
            if (Time.time < d.blessingUntil) bonus += 2;
            if (g.GiftData.rulerBond.Count > 0)
            {
                var s = Strongest(g);
                if (s != g && s.Block != null && g.Block != null) bonus += Mathf.Max(0, s.Block.hitBonus + s.K / 2 - (g.Block.hitBonus + g.K / 2));
            }
            return bonus;
        }

        public static float AttackSpeed(Goblin g) => Time.time < g.GiftData.frenzyUntil ? 1.3f : 1f;

        public static float WalkMultiplier(Goblin g)
        {
            var d = g.GiftData;
            float m = 1f;
            if (Time.time < d.frenzyUntil) m *= 1.3f;
            if (d.echoRole == 2) m *= 1.3f;
            if (Time.time < d.smokeUntil) m *= 1.5f;
            return m;
        }

        public static int ArmorClass(Goblin g, int baseArmor)
        {
            if (g.Type == GoblinType.LastJudgement) return LastJudgement.ArmorOf(g, baseArmor);
            return baseArmor;
        }

        public static float SizeMultiplier(Goblin g)
        {
            if (!g.Has(Gift.SedimentOfAges)) return 1f;
            return Mathf.Min(2f, 1f + 0.02f * (g.DaysLived / 10));
        }

        public static bool InSmoke(Goblin g) => g != null && Time.time < g.GiftData.smokeUntil;

        public static bool JudgementShielded(Goblin g) => LastJudgement.Shielded(g);

        /// <summary>Target maximum health from every Gift that changes it (ratio of health kept).</summary>
        static float TargetMaxHealth(Goblin g)
        {
            var d = g.GiftData;
            float hp = g.BaseMaxHealth;
            if (g.GiftData.rulerBond.Count > 0)
            {
                var s = Strongest(g);
                if (s != g) hp = Mathf.Max(hp, s.BaseMaxHealth);
            }
            if (g.Has(Gift.SedimentOfAges)) hp *= 1f + (g.Has(Gift.OldBlood) ? 0.1f : 0.05f) * (g.DaysLived / 10);
            if (g.Has(Gift.DawnsMight)) hp *= DawnMultiplier();
            if (Time.time < d.blessingUntil) hp *= d.blessingMult;
            hp += d.legacyHealth;
            return Mathf.Max(1f, hp);
        }

        static float DawnMultiplier()
        {
            switch (GameCalendar.Phase)
            {
                case DayPhase.Dawn:
                case DayPhase.Day:
                case DayPhase.Noon:
                case DayPhase.Afternoon: return 4f;
                case DayPhase.Dusk: return 2f;
                default: return 1f;
            }
        }

        // ------------------------------------------------------------------ attacking

        /// <summary>Fills in the Gift parts of a goblin's blow (multipliers, statuses, the seal, the executioner).</summary>
        public static void Outgoing(Goblin g, ICombatTarget target, ref HitInfo hit)
        {
            var d = g.GiftData;
            float m = hit.Multiplier <= 0f ? 1f : hit.Multiplier;
            float missing = 1f - g.Health / Mathf.Max(1f, g.MaxHealth);
            if (g.Has(Gift.MightOfTheWound)) m *= 1f + Mathf.Min(0.45f, 0.05f * Mathf.Floor(missing * 10f));
            if (g.Has(Gift.LawOfMight) && target is IHealthDisplay h && h.MaximumHealth > 0f)
            {
                float diff = g.Health - h.CurrentHealth;
                if (diff > 0f) m *= 1f + Mathf.Min(0.5f, 0.1f * Mathf.Floor(diff / Mathf.Max(1f, h.CurrentHealth) * 10f));
            }
            if (g.Has(Gift.WrathOfLoneliness) && (Alone(g) || TargetAlone(target)))
            {
                m *= 1.75f;
                hit.HitBonus += 2;
            }
            if (g.Has(Gift.FrenzyOfTheCrowd)) m *= 1f + Mathf.Min(0.4f, 0.05f * FriendsWithin(g, 4f));
            if (Time.time < d.frenzyUntil) m *= 1.3f;
            if (g.Has(Gift.DawnsMight)) m *= DawnMultiplier();
            if (Time.time < d.blessingUntil) m *= d.blessingMult;
            if (Time.time < d.gloryUntil) m *= 1.5f;
            if (g.Has(Gift.SedimentOfAges)) m *= 1f + (g.Has(Gift.OldBlood) ? 0.06f : 0.03f) * (g.DaysLived / 10);
            hit.Damage += Mathf.RoundToInt(d.legacyDamage);
            if (g.GiftData.rulerBond.Count > 0)
            {
                var s = Strongest(g);
                if (s != g) hit.Damage = Mathf.Max(hit.Damage, s.BaseDamage);
            }
            // Bloody Obsession: every blow on the same target hits harder (4 stacks)
            if (g.Has(Gift.BloodyObsession))
            {
                if (ReferenceEquals(d.obsessionTarget, target)) d.obsessionStacks = Mathf.Min(4, d.obsessionStacks + 1);
                else
                {
                    d.obsessionTarget = target;
                    d.obsessionStacks = 0;
                }
                hit.Damage += d.obsessionStacks * d.obsessionDie;
            }
            // Fourth Seal: three light touches, the fourth a heavy seal
            if (g.Has(Gift.FourthSeal))
            {
                d.sealCount++;
                if (d.sealCount % 4 != 0)
                {
                    hit.Damage = 1;
                    hit.DicePart = 0;
                    m = 1f;
                }
                else
                {
                    hit.CritFrom = 2;
                    hit.Damage += d.sealDice;
                }
            }
            // Executioner's Grace: once in its life, near death, the next blow leaves the target one breath
            if (d.executionerArmed && !d.executionerUsed && g.Has(Gift.ExecutionersGrace))
            {
                d.executionerUsed = true;
                hit.AutoHit = true;
                hit.SetToOne = true;
                hit.IgnoreReductions = true;
            }
            if (g.Has(Gift.AshShackle))
            {
                hit.Burn = true;
                hit.SlowSeconds = 6f;
                var st = target is Component c ? c.GetComponent<StatusEffects>() : null;
                hit.SlowMultiplier = st != null && st.IsBurning ? 0.5f : 0.6f;
            }
            if (g.Has(Gift.HeavyTime))
            {
                float slow = 0.3f;
                if (target is ICombatant combatant && CombatRules.Save(combatant.SaveBonus(SaveKind.Will), g.GiftDC)) slow = 0.6f;
                if (hit.SlowSeconds <= 0f || slow < hit.SlowMultiplier)
                {
                    hit.SlowMultiplier = slow;
                    hit.SlowSeconds = Mathf.Max(hit.SlowSeconds, 3f);
                }
            }
            hit.Multiplier = m;
        }

        /// <summary>After a blow landed: Curse of Hunger, Flesh Cleaver, Ash Shackle fires.</summary>
        public static void AfterHit(Goblin g, ICombatTarget target, int dealt)
        {
            if (g == null || dealt <= 0) return;
            if (g.Has(Gift.CurseOfHunger) && target.TargetKind != TargetKind.Building && target.TargetKind != TargetKind.Object) g.Heal(dealt * 0.5f);
            if (g.Has(Gift.FleshCleaver) && target is Villager v && !v.ImmuneToStatus) v.AddDefensePenalty(2, 20, 10f);
            if (g.Has(Gift.AshShackle) && target is WorldObject wo && Dice.Chance(0.15f)) FireSystem.Ignite(wo, false);
        }

        static bool Alone(Goblin g) => FriendsWithin(g, 6f) == 0;

        static bool TargetAlone(ICombatTarget target)
        {
            if (!(target is Villager v)) return false;
            foreach (var o in Villager.All)
                if (o != null && o != v && o.IsAlive && (o.GroundPoint - v.GroundPoint).sqrMagnitude <= 36f) return false;
            return true;
        }

        public static int FriendsWithin(Goblin g, float radius)
        {
            int n = 0;
            float r2 = radius * radius;
            foreach (var o in Goblin.All)
                if (o != null && o != g && !o.IsDead && (o.GroundPoint - g.GroundPoint).sqrMagnitude <= r2) n++;
            return n;
        }

        // ------------------------------------------------------------------ being hit

        /// <summary>Blows that do nothing: the Last Judgement's shield, the Seeing Shield against melee from the front.</summary>
        public static bool Immune(Goblin g, HitInfo hit)
        {
            if (g.Type == GoblinType.LastJudgement && LastJudgement.Shielded(g))
            {
                LastJudgement.ShowImmune(g);
                return true;
            }
            if (g.Has(Gift.SeeingShield) && !hit.Ranged && hit.Save == SaveKind.None && hit.Attacker != null)
            {
                // it turns towards a melee attacker and parries
                g.Face((Vector2)hit.Attacker.transform.position - g.GroundPoint);
                CombatRules.Miss(g, hit);
                return true;
            }
            return false;
        }

        public static float Incoming(Goblin g, HitInfo hit, float damage)
        {
            var d = g.GiftData;
            if (g.Has(Gift.NumbShell))
            {
                if (!g.InFight || d.numbHits < 0) d.numbHits = 0;
                if (d.numbHits < 3)
                {
                    d.numbHits++;
                    damage = Mathf.Min(damage, 5f);
                }
            }
            if (g.Has(Gift.ArmorOfAgony))
            {
                float share = g.Health / Mathf.Max(1f, g.MaxHealth);
                float m = share > 0.75f ? 1f : share > 0.5f ? 0.6f : share > 0.25f ? 0.35f : 0.2f;
                damage = Mathf.Max(1f, damage * m);
            }
            if (g.Has(Gift.LawOfMight) && hit.Attacker != null && hit.Attacker.Villager != null)
            {
                var v = hit.Attacker.Villager;
                float diff = (g.Health - v.Needs.Health.current) / Mathf.Max(1f, v.Needs.Health.current);
                if (diff > 0f) damage *= 1f - Mathf.Min(0.25f, 0.05f * Mathf.Floor(diff * 10f));
                else damage *= 1f + Mathf.Min(0.25f, 0.05f * Mathf.Floor(-diff * 10f));
            }
            // United Heart: half of the blow is shared by the bonded brothers (within 15 cells)
            if (g.Has(Gift.UnitedHeart) && d.heartBond.Count > 0)
            {
                var near = new List<Goblin>();
                foreach (var id in d.heartBond.ToArray())
                {
                    var o = Goblin.Find(id);
                    if (o != null && !o.IsDead && (o.GroundPoint - g.GroundPoint).sqrMagnitude <= 225f) near.Add(o);
                }
                if (near.Count > 0)
                {
                    float share = damage * 0.5f / near.Count;
                    foreach (var o in near) o.TakeShared(share);
                    damage *= 0.5f;
                }
            }
            // Flesh Splinter: a fifth of the blow to everyone within 2 cells (the melee attacker takes two fifths)
            if (g.Has(Gift.FleshSplinter) && damage > 0f)
            {
                var attackerV = hit.Attacker != null ? hit.Attacker.Villager : null;
                foreach (var v in Villager.All.ToArray())
                {
                    if (v == null || !v.IsAlive || (v.GroundPoint - g.GroundPoint).sqrMagnitude > 4f) continue;
                    float part = v == attackerV && !hit.Ranged ? 0.4f : 0.2f;
                    v.ApplyDamage(Mathf.Max(1, Mathf.RoundToInt(damage * part)), null);
                }
            }
            return damage;
        }

        /// <summary>Threshold Gifts after a blow (once a day each, unless said otherwise).</summary>
        public static void AfterDamaged(Goblin g, HitInfo hit, float taken)
        {
            if (g.IsDead || g.Health <= 0f) return;
            var d = g.GiftData;
            int today = GameCalendar.Day;
            float share = g.Health / Mathf.Max(1f, g.MaxHealth);
            if (g.Has(Gift.LastStruggle) && share < 0.25f && d.lastStruggleDay != today)
            {
                d.lastStruggleDay = today;
                g.Heal(Mathf.Min(g.MaxHealth, d.fightDamage * 0.5f));
                BodyLanguage.Play(g, BodyCue.Celebrate, 0.8f, true);
            }
            if (g.Has(Gift.TongueOfMourning) && share < 0.2f && d.tongueDay != today)
            {
                d.tongueDay = today;
                Scream(g, 6f, g.GiftDC, true);
                g.Brain?.Flee(10f, 1.3f);
            }
            if (g.Has(Gift.CrimsonFrenzy) && share < 0.5f && d.frenzyDay != today)
            {
                d.frenzyDay = today;
                d.frenzyUntil = Time.time + 20f;
            }
            if (g.Has(Gift.CallScream) && share < 0.5f && d.callDay != today)
            {
                d.callDay = today;
                Scream(g, 0f, 0, false);
                g.Brain?.Root(2f);
                GoblinDirector.CallBabies(g, Mathf.Max(1, d.babies));
            }
            if (g.Has(Gift.SmokeCover) && share < 0.25f && d.smokeDay != today)
            {
                d.smokeDay = today;
                d.smokeUntil = Time.time + 6f;
                for (int i = 0; i < 14; i++)
                    Effects.Puff(g.GroundPoint + Random.insideUnitCircle * 6f, new Color(0.35f, 0.35f, 0.38f, 0.85f), 1.5f, 3.5f, 6f, Random.insideUnitCircle * 0.2f);
                g.Brain?.Flee(6f, 1f);
            }
            if (g.Has(Gift.ExecutionersGrace) && share < 0.1f && !d.executionerUsed) d.executionerArmed = true;
        }

        /// <summary>A scream: villagers around make a Will save (fail: 4 s stunned, success: 1 s) and lose a little mood.</summary>
        public static void Scream(Goblin g, float radius, int dc, bool stun)
        {
            var at = g.GroundPoint;
            SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, "KRR-GRUK!!", BubbleStyle.Goblin);
            if (radius <= 0f) return;
            foreach (var v in Villager.All.ToArray())
            {
                if (v == null || !v.IsAlive || (v.GroundPoint - at).sqrMagnitude > radius * radius) continue;
                if (stun && !v.ImmuneToStatus)
                {
                    bool saved = CombatRules.Save(v.SaveBonus(SaveKind.Will), dc);
                    v.Status.Stun(saved ? 1f : 4f);
                }
                v.AddMood(-3f * v.NegativeMultiplier);
                BodyLanguage.Play(v, BodyCue.CoverEars, 1.5f, true);
            }
        }

        /// <summary>Lethal blows that do not kill: Echo of One Soul, Glory of Death, Breeding Nightmare.</summary>
        public static bool OnLethal(Goblin g, HitInfo hit, int dealt)
        {
            var d = g.GiftData;
            if (d.echoRole == 1)
            {
                var hidden = Goblin.Find(d.echoPartner);
                if (hidden != null && !hidden.IsDead)
                {
                    g.SetHealth(1f);
                    hidden.Brain?.Root(1f);
                    return true;
                }
            }
            if (Time.time < d.gloryUntil)
            {
                g.SetHealth(1f);
                return true;
            }
            if (g.Has(Gift.GloryOfDeath) && !d.gloryUsed)
            {
                d.gloryUsed = true;
                d.gloryUntil = Time.time + 15f;
                g.SetHealth(1f);
                BodyLanguage.Play(g, BodyCue.Celebrate, 1f, true);
                return true;
            }
            if (g.Has(Gift.BreedingNightmare) && d.splitStage < 3)
            {
                // a blow bigger than all the health it had kills it whole
                float before = g.Health + dealt;
                if (dealt > before + 0.5f && before > 0f && hit.Damage > before) return false;
                Breed(g);
                return true;
            }
            return false;
        }

        static void Breed(Goblin g)
        {
            int stage = g.GiftData.splitStage + 1;
            float[] hp = { 1f, 0.5f, 0.25f, 0.125f };
            float[] size = { 1f, 0.85f, 0.7f, 0.55f };
            float[] dmg = { 1f, 0.75f, 0.5f, 0.35f };
            for (int i = 0; i < 2; i++)
            {
                var save = g.Capture();
                save.id = System.Guid.NewGuid().ToString("N");
                save.x += i == 0 ? -0.4f : 0.4f;
                var copy = Goblin.Restore(save);
                if (copy == null) continue;
                copy.GiftData = JsonUtility.FromJson<GiftState>(JsonUtility.ToJson(g.GiftData));
                copy.GiftData.splitStage = stage;
                copy.SetBaseMaxHealth(Mathf.Max(1f, g.BaseMaxHealth / hp[stage - 1] * hp[stage]));
                copy.SetMaxHealth(copy.BaseMaxHealth, false);
                copy.SetHealth(copy.MaxHealth);
                copy.SetBaseDamage(Mathf.Max(1, Mathf.RoundToInt(g.BaseDamage / dmg[stage - 1] * dmg[stage])));
                copy.SetSize(g.Size / size[stage - 1] * size[stage]);
                // the last copies do not split again
                if (stage >= 3) copy.Carried.Remove(Gift.BreedingNightmare);
            }
            Effects.Play(FxKind.Dust, g.GroundPoint, 1f, new Color(0.5f, 0.6f, 0.4f, 0.9f));
            g.Despawn();
        }

        /// <summary>One-shot Gifts at death: Last Gift explodes, Legacy of the Dead feeds its carriers.</summary>
        public static void OnDeath(Goblin g, Component killer)
        {
            var d = g.GiftData;
            if (g.Has(Gift.LastGift))
            {
                // read now: the body may be gone when the blast comes
                Vector2 at = g.GroundPoint;
                int level = g.Level, blast = g.Type == GoblinType.TNT ? g.BaseDamage : 0;
                GoblinDirector.Delayed(1.5f, () => LastGiftBlast(at, level, blast));
            }
            // Legacy of the Dead: carriers within 2 cells (a 4x4 area) take half its health and a quarter of its damage
            foreach (var o in Goblin.All)
            {
                if (o == null || o == g || o.IsDead || !o.Has(Gift.LegacyOfTheDead)) continue;
                if (ReferenceEquals(killer, o)) continue;
                if (Mathf.Abs(o.GroundPoint.x - g.GroundPoint.x) > 2f || Mathf.Abs(o.GroundPoint.y - g.GroundPoint.y) > 2f) continue;
                o.GiftData.legacyHealth += g.MaxHealth * 0.5f;
                o.GiftData.legacyDamage += g.BaseDamage * 0.25f;
                o.Heal(g.MaxHealth * 0.5f);
            }
        }

        static void LastGiftBlast(Vector2 at, int level, int extra)
        {
            int dmg = Dice.Roll(4, 6, 2 * Mathf.Max(0, level - 1)) + extra;
            Explosions.Blast(at, 1.5f, dmg, 12 + Mathf.Max(0, level - 1) / 2, 60, 0.3f, null, true);
            // chain: other Last Gift carriers in the blast go off too
        }

        // ------------------------------------------------------------------ every frame

        public static void Tick(Goblin g, float dt)
        {
            var d = g.GiftData;
            // maximum health from the Gifts (Dawn's Might, Sediment, Blessing, Legacy, Ruler's Might)
            float target = TargetMaxHealth(g);
            if (Mathf.Abs(target - g.MaxHealth) > 0.5f) g.SetMaxHealth(target, true);
            if (g.Has(Gift.SedimentOfAges)) g.RefreshScale();
            if (!g.InFight) d.numbHits = 0;
            if (!g.InFight) d.fightDamage = 0f;
            // Glory of Death ends: it falls
            if (d.gloryUsed && d.gloryUntil > 0f && Time.time >= d.gloryUntil && g.Health <= 1f)
            {
                d.gloryUntil = 0f;
                g.Die(null);
                return;
            }
            // Echo of One Soul: the attacker heals 3% a second
            if (d.echoRole == 1 && g.Health < g.MaxHealth) g.Heal(g.MaxHealth * 0.03f * dt);
            if (g.Has(Gift.NightmareParalysis)) Paralysis(g);
            if (g.Has(Gift.BlessingOfTheDie)) Blessing(g);
        }

        static bool PlayerUnitWithin(Vector2 p, float radius)
        {
            foreach (var v in Villager.All.ToArray())
                if (v != null && v.IsAlive && (v.GroundPoint - p).sqrMagnitude <= radius * radius) return true;
            return false;
        }

        /// <summary>Nightmare Paralysis: 3 s wind-up, then every creature within 4 cells is held (Will save halves).</summary>
        static void Paralysis(Goblin g)
        {
            var d = g.GiftData;
            int today = GameCalendar.Day;
            if (d.paralysisAt < 0f)
            {
                if (d.paralysisDay == today || !g.InFight || !PlayerUnitWithin(g.GroundPoint, 4f)) return;
                d.paralysisDay = today;
                d.paralysisAt = Time.time + 3f;
                g.Brain?.Root(3f);
                return;
            }
            if (Time.time < d.paralysisAt) return;
            d.paralysisAt = -1f;
            foreach (var v in Villager.All.ToArray())
            {
                if (v == null || !v.IsAlive || (v.GroundPoint - g.GroundPoint).sqrMagnitude > 16f) continue;
                bool saved = CombatRules.Save(v.SaveBonus(SaveKind.Will), g.GiftDC);
                v.Status.Immobilize(saved ? 10f : 20f);
            }
            foreach (var o in Goblin.All)
            {
                if (o == null || o == g || o.IsDead || (o.GroundPoint - g.GroundPoint).sqrMagnitude > 16f) continue;
                bool saved = CombatRules.Save(o.SaveValue, g.GiftDC);
                o.Status?.Immobilize(saved ? 7.5f : 15f);
            }
            Effects.Play(FxKind.DustBig, g.GroundPoint, 2.2f, new Color(0.55f, 0.5f, 0.65f, 0.7f));
        }

        /// <summary>Blessing of the Die: 1d4 brothers, 2d2: x1.5 / x2 / x3 for 30 s, hit +2.</summary>
        static void Blessing(Goblin g)
        {
            var d = g.GiftData;
            int today = GameCalendar.Day;
            if (d.blessingDay == today || !g.InFight || !PlayerUnitWithin(g.GroundPoint, 8f)) return;
            d.blessingDay = today;
            int count = Dice.Range(1, 4);
            int roll = Dice.Roll(2, 2, 0);
            float mult = roll <= 2 ? 1.5f : roll == 3 ? 2f : 3f;
            var friends = new List<Goblin>();
            foreach (var o in Goblin.All)
                if (o != null && o != g && !o.IsDead && (o.GroundPoint - g.GroundPoint).sqrMagnitude <= 36f) friends.Add(o);
            Dice.Shuffle(friends);
            int blessed = 0;
            for (int i = 0; i < friends.Count && blessed < count; i++, blessed++)
            {
                friends[i].GiftData.blessingMult = mult;
                friends[i].GiftData.blessingUntil = Time.time + 30f;
            }
            if (blessed < count)
            {
                d.blessingMult = mult;
                d.blessingUntil = Time.time + 30f;
            }
            SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, roll <= 2 ? "Hrm!" : roll == 3 ? "Brak!" : "Brak-brak!", BubbleStyle.Goblin);
        }
    }
}
