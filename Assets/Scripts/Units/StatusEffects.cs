using System.Collections.Generic;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Units
{
    public interface IStatusHost
    {
        void TakeStatusDamage(int amount);
        bool ImmuneToStatus { get; }
        float StatusIconHeight { get; }
    }

    /// <summary>
    /// Status effects (Çekirdek Kurallar 3.6) with their existing-effect / body-language feedback and no new icons:
    /// stun (1.5 s, stars, the body staggers), bleed (6 HP an hour for 5 hours, the red hit tint repeats), armor break
    /// (-1 Defense per hit up to -10 for an hour, the sprite is paler), burn (6 s x 2 HP, the fire effect), slow
    /// (slower animation and steps), immobile (can still hit what is in reach), sleep (the Lullaby; damage wakes),
    /// blind (attacks at disadvantage). Unshakable (Defense 20) is immune to all; Purification (Healing 15) cleans all.
    /// </summary>
    [DisallowMultipleComponent]
    public class StatusEffects : MonoBehaviour
    {
        float stunUntil;
        int bleedLeft;
        int bleedPerHour;
        float nextBleedAt;
        int armorBroken;
        float armorBackAt;
        float burnUntil;
        float nextBurnTick;
        int burnPerSecond = 2;
        float slowUntil;
        float slowMultiplier = 1f;
        float immobileUntil;
        float sleepUntil;
        float blindUntil;
        float flashUntil;
        Sprite flashSprite;
        Color flashColor;
        IStatusHost host;
        SpriteRenderer burnFx;
        readonly List<SpriteRenderer> icons = new List<SpriteRenderer>();

        public bool IsStunned => Time.time < stunUntil;
        public bool IsBleeding => bleedLeft > 0;
        public int ArmorBroken => armorBroken;
        public bool IsBurning => Time.time < burnUntil;
        public bool IsImmobile => Time.time < immobileUntil;
        public bool IsAsleep => Time.time < sleepUntil;
        public bool IsBlind => Time.time < blindUntil;
        /// <summary>Walk and attack multiplier of the strongest active slow (1 = none).</summary>
        public float SlowMultiplier => Time.time < slowUntil ? slowMultiplier : 1f;
        public bool Any => IsStunned || IsBleeding || armorBroken > 0 || IsBurning || SlowMultiplier < 1f || IsImmobile || IsAsleep || IsBlind;
        /// <summary>Cannot act: stunned or asleep.</summary>
        public bool Disabled => IsStunned || IsAsleep;
        /// <summary>Attackers have advantage (immobile, sleeping, stunned).</summary>
        public bool Helpless => IsStunned || IsAsleep || IsImmobile;

        public static StatusEffects Of(Component c)
        {
            if (c == null) return null;
            var s = c.GetComponent<StatusEffects>();
            return s != null ? s : c.gameObject.AddComponent<StatusEffects>();
        }

        void Awake() => host = GetComponent<IStatusHost>();

        bool Immune => host != null && host.ImmuneToStatus;

        public bool Stun(float seconds, bool ignoreImmunity = false)
        {
            if ((Immune && !ignoreImmunity) || seconds <= 0f || IsStunned) return false;
            stunUntil = Time.time + seconds;
            var unit = GetComponent<Unit>();
            if (unit != null) unit.Stop();
            BodyLanguage.Play(this, BodyCue.Stagger, seconds, true);
            return true;
        }

        public bool Bleed(int perHour, int hours)
        {
            if (Immune || perHour <= 0 || hours <= 0) return false;
            // A new wound starts the bleeding again (refresh, no stacking)
            bleedPerHour = perHour;
            bleedLeft = perHour * hours;
            nextBleedAt = GameClock.Now + 1f;
            Flash(ProceduralSprites.Drop, new Color(0.85f, 0.1f, 0.1f));
            return true;
        }

        public bool BreakArmor(int points, int maxPoints, float hours)
        {
            if (Immune || points <= 0) return false;
            armorBroken = Mathf.Min(maxPoints, armorBroken + points);
            armorBackAt = GameClock.Now + Mathf.Max(0.01f, hours);
            Flash(ProceduralSprites.CrackedShield, new Color(0.7f, 0.8f, 1f));
            return true;
        }

        /// <summary>Burn: 2 HP a second for 6 seconds (refreshes).</summary>
        public bool Burn(float seconds = 6f, int perSecond = 2, bool ignoreImmunity = false)
        {
            if ((Immune && !ignoreImmunity) || seconds <= 0f) return false;
            burnUntil = Mathf.Max(burnUntil, Time.time + seconds);
            burnPerSecond = Mathf.Max(burnPerSecond, perSecond);
            nextBurnTick = Time.time + 1f;
            return true;
        }

        public void Extinguish() => burnUntil = 0f;

        /// <summary>Slows walking and attacking (the strongest slow wins; refreshes, never stacks).</summary>
        public bool Slow(float multiplier, float seconds, bool ignoreImmunity = false)
        {
            if ((Immune && !ignoreImmunity) || seconds <= 0f) return false;
            if (Time.time < slowUntil && multiplier > slowMultiplier) return false;
            slowMultiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
            slowUntil = Time.time + seconds;
            return true;
        }

        public bool Immobilize(float seconds, bool ignoreImmunity = false)
        {
            if ((Immune && !ignoreImmunity) || seconds <= 0f) return false;
            immobileUntil = Mathf.Max(immobileUntil, Time.time + seconds);
            var unit = GetComponent<Unit>();
            if (unit != null) unit.Stop();
            return true;
        }

        /// <summary>Sleep (Lullaby): damage wakes. Not an immunity matter for the Unshakable.</summary>
        public bool Sleep(float seconds)
        {
            if (seconds <= 0f) return false;
            sleepUntil = Mathf.Max(sleepUntil, Time.time + seconds);
            var unit = GetComponent<Unit>();
            if (unit != null) unit.Stop();
            return true;
        }

        public void Wake() => sleepUntil = 0f;

        public bool Blind(float seconds)
        {
            if (seconds <= 0f) return false;
            blindUntil = Mathf.Max(blindUntil, Time.time + seconds);
            return true;
        }

        /// <summary>Purification: cleans every status effect with a short light.</summary>
        public void ClearAll()
        {
            stunUntil = 0f;
            bleedLeft = 0;
            armorBroken = 0;
            burnUntil = 0f;
            slowUntil = 0f;
            immobileUntil = 0f;
            blindUntil = 0f;
            TintController.Clear(this, TintKey.Pale);
            TintController.Clear(this, TintKey.BleedPulse);
        }

        void Flash(Sprite sprite, Color color)
        {
            flashSprite = sprite;
            flashColor = color;
            flashUntil = Time.time + 0.9f;
        }

        void Update()
        {
            if (Immune && (IsStunned || IsBleeding || armorBroken > 0 || IsBurning || IsImmobile || SlowMultiplier < 1f))
            {
                stunUntil = 0f;
                bleedLeft = 0;
                armorBroken = 0;
                burnUntil = 0f;
                immobileUntil = 0f;
                slowUntil = 0f;
            }
            float now = GameClock.Now;
            if (bleedLeft > 0 && now >= nextBleedAt)
            {
                nextBleedAt = now + 1f;
                int amount = Mathf.Min(bleedPerHour, bleedLeft);
                bleedLeft -= amount;
                host?.TakeStatusDamage(amount);
                TintController.Set(this, TintKey.BleedPulse, new Color(0.9f, 0.1f, 0.1f), 300, 0.3f, 0.35f);
            }
            if (armorBroken > 0 && now >= armorBackAt) armorBroken = 0;
            if (armorBroken > 0) TintController.Set(this, TintKey.Pale, Color.white, 20, 0.2f);
            else TintController.Clear(this, TintKey.Pale);
            if (IsBurning && Time.time >= nextBurnTick)
            {
                nextBurnTick = Time.time + 1f;
                host?.TakeStatusDamage(burnPerSecond);
            }
            UpdateBurnFx();
            UpdateIcons();
        }

        void UpdateBurnFx()
        {
            bool burning = IsBurning;
            if (burning && burnFx == null)
                burnFx = Effects.Loop(transform, FxKind.FireSmall, new Vector2(0f, 0.3f), 0.6f, null, 2);
            if (!burning && burnFx != null)
            {
                Destroy(burnFx.gameObject);
                burnFx = null;
            }
        }

        void UpdateIcons()
        {
            int shown = 0;
            float height = host != null ? host.StatusIconHeight : 1.3f;
            var unit = GetComponent<Unit>();
            bool visible = unit == null || !unit.IsHidden;
            if (visible && IsStunned)
            {
                // Three stars circling above the head (the existing stun effect)
                for (int i = 0; i < 3; i++)
                {
                    float a = Time.time * 4f + i * Mathf.PI * 2f / 3f;
                    Icon(shown++, ProceduralSprites.Star, new Color(1f, 0.9f, 0.3f), new Vector2(Mathf.Cos(a) * 0.25f, height + Mathf.Sin(a) * 0.08f), 0.35f, 1f);
                }
            }
            // The first visible sign of a milestone's status effect: a short flash over the target
            if (visible && Time.time < flashUntil && flashSprite != null)
            {
                float alpha = Mathf.Clamp01((flashUntil - Time.time) / 0.4f);
                Icon(shown++, flashSprite, flashColor, new Vector2(0f, height + 0.25f), 0.4f, alpha);
            }
            for (int i = shown; i < icons.Count; i++) icons[i].enabled = false;
        }

        void Icon(int index, Sprite sprite, Color color, Vector2 local, float scale, float alpha)
        {
            while (icons.Count <= index)
            {
                var go = new GameObject("Status Mark");
                go.transform.SetParent(transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sortingOrder = short.MaxValue - 15;
                icons.Add(r);
            }
            var icon = icons[index];
            icon.enabled = true;
            icon.sprite = sprite;
            color.a *= alpha;
            icon.color = color;
            icon.transform.localPosition = local;
            icon.transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
