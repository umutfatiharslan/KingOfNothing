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
        public bool Say(string placeholderId, float chance, bool force = false, Sprite itemSprite = null)
        {
            // the bubble pictures: the icon of the situation (or the item) inside the human bubble
            var art = C.bubbleArt;
            var icon = SpeechBubbleArt.ForSymbol(placeholderId);
            if (art != null && art.Ready && (itemSprite != null || (icon != BubbleIcon.None && art.Icon(icon) != null)))
            {
                if (!CanSpeak(chance, force)) return false;
                var b = itemSprite != null ? SpeechBubble.ShowSymbol(transform, 1.45f, placeholderId, itemSprite) : SpeechBubble.ShowIcon(transform, 1.45f, IconForBard(icon));
                if (b == null) return false;
                lastBubbleTime = Time.time;
                return true;
            }
            return Say(Faces.FromSymbol(placeholderId), chance, force);
        }

        /// <summary>A speech bubble of a feeling: its icon in the bubble picture (else one short face, Faces.cs).</summary>
        public bool Say(Feel feel, float chance, bool force = false)
        {
            if (!CanSpeak(chance, force)) return false;
            var art = C.bubbleArt;
            SpeechBubble b = null;
            if (art != null && art.Ready)
            {
                if (feel == Feel.Hungry)
                {
                    // hunger: the food he thinks of
                    var food = ItemNames.PictureOf(C.cookedMeat) ?? ItemNames.PictureOf(C.bread);
                    if (food != null) b = SpeechBubble.ShowSymbol(transform, 1.45f, null, food);
                }
                if (b == null) b = SpeechBubble.ShowIcon(transform, 1.45f, IconForBard(IconOf(feel)));
            }
            if (b == null) b = SpeechBubble.ShowFace(transform, 1.45f, Faces.Pick(feel));
            if (b == null) return false;
            lastBubbleTime = Time.time;
            return true;
        }

        bool CanSpeak(float chance, bool force)
        {
            if (dead || unit == null || unit.IsHidden) return false;
            if (InCombat) return false;
            if (!force && Time.time - lastBubbleTime < C.bubbleCooldown) return false;
            if (!force && !Dice.Chance(chance)) return false;
            return SpeechBubble.ActiveCount < SpeechBubble.MaxOnScreen;
        }

        /// <summary>The notes belong to the bard: anybody else shows a happy face for music.</summary>
        BubbleIcon IconForBard(BubbleIcon icon) => icon == BubbleIcon.Note && !IsBard ? BubbleIcon.Happy : icon;

        /// <summary>The bubble icon of a feeling.</summary>
        BubbleIcon IconOf(Feel feel)
        {
            switch (feel)
            {
                case Feel.Happy: return GameCalendar.Phase == DayPhase.Day && UnityEngine.Random.value < 0.3f ? BubbleIcon.Sun : BubbleIcon.Happy;
                case Feel.Sad: return BubbleIcon.Cloud;
                case Feel.Grief: return BubbleIcon.HeartBroken;
                case Feel.Annoyed: return BubbleIcon.Annoyed;
                case Feel.Surprised: return BubbleIcon.Exclamation;
                case Feel.Confused: return BubbleIcon.Question;
                case Feel.Pain: return BubbleIcon.Angry;
                case Feel.Determined: return BubbleIcon.Star;
                case Feel.Sleepy: return BubbleIcon.Sleep;
                case Feel.Hungry: return BubbleIcon.Waiting;
                case Feel.Tired: return BubbleIcon.Waiting;
                case Feel.Idea: return BubbleIcon.Idea;
                case Feel.Money: return BubbleIcon.Coin;
                case Feel.Love: return BubbleIcon.Heart;
                case Feel.Music: return BubbleIcon.Note;
                default: return BubbleIcon.Happy;
            }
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
