using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public partial class Villager
    {
        float lastBubbleTime = -999f;
        float nextIdleCue;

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
            else if (Brain != null && Brain.Activity == Activity.Working && memory.sleepDay == GameCalendar.Day && memory.sleptHours < C.restedHours)
                Say(Feel.Tired, chance * 0.6f);
            else if (OzanPlaying) Say(Feel.Music, chance);
            else if (MoodBand == MoodBand.High) Say(Feel.Happy, chance * 0.5f);
        }

        void OnJournalWritten()
        {
            // When the journal is written the bubble shows only a pen (sometimes)
            Say(PH.SymPen, C.penBubbleChance);
        }

        /// <summary>Lasting looks of the body's state: posture and idle signs.</summary>
        void UpdateFeedbackStates()
        {
            var body = BodyLanguage.Of(this);
            // Posture (one at a time)
            BodyPosture posture = BodyPosture.Normal;
            var band = MoodBand;
            if (IsCaptive) posture = memory.captiveKind == 1 ? BodyPosture.Sitting : BodyPosture.Sway;
            else if (needs.Health.Normalized < 0.25f) posture = BodyPosture.Limp;
            else if (band == MoodBand.Collapse && Brain != null && Brain.Activity == Activity.Recreation) posture = BodyPosture.Sitting;
            else if (band <= MoodBand.Critical) posture = BodyPosture.HeadDown;
            else if (band == MoodBand.Low) posture = BodyPosture.HeavySteps;
            else if (band == MoodBand.High) posture = BodyPosture.Upright;
            body.SetPosture(posture);
            LastingStateBubble();

            // Frequent short idle signs
            if (Time.time >= nextIdleCue && !body.Busy)
            {
                nextIdleCue = Time.time + Random.Range(4f, 9f);
                if (needs.Satiety.current <= 0f) body.Play(BodyCue.HandOnBelly);
            }
        }

    }
}
