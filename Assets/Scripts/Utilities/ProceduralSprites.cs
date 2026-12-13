using UnityEngine;

namespace KingOfNothing.Utilities
{
    /// <summary>
    /// Small white sprites drawn in code (tinted by the renderer): a star (stun), a drop (bleeding), a cracked shield
    /// (broken defense), a plus (healing sparkles) and an up arrow (experience popups when no icon is assigned).
    /// </summary>
    public static class ProceduralSprites
    {
        static Sprite star, drop, crackedShield, plus, arrow, dot;

        public static Sprite Star => star != null ? star : star = Make(32, StarAlpha);
        public static Sprite Drop => drop != null ? drop : drop = Make(32, DropAlpha);
        public static Sprite CrackedShield => crackedShield != null ? crackedShield : crackedShield = Make(32, ShieldAlpha);
        public static Sprite Plus => plus != null ? plus : plus = Make(16, PlusAlpha);
        public static Sprite UpArrow => arrow != null ? arrow : arrow = Make(32, ArrowAlpha);
        public static Sprite Dot => dot != null ? dot : dot = Make(16, (x, y) => (new Vector2(x, y) - new Vector2(0.5f, 0.5f)).magnitude < 0.45f ? 1f : 0f);

        static Sprite square, bottomSquare, bubble, softCircle, streak, ring, wave, shadow;

        /// <summary>White 1x1 cell square, pivot in the centre (placeholders, bars).</summary>
        public static Sprite Square => square != null ? square : square = MakeSolid(4, new Vector2(0.5f, 0.5f), 4f);
        /// <summary>White 1x1 cell square standing on its bottom edge (placeholder objects on the ground).</summary>
        public static Sprite BottomSquare => bottomSquare != null ? bottomSquare : bottomSquare = MakeSolid(4, new Vector2(0.5f, 0f), 4f);
        /// <summary>Speech bubble: white rounded box with a thin dark frame and a small tail, 1 cell wide.</summary>
        public static Sprite Bubble => bubble != null ? bubble : bubble = MakeBubble(48);
        /// <summary>Radial soft disc (light, glow, fog holes), 1 cell across.</summary>
        public static Sprite SoftCircle => softCircle != null ? softCircle : softCircle = Make(32, (x, y) =>
        {
            float d = (new Vector2(x, y) - new Vector2(0.5f, 0.5f)).magnitude * 2f;
            return Mathf.Clamp01(1f - d * d);
        });
        /// <summary>Thin vertical streak (rain).</summary>
        public static Sprite Streak => streak != null ? streak : streak = Make(16, (x, y) => Mathf.Abs(x - 0.5f) < 0.07f ? 1f : 0f);
        /// <summary>Ring (water rings, shield waves, burnt camp rings).</summary>
        public static Sprite Ring => ring != null ? ring : ring = Make(48, (x, y) =>
        {
            float d = (new Vector2(x, y) - new Vector2(0.5f, 0.5f)).magnitude;
            return d < 0.48f && d > 0.4f ? 1f : 0f;
        });
        /// <summary>Wavy band (ground vibration of the Deaf Area).</summary>
        public static Sprite Wave => wave != null ? wave : wave = Make(48, (x, y) =>
            Mathf.Abs(y - 0.5f - Mathf.Sin(x * Mathf.PI * 4f) * 0.15f) < 0.05f ? 1f : 0f);
        /// <summary>Soft dark ellipse under big creatures.</summary>
        public static Sprite Shadow => shadow != null ? shadow : shadow = Make(32, (x, y) =>
        {
            var p = new Vector2((x - 0.5f) / 0.5f, (y - 0.5f) / 0.25f);
            float d = p.magnitude;
            return d < 1f ? (1f - d) * 0.9f : 0f;
        });

