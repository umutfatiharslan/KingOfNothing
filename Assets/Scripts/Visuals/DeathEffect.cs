using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// The death of a character (Dead.png): a skull pops up where he stood and falls. When a skull stays behind, the
    /// picture ends exactly on it and the real skull takes its place; else the skull sinks into the ground.
    /// </summary>
    public static class DeathEffect
    {
        const float Fps = 10f;
        /// <summary>The frames until the skull lies still.</summary>
        const int LandedFrames = 7;
        /// <summary>Dead_Skull was cut out of the landed frame a quarter of a cell below its middle.</summary>
        const float SkullBelowMiddle = 0.25f;
        /// <summary>The lying skull's lower edge below the middle of the frame.</summary>
        const float FootBelowMiddle = 0.5f;

        public static void Play(Vector2 ground, WorldObject skull = null)
        {
            var frames = EffectLibrary.Current.death;
            if (frames == null || frames.Length == 0) return;
            if (skull != null && frames.Length >= LandedFrames)
            {
                Effects.PlayFrames(frames, LandedFrames, (Vector2)skull.transform.position + new Vector2(0f, SkullBelowMiddle), Fps, skull.GroundPoint);
                skull.gameObject.AddComponent<AppearLater>().Seconds = LandedFrames / Fps;
                return;
            }
            Effects.PlayFrames(frames, frames.Length, ground + new Vector2(0f, FootBelowMiddle), Fps, ground);
        }

        /// <summary>The skull item is there from the start (it is saved and can be picked) but is drawn when the falling one lies.</summary>
        sealed class AppearLater : MonoBehaviour
        {
            public float Seconds { get; set; }
            SpriteRenderer body;

            void Start()
            {
                body = GetComponent<SpriteRenderer>();
                if (body != null) body.enabled = false;
            }

            void Update()
            {
                Seconds -= Time.deltaTime;
                if (Seconds > 0f) return;
                var item = GetComponent<WorldObject>();
                if (body != null && (item == null || !item.IsCarried)) body.enabled = true;
                Destroy(this);
            }
        }
    }
}
