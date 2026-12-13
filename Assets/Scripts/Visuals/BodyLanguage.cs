using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>Short body signs (Çekirdek Kurallar 3.9: body language comes first).</summary>
    public enum BodyCue
    {
        None,
        Shiver,
        WipeForehead,
        RubHands,
        LookAround,
        HeadShake,
        Stagger,
        Shrug,
        Kneel,
        FallToKnees,
        CoverEars,
        HoldNose,
        HandOnBelly,
        LookAtTool,
        Crouch,
        Celebrate,
        Bow,
    }

    /// <summary>Lasting postures (one at a time, under the short cues).</summary>
    public enum BodyPosture
    {
        Normal,
        Upright,
        HeadDown,
        HeavySteps,
        Limp,
        Sway,
        Frozen,
        Sitting,
        Dragging,
    }

    /// <summary>
    /// Plays body signs on a character's sprite without new animations: tilts, squashes, small shakes and turns of
    /// the body sprite (rotation, scale, facing). Only one sign at a time; a new one waits until the current one ends
    /// unless it is stronger. The base scale carries the character's height (x0.90 - x1.10).
    /// </summary>
    [DisallowMultipleComponent]
    public class BodyLanguage : MonoBehaviour
    {
        Transform body;
        SpriteRenderer bodyRenderer;
        Vector3 originalScale = Vector3.one;
        BodyCue cue;
        float cueStart, cueUntil;
        BodyPosture posture;
        float baseScale = 1f;
        bool flipOverride;
        bool lookFlipStart;
        float seed;

        public BodyCue Current => Time.time < cueUntil ? cue : BodyCue.None;
        public BodyPosture Posture => posture;
        public bool Busy => Current != BodyCue.None;

        /// <summary>Height of the character (rolled once: x0.90 - x1.10).</summary>
        public float BaseScale
        {
            get => baseScale;
            set => baseScale = Mathf.Clamp(value, 0.3f, 30f);
        }

        public static BodyLanguage Of(Component c)
        {
            if (c == null) return null;
            var b = c.GetComponent<BodyLanguage>();
            return b != null ? b : c.gameObject.AddComponent<BodyLanguage>();
        }

        void Awake() => seed = Random.value * 100f;

        void Resolve()
        {
            if (body != null) return;
            var unit = GetComponent<KingOfNothing.Units.Unit>();
            bodyRenderer = unit != null && unit.Body != null ? unit.Body : GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null)
            {
                body = bodyRenderer.transform;
                originalScale = body.localScale;
            }
        }

        /// <summary>The body sprite changed (a new look was built): measure its scale again.</summary>
        public void Rebind()
        {
            ApplyNeutral();
            body = null;
            bodyRenderer = null;
        }

        /// <summary>Plays a sign. Returns false when another sign is still playing (max one at a time).</summary>
        public bool Play(BodyCue newCue, float seconds = -1f, bool interrupt = false)
        {
            if (newCue == BodyCue.None) return false;
            if (Busy && !interrupt) return false;
            cue = newCue;
            cueStart = Time.time;
            cueUntil = Time.time + (seconds > 0f ? seconds : DefaultSeconds(newCue));
            Resolve();
            lookFlipStart = bodyRenderer != null && bodyRenderer.flipX;
            return true;
        }

        public static bool Play(Component c, BodyCue newCue, float seconds = -1f, bool interrupt = false)
        {
            var b = Of(c);
            return b != null && b.Play(newCue, seconds, interrupt);
        }

        public void Stop()
        {
            cueUntil = 0f;
            ApplyNeutral();
        }

        public void SetPosture(BodyPosture newPosture) => posture = newPosture;

        static float DefaultSeconds(BodyCue c)
        {
            switch (c)
            {
                case BodyCue.Shiver: return 1.6f;
                case BodyCue.WipeForehead: return 1.2f;
                case BodyCue.RubHands: return 1.4f;
                case BodyCue.LookAround: return 1.6f;
                case BodyCue.HeadShake: return 0.8f;
                case BodyCue.Stagger: return 1.5f;
                case BodyCue.Shrug: return 0.6f;
                case BodyCue.Kneel: return 3f;
                case BodyCue.FallToKnees: return 2.5f;
                case BodyCue.CoverEars: return 2f;
                case BodyCue.HoldNose: return 1.4f;
                case BodyCue.HandOnBelly: return 1.6f;
                case BodyCue.LookAtTool: return 1.8f;
                case BodyCue.Crouch: return 2.5f;
                case BodyCue.Celebrate: return 1f;
                case BodyCue.Bow: return 1.2f;
                default: return 1f;
            }
        }

        void LateUpdate()
        {
            Resolve();
            if (body == null) return;
            float rot = 0f, sx = 1f, sy = 1f;
            float t = Time.time;
            // Posture
            switch (posture)
            {
                case BodyPosture.Upright: sy = 1.03f; break;
                case BodyPosture.HeadDown: rot = -6f; sy = 0.97f; break;
                case BodyPosture.HeavySteps: sy = 1f - Mathf.Abs(Mathf.Sin(t * 5f)) * 0.04f; break;
                case BodyPosture.Limp: rot = Mathf.Sin(t * 6f) * 5f; break;
                case BodyPosture.Sway: rot = Mathf.Sin(t * 1.6f + seed) * 8f; break;
                case BodyPosture.Frozen: sx = 0.96f; break;
                case BodyPosture.Sitting: sy = 0.78f; break;
                case BodyPosture.Dragging: rot = -4f; sy = 0.95f - Mathf.Abs(Mathf.Sin(t * 3f)) * 0.03f; break;
            }
            // Short sign on top
            if (Time.time < cueUntil)
            {
                float p = (t - cueStart) / Mathf.Max(0.01f, cueUntil - cueStart);
                float ease = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
                switch (cue)
                {
                    case BodyCue.Shiver: rot += Mathf.Sin(t * 70f) * 3f; sx *= 0.97f; break;
                    case BodyCue.WipeForehead: rot += Mathf.Sin(p * Mathf.PI * 4f) * 6f * ease; break;
                    case BodyCue.RubHands: sy *= 1f - Mathf.Abs(Mathf.Sin(t * 22f)) * 0.03f; sx *= 0.97f; break;
                    case BodyCue.LookAround:
                        if (bodyRenderer != null) bodyRenderer.flipX = p < 0.33f || p > 0.66f ? !lookFlipStart : lookFlipStart;
                        break;
                    case BodyCue.HeadShake:
                        if (bodyRenderer != null) bodyRenderer.flipX = Mathf.Repeat(p * 4f, 1f) < 0.5f ? !lookFlipStart : lookFlipStart;
                        break;
                    case BodyCue.Stagger: rot += Mathf.Sin(t * 9f) * 12f * (1f - p); break;
                    case BodyCue.Shrug: sy *= 1f + 0.06f * ease; break;
                    case BodyCue.Kneel: sy *= 1f - 0.22f * Mathf.Clamp01(p * 6f) * Mathf.Clamp01((1f - p) * 6f); break;
                    case BodyCue.FallToKnees: sy *= 1f - 0.25f * Mathf.Clamp01(p * 8f) * Mathf.Clamp01((1f - p) * 4f); rot += -6f * ease; break;
                    case BodyCue.CoverEars: sx *= 0.9f; sy *= 0.96f; rot += Mathf.Sin(t * 30f) * 1.5f; break;
                    case BodyCue.HoldNose: rot += 7f * ease; sx *= 0.96f; break;
                    case BodyCue.HandOnBelly: rot += -8f * ease; sy *= 1f - 0.05f * ease; break;
                    case BodyCue.LookAtTool: rot += -10f * ease; break;
                    case BodyCue.Crouch: sy *= 1f - 0.15f * ease; break;
                    case BodyCue.Celebrate: sy *= 1f + 0.1f * Mathf.Abs(Mathf.Sin(p * Mathf.PI * 2f)); break;
                    case BodyCue.Bow: rot += -15f * ease; break;
                }
            }
            body.localRotation = Quaternion.Euler(0f, 0f, rot);
            body.localScale = new Vector3(originalScale.x * baseScale * sx, originalScale.y * baseScale * sy, originalScale.z);
        }

        void ApplyNeutral()
        {
            if (body == null) return;
            body.localRotation = Quaternion.identity;
            body.localScale = new Vector3(originalScale.x * baseScale, originalScale.y * baseScale, originalScale.z);
        }
    }
}
