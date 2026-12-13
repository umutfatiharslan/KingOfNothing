using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Climate;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public partial class Villager
    {
        float lastBubbleTime = -999f;
        float nextIdleCue;
        float nextBreath;
        Warmth lastWarmth = Warmth.Open;
        bool wasShivering, wasFreezing, wasSweltering;

        /// <summary>Ozan is playing his small harp (set by the Ozan component).</summary>
        public bool OzanPlaying { get; set; }

        void AwakeFeedback()
        {
        }

        /// <summary>In combat right now (villagers never use bubbles while fighting).</summary>
        public bool InCombat => memory.inFight && Time.time - memory.lastCombatTime < 10f;

        /// <summary>
        /// A speech bubble with a symbol or an item (never words), on a chance: at most one per villager every 30
        /// seconds, never in combat, at most five on screen (Köylüler 3.8).
        /// </summary>
        public bool Say(string placeholderId, float chance, bool force = false, Sprite itemSprite = null) =>
            Say(Faces.FromSymbol(placeholderId), chance, force);

        /// <summary>A speech bubble with one short face of the feeling (Faces.cs holds the table).</summary>
        public bool Say(Feel feel, float chance, bool force = false)
        {
            if (dead || unit == null || unit.IsHidden) return false;
            if (InCombat) return false;
            if (!force && Time.time - lastBubbleTime < C.bubbleCooldown) return false;
            if (!force && !Dice.Chance(chance)) return false;
            if (SpeechBubble.ActiveCount >= SpeechBubble.MaxOnScreen) return false;
            var b = SpeechBubble.ShowFace(transform, 1.45f, Faces.Pick(feel));
            if (b == null) return false;
            lastBubbleTime = Time.time;
            return true;
        }

        float nextMoodBubble;

        /// <summary>Lasting states now and then show on the face (asleep, hurt, hungry, sad, happy, tired).</summary>
        void LastingStateBubble()
        {
            if (Time.time < nextMoodBubble) return;
            nextMoodBubble = Time.time + C.moodBubbleInterval * UnityEngine.Random.Range(0.8f, 1.3f);
            float chance = C.moodBubbleChance;
            if (Brain != null && Brain.IsSleeping) Say(Feel.Sleepy, chance * 1.25f);
            else if (needs.Health.Normalized < 0.25f) Say(Feel.Pain, chance);
            else if (needs.Satiety.current <= 0.01f) Say(Feel.Hungry, chance);
            else if (MoodBand <= MoodBand.Low) Say(Feel.Sad, chance);
            else if (Brain != null && Brain.Activity == Activity.Working && GameCalendar.IsNight) Say(Feel.Tired, chance * 0.6f);
            else if (OzanPlaying) Say(Feel.Music, chance);
            else if (MoodBand == MoodBand.High) Say(Feel.Happy, chance * 0.5f);
        }

        void OnJournalWritten()
        {
            // When the journal is written the bubble shows only a pen (sometimes)
            Say(PH.SymPen, C.penBubbleChance);
        }

        /// <summary>Lasting looks of the body's state: posture, one tint, idle signs, breath vapour.</summary>
        void UpdateFeedbackStates()
        {
            var w = W;
            var body = BodyLanguage.Of(this);
            // Posture (one at a time)
            BodyPosture posture = BodyPosture.Normal;
            var band = MoodBand;
            if (IsCaptive) posture = memory.captiveKind == 1 ? BodyPosture.Sitting : BodyPosture.Sway;
            else if (climate.cold >= w.freezingAt) posture = BodyPosture.HeavySteps;
            else if (climate.heatStroke) posture = BodyPosture.Dragging;
            else if (needs.Health.Normalized < 0.25f) posture = BodyPosture.Limp;
            else if (band == MoodBand.Collapse && Brain != null && Brain.Activity == Activity.Recreation) posture = BodyPosture.Sitting;
            else if (band <= MoodBand.Critical) posture = BodyPosture.HeadDown;
            else if (band == MoodBand.Low) posture = BodyPosture.HeavySteps;
            else if (band == MoodBand.High) posture = BodyPosture.Upright;
            body.SetPosture(posture);
            RefreshStateTints();
            LastingStateBubble();

            // Threshold crossings of the weather bar
            bool shivering = climate.cold >= w.shiveringAt;
            bool freezing = climate.cold >= w.freezingAt;
            bool sweltering = climate.heat >= w.swelteringAt;
            if (freezing && !wasFreezing)
            {
                AddJournal(JournalLines.Freezing);
                Say(PH.SymSnow, 0.3f);
            }
            else if (shivering && !wasShivering) Say(PH.SymSnow, 0.3f);
            if (sweltering && !wasSweltering) Say(PH.SymSun, 0.3f);
            wasShivering = shivering;
            wasFreezing = freezing;
            wasSweltering = sweltering;

            // Entering a fire's light ring at night: a pause and rubbing hands
            if (warmth == Warmth.NextToHeat && lastWarmth == Warmth.Open && GameCalendar.IsNight) body.Play(BodyCue.RubHands);
            lastWarmth = warmth;

            // Frequent short idle signs
            if (Time.time >= nextIdleCue && !body.Busy)
            {
                nextIdleCue = Time.time + Random.Range(4f, 9f);
                if (shivering && outdoors) body.Play(BodyCue.Shiver);
                else if (sweltering && outdoors) body.Play(Random.value < 0.7f ? BodyCue.WipeForehead : BodyCue.LookAround);
                else if (needs.Satiety.current <= 0f) body.Play(BodyCue.HandOnBelly);
                else if (GameCalendar.IsNight && !Brain.IsSleeping && GameCalendar.NightDepth > 0.6f && Random.value < 0.3f) body.Play(BodyCue.Crouch, 1.5f);
            }
            // Breath vapour in the cold
            if (GameCalendar.IsWinterLike && outdoors && Time.time >= nextBreath && unit != null && !unit.IsHidden)
            {
                nextBreath = Time.time + Random.Range(1.6f, 2.6f);
                var body2 = unit.Body;
                Effects.Breath((Vector2)transform.position + new Vector2(0f, 0.95f * identity.height), body2 != null && body2.flipX);
            }
        }

        /// <summary>One body tint at a time (the body state wins: frozen over wet); slaves are darker.</summary>
        public void RefreshStateTints()
        {
            var w = W;
            if (climate.cold >= w.freezingAt)
            {
                var c = climate.cold >= w.iceColdAt ? TintController.FrozenColor * 0.8f : TintController.FrozenColor;
                TintController.Set(this, TintKey.Frozen, c, 100);
            }
            else TintController.Clear(this, TintKey.Frozen);
            if (climate.heatStroke) TintController.Set(this, TintKey.HeatStroke, TintController.HeatStrokeColor, 90);
            else TintController.Clear(this, TintKey.HeatStroke);
            if (climate.IsWet) TintController.Set(this, TintKey.Wet, Color.black, 50, 0.15f);
            else TintController.Clear(this, TintKey.Wet);
            if (IsSlave) TintController.Set(this, TintKey.Slave, Color.black, 40, 0.2f);
            else TintController.Clear(this, TintKey.Slave);
            if (GameClock.Now < memory.essenceUntil && memory.essenceKind >= 0 && GameCalendar.IsNight)
                TintController.Set(this, TintKey.Nectar, NectarColor((NectarKind)memory.essenceKind), 15, 0.25f);
            else TintController.Clear(this, TintKey.Nectar);
            var tint = TintController.Of(this);
            // Base palettes: the Wound of Transformation greenish, mercenaries steel grey, stray warriors pale brown
            tint.BaseColor = wound ? new Color(0.8f, 1f, 0.75f)
                : origin == VillagerOrigin.Mercenary ? new Color(0.74f, 0.76f, 0.8f)
                : origin == VillagerOrigin.StrayWarrior ? new Color(0.86f, 0.76f, 0.62f)
                : Color.white;
        }

        public static Color NectarColor(NectarKind kind)
        {
            switch (kind)
            {
                case NectarKind.Work: return new Color(0.886f, 0.639f, 0.231f);
                case NectarKind.Step: return new Color(0.482f, 0.776f, 0.494f);
                case NectarKind.Defense: return new Color(0.561f, 0.702f, 0.851f);
                case NectarKind.Attack: return new Color(0.851f, 0.325f, 0.31f);
                default: return new Color(0.608f, 0.498f, 0.82f);
            }
        }
    }
}