        static Sprite MakeSolid(int size, Vector2 pivot, float pixelsPerUnit)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), pivot, pixelsPerUnit);
        }

        static Sprite MakeBubble(int size)
        {
            int h = size;
            var texture = new Texture2D(size, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[size * h];
            var frame = new Color(0.16f, 0.14f, 0.13f, 1f);
            float radius = 0.18f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / h;
                // Body: rounded box from v 0.2 to 1; tail: small triangle under the middle
                float bx = Mathf.Clamp(u, radius, 1f - radius), by = Mathf.Clamp(v, 0.2f + radius, 1f - radius);
                float d = (new Vector2(u, v) - new Vector2(bx, by)).magnitude;
                bool body = v >= 0.2f && d <= radius;
                bool tail = v < 0.22f && v > 0.02f && Mathf.Abs(u - 0.5f) < (v - 0.02f) * 0.6f;
                if (!body && !tail) { pixels[y * size + x] = Color.clear; continue; }
                bool edge = body ? d > radius - 0.045f || v < 0.245f && !tail && Mathf.Abs(u - 0.5f) > 0.12f
                                 : Mathf.Abs(Mathf.Abs(u - 0.5f) - (v - 0.02f) * 0.6f) < 0.04f;
                pixels[y * size + x] = edge ? frame : Color.white;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, h), new Vector2(0.5f, 0f), size);
        }

        delegate float AlphaAt(float x, float y);

        static Sprite Make(int size, AlphaAt alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // 4x supersampling for smooth edges
                float a = 0f;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                    a += alpha((x + 0.25f + sx * 0.5f) / size, (y + 0.25f + sy * 0.5f) / size);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a / 4f);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 2f);
        }

        static float StarAlpha(float x, float y)
        {
            var p = new Vector2(x - 0.5f, y - 0.5f);
            float angle = Mathf.Atan2(p.y, p.x) + Mathf.PI / 2f;
            float r = p.magnitude;
            // 5 points: radius alternates between outer and inner
            float t = Mathf.Repeat(angle / (2f * Mathf.PI) * 5f, 1f);
            float edge = Mathf.Lerp(0.2f, 0.48f, Mathf.Abs(t - 0.5f) * 2f);
            return r < edge ? 1f : 0f;
        }

        static float DropAlpha(float x, float y)
        {
            var p = new Vector2(x - 0.5f, y - 0.38f);
            if (p.magnitude < 0.28f) return 1f;
            // The tip: a triangle above the circle
            if (y > 0.38f && y < 0.95f)
            {
                float half = 0.28f * (0.95f - y) / 0.57f;
                return Mathf.Abs(x - 0.5f) < half ? 1f : 0f;
            }
            return 0f;
        }

        static float ShieldAlpha(float x, float y)
        {
            bool inside = x > 0.15f && x < 0.85f && y > 0.12f && y < 0.9f;
            if (inside && y < 0.45f)
            {
                float half = 0.35f * (y - 0.12f) / 0.33f;
                inside = Mathf.Abs(x - 0.5f) < half + 0.02f;
            }
            if (!inside) return 0f;
            // The crack: a zig-zag line through the middle
            float crackX = 0.5f + (Mathf.Repeat(y * 4f, 1f) < 0.5f ? 0.08f : -0.08f);
            return Mathf.Abs(x - crackX) < 0.04f ? 0f : 1f;
        }

        static float PlusAlpha(float x, float y)
        {
            bool vertical = Mathf.Abs(x - 0.5f) < 0.14f && y > 0.1f && y < 0.9f;
            bool horizontal = Mathf.Abs(y - 0.5f) < 0.14f && x > 0.1f && x < 0.9f;
            return vertical || horizontal ? 1f : 0f;
        }

        static float ArrowAlpha(float x, float y)
        {
            if (y > 0.5f)
            {
                float half = 0.45f * (0.95f - y) / 0.45f;
                return Mathf.Abs(x - 0.5f) < half ? 1f : 0f;
            }
            return Mathf.Abs(x - 0.5f) < 0.15f && y > 0.08f ? 1f : 0f;
        }
    }
}
