using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>Lasting body states shown by colour (Asset Listesi: body tints).</summary>
    public enum TintKey
    {
        HitFlash,
        BleedPulse,
        Frozen,
        HeatStroke,
        Wet,
        Slave,
        Pale,
        Nectar,
        Rotten,
        Withered,
        SnowCovered,
        SummerPale,
        Ghost,
        Glow,
    }

    /// <summary>
    /// Shows ONE state tint at a time on a sprite (the highest priority wins: frozen over wet), blended to at most
    /// 30% of the sprite's own colour, on top of an optional base palette colour (merchant mustard, half-transformed
    /// green...). Only the colour is changed; the alpha belongs to whoever fades the sprite.
    /// </summary>
    [DisallowMultipleComponent]
    public class TintController : MonoBehaviour
    {
        public const float MaxStrength = 0.3f;

        struct Request
        {
            public Color Color;
            public float Strength;
            public int Priority;
            public float Until;
        }

        readonly Dictionary<TintKey, Request> requests = new Dictionary<TintKey, Request>();
        SpriteRenderer target;
        PlaceholderVisual placeholder;
        Color baseColor = Color.white;
        Color lastApplied = new Color(-1f, 0f, 0f, 0f);

        /// <summary>Palette colour multiplied under the state tints (1 = the sprite's own colours).</summary>
        public Color BaseColor
        {
            get => baseColor;
            set
            {
                baseColor = value;
                lastApplied = new Color(-1f, 0f, 0f, 0f);
            }
        }

        public static TintController Of(Component c)
        {
            if (c == null) return null;
            var t = c.GetComponent<TintController>();
            return t != null ? t : c.gameObject.AddComponent<TintController>();
        }

        /// <summary>The sprite to tint (default: the unit body, the placeholder square or the first sprite).</summary>
        public void SetTarget(SpriteRenderer renderer)
        {
            target = renderer;
            lastApplied = new Color(-1f, 0f, 0f, 0f);
        }

        /// <summary>Requests a tint; strength 0..1 is capped at 30%. Seconds &lt;= 0 = until cleared.</summary>
        public static void Set(Component c, TintKey key, Color color, int priority, float strength = MaxStrength, float seconds = -1f)
        {
            var t = Of(c);
            if (t == null) return;
            t.requests[key] = new Request
            {
                Color = color,
                Strength = Mathf.Clamp(strength, 0f, MaxStrength),
                Priority = priority,
                Until = seconds > 0f ? Time.time + seconds : float.PositiveInfinity,
            };
        }

        public static void Clear(Component c, TintKey key)
        {
            if (c == null) return;
            var t = c.GetComponent<TintController>();
            if (t != null) t.requests.Remove(key);
        }

        public bool Has(TintKey key) => requests.ContainsKey(key);

        void Resolve()
        {
            if (target != null) return;
            placeholder = GetComponent<PlaceholderVisual>();
            if (placeholder != null && placeholder.Renderer != null)
            {
                target = placeholder.Renderer;
                return;
            }
            var unit = GetComponent<KingOfNothing.Units.Unit>();
            if (unit != null && unit.Body != null)
            {
                target = unit.Body;
                return;
            }
            target = GetComponentInChildren<SpriteRenderer>();
        }

        readonly List<TintKey> expired = new List<TintKey>();

        void LateUpdate()
        {
            Resolve();
            if (target == null) return;
            float now = Time.time;
            bool found = false;
            Request best = default;
            expired.Clear();
            foreach (var pair in requests)
            {
                if (pair.Value.Until < now)
                {
                    expired.Add(pair.Key);
                    continue;
                }
                if (!found || pair.Value.Priority > best.Priority)
                {
                    best = pair.Value;
                    found = true;
                }
            }
            foreach (var k in expired) requests.Remove(k);

            Color wanted = found ? Blend(baseColor, best) : baseColor;
            if (placeholder != null)
            {
                // The square keeps its own colour; the tint multiplies it
                if (wanted == lastApplied) return;
                lastApplied = wanted;
                placeholder.SetTint(new Color(wanted.r, wanted.g, wanted.b, 1f));
                return;
            }
            var c = target.color;
            if (Mathf.Approximately(c.r, wanted.r) && Mathf.Approximately(c.g, wanted.g) && Mathf.Approximately(c.b, wanted.b)) return;
            target.color = new Color(wanted.r, wanted.g, wanted.b, c.a);
        }

        /// <summary>Moves the base colour towards the tint colour by the strength (max 30%).</summary>
        static Color Blend(Color baseColor, Request r) => Color.Lerp(baseColor, r.Color, Mathf.Clamp(r.Strength, 0f, MaxStrength));

        /// <summary>A brightness change as a tint colour (-0.2 = 20% darker).</summary>
        public static Color Brightness(float change) => change < 0f ? Color.black : Color.white;

        // Common state colours (Asset Listesi)
        public static readonly Color FrozenColor = new Color(0.498f, 0.659f, 0.839f);   // #7FA8D6
        public static readonly Color HeatStrokeColor = new Color(0.878f, 0.478f, 0.373f); // #E07A5F
        public static readonly Color RottenColor = new Color(0.486f, 0.518f, 0.388f);     // #7C8463
        public static readonly Color WitheredColor = new Color(0.788f, 0.706f, 0.416f);   // #C9B46A
        public static readonly Color SnowColor = new Color(0.933f, 0.945f, 0.957f);       // #EEF1F4
    }
}
