using System.Collections.Generic;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    public enum FxKind
    {
        Dust,
        DustBig,
        Explosion,
        ExplosionBig,
        Fire,
        FireSmall,
        FireBig,
        WaterSplash,
        Heal,
    }

    /// <summary>
    /// One-shot effects from the existing sheets (dust, explosion, fire, water splash, heal) and code puffs (smouldering
    /// smoke, rot smoke). Pooled; drawn above the object they belong to.
    /// </summary>
    public class Effects : MonoBehaviour
    {
        sealed class Shot
        {
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public float Fps;
            public float Age;
            // Code puffs
            public bool Puff;
            public float Life;
            public Vector2 Velocity;
            public Color Color;
            public float StartScale, EndScale;
            public Transform Follow;
            public Vector2 FollowOffset;
            // Drawn just behind the followed body (heal ring under a character)
            public bool Behind;
        }

        static Effects instance;
        readonly List<Shot> active = new List<Shot>();
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        static Effects Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<Effects>();
                    if (instance == null) instance = new GameObject("Effects").AddComponent<Effects>();
                }
                return instance;
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        SpriteRenderer Take()
        {
            while (pool.Count > 0)
            {
                var r = pool.Pop();
                if (r != null)
                {
                    r.gameObject.SetActive(true);
                    return r;
                }
            }
            var go = new GameObject("Fx");
            go.transform.SetParent(transform, false);
            return go.AddComponent<SpriteRenderer>();
        }

        /// <summary>Plays an existing effect sheet once at a world point (the point is the bottom of the effect).</summary>
        public static void Play(FxKind kind, Vector2 position, float scale = 1f, Color? tint = null, float fps = 14f, Transform follow = null)
        {
            var frames = EffectLibrary.Current.Frames(kind);
            if (frames == null || frames.Length == 0)
            {
                // No sheet assigned: a soft puff keeps the feedback readable
                Puff(position + Vector2.up * 0.3f * scale, tint ?? DefaultTint(kind), 0.5f * scale, 1.1f * scale, 0.8f, Vector2.up * 0.4f);
                return;
            }
            var fx = Instance;
            var r = fx.Take();
            r.sprite = frames[0];
            r.color = tint ?? Color.white;
            r.transform.position = position;
            r.transform.localScale = new Vector3(scale, scale, 1f);
            r.sortingOrder = MapSorting.Order(position.x, position.y - 0.6f);
            fx.active.Add(new Shot { Renderer = r, Frames = frames, Fps = Mathf.Max(1f, fps), Follow = follow,
                FollowOffset = follow != null ? position - (Vector2)follow.position : Vector2.zero });
        }

        /// <summary>Plays the first frames of a sheet once; the point is the middle of the frame.</summary>
        public static void PlayFrames(Sprite[] frames, int count, Vector2 middle, float fps, Vector2 ground)
        {
            if (frames == null || frames.Length == 0) return;
            count = Mathf.Clamp(count, 1, frames.Length);
            var part = new Sprite[count];
            System.Array.Copy(frames, part, count);
            var fx = Instance;
            var r = fx.Take();
            r.sprite = part[0];
            r.color = Color.white;
            r.transform.position = middle;
            r.transform.localScale = Vector3.one;
            r.sortingOrder = MapSorting.Order(ground.x, ground.y);
            fx.active.Add(new Shot { Renderer = r, Frames = part, Fps = Mathf.Max(1f, fps) });
        }

        /// <summary>
        /// The heal ring on a character: centred exactly on the feet and drawn just behind the body, so it circles the
        /// healed one from below (it follows them while it plays).
        /// </summary>
        public static void HealRing(Transform target, float scale = 0.8f)
        {
            if (target == null) return;
            Vector2 feet = target.position;
            var frames = EffectLibrary.Current.Frames(FxKind.Heal);
            Vector2 at = feet + new Vector2(0f, EffectLibrary.Current.healRingDrop * scale);
            Play(FxKind.Heal, at, scale, null, 12f, target);
            if (frames == null || frames.Length == 0) return;
            var last = Instance.active[Instance.active.Count - 1];
            last.Behind = true;
            last.Renderer.sortingOrder = MapSorting.Order(feet.x, feet.y + 0.02f);
        }

        static Color DefaultTint(FxKind kind)
        {
            switch (kind)
            {
                case FxKind.Explosion:
                case FxKind.ExplosionBig: return new Color(1f, 0.6f, 0.2f, 0.9f);
                case FxKind.Fire:
                case FxKind.FireBig:
                case FxKind.FireSmall: return new Color(1f, 0.5f, 0.15f, 0.9f);
                case FxKind.WaterSplash: return new Color(0.7f, 0.85f, 1f, 0.8f);
                case FxKind.Heal: return new Color(0.6f, 1f, 0.6f, 0.8f);
                default: return new Color(0.85f, 0.8f, 0.7f, 0.8f);
            }
        }

        /// <summary>A soft round puff that drifts and fades (smoke, rot, dust motes).</summary>
        public static void Puff(Vector2 position, Color color, float startScale, float endScale, float seconds, Vector2 velocity)
        {
            var fx = Instance;
            var r = fx.Take();
            r.sprite = ProceduralSprites.SoftCircle;
            r.color = color;
            r.transform.position = position;
            r.transform.localScale = new Vector3(startScale, startScale, 1f);
            r.sortingOrder = MapSorting.Order(position.x, position.y - 1f);
            fx.active.Add(new Shot { Renderer = r, Puff = true, Life = Mathf.Max(0.05f, seconds), Velocity = velocity, Color = color,
                StartScale = startScale, EndScale = endScale });
        }

        /// <summary>Thin light grey smoke of a smouldering object.</summary>
        public static void SmolderSmoke(Vector2 point) =>
            Puff(point + Random.insideUnitCircle * 0.15f, new Color(0.82f, 0.82f, 0.82f, 0.45f), 0.15f, 0.6f, 2.2f,
                new Vector2(Random.Range(-0.05f, 0.08f), 0.35f));

        /// <summary>Tiny greenish smoke over rotten food.</summary>
        public static void RotSmoke(Vector2 point) =>
            Puff(point + Random.insideUnitCircle * 0.1f, new Color(0.49f, 0.52f, 0.39f, 0.45f), 0.08f, 0.25f, 1.5f, new Vector2(0f, 0.18f));

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var s = active[i];
                if (s.Renderer == null)
                {
                    active.RemoveAt(i);
                    continue;
                }
                s.Age += dt;
                bool done;
                if (s.Puff)
                {
                    float t = s.Age / s.Life;
                    done = t >= 1f;
                    if (!done)
                    {
                        s.Renderer.transform.position += (Vector3)(s.Velocity * dt);
                        float scale = Mathf.Lerp(s.StartScale, s.EndScale, t);
                        s.Renderer.transform.localScale = new Vector3(scale, scale, 1f);
                        var c = s.Color;
                        c.a *= 1f - t;
                        s.Renderer.color = c;
                    }
                }
                else
                {
                    int frame = (int)(s.Age * s.Fps);
                    done = frame >= s.Frames.Length;
                    if (!done)
                    {
                        s.Renderer.sprite = s.Frames[frame];
                        if (s.Follow != null)
                        {
                            s.Renderer.transform.position = (Vector2)s.Follow.position + s.FollowOffset;
                            if (s.Behind) s.Renderer.sortingOrder = MapSorting.Order(s.Follow.position.x, s.Follow.position.y + 0.02f);
                        }
                    }
                }
                if (!done) continue;
                s.Renderer.gameObject.SetActive(false);
                pool.Push(s.Renderer);
                active.RemoveAt(i);
            }
        }

        /// <summary>A looping effect child (burning objects, campfires, torches); destroy the returned object to stop it.</summary>
        public static SpriteRenderer Loop(Transform parent, FxKind kind, Vector2 localPosition, float scale, Color? tint = null, int sortingOffset = 1)
        {
            if (parent == null) return null;
            var go = new GameObject("Loop " + kind);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.color = tint ?? Color.white;
            var frames = EffectLibrary.Current.Frames(kind);
            if (frames != null && frames.Length > 0)
            {
                r.sprite = frames[0];
                go.AddComponent<SpriteSheetAnimator>().Setup(frames, 12f);
            }
            else
            {
                // No sheet: a flickering soft glow
                r.sprite = ProceduralSprites.SoftCircle;
                r.color = tint ?? DefaultTint(kind);
                go.AddComponent<Flicker>();
            }
            Vector2 p = parent.position;
            r.sortingOrder = MapSorting.Order(p.x, p.y) + sortingOffset;
            return r;
        }

        /// <summary>Flickers a glow's size (fallback for fire without its sheet).</summary>
        sealed class Flicker : MonoBehaviour
        {
            Vector3 baseScale;
            float seed;

            void Awake()
            {
                baseScale = transform.localScale;
                seed = Random.value * 10f;
            }

            void Update()
            {
                float f = 0.85f + Mathf.PerlinNoise(seed, Time.time * 6f) * 0.3f;
                transform.localScale = baseScale * f;
            }
        }
    }
}
