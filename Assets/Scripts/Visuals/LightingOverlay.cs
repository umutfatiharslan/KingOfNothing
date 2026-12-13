using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// Something that lights the night around it (fire, torch pole, burning hearth, Night Lantern, torch goblin).
    /// Characters within its radius count as "under light"; the lighting overlay cuts a soft hole into the darkness.
    /// </summary>
    public class LightSource : MonoBehaviour
    {
        public static readonly List<LightSource> All = new List<LightSource>();

        [Tooltip("Radius of the light in cells.")]
        public float radius = 3f;
        [Range(0f, 1f)] public float intensity = 1f;
        [Tooltip("The light is on (a hearth without fuel, a lantern by day...).")]
        public bool lit = true;
        [Tooltip("Only at night (Night Lantern: dim by day, no light).")]
        public bool nightOnly;
        public Vector2 offset;

        public Vector2 Point => (Vector2)transform.position + offset;
        public bool IsLit => lit && isActiveAndEnabled && (!nightOnly || GameCalendar.IsNight);

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public static LightSource Add(GameObject host, float radius, float intensity = 1f, bool nightOnly = false)
        {
            var l = host.GetComponent<LightSource>();
            if (l == null) l = host.AddComponent<LightSource>();
            l.radius = radius;
            l.intensity = intensity;
            l.nightOnly = nightOnly;
            return l;
        }

        /// <summary>Is a point within the radius of a lit source (Zaman: "under light")?</summary>
        public static bool IsLitAt(Vector2 point, float extraRadius = 0f)
        {
            foreach (var l in All)
            {
                if (l == null || !l.IsLit) continue;
                float r = l.radius + extraRadius;
                if ((l.Point - point).sqrMagnitude <= r * r) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Day / night darkness, the season tint, light holes of the light sources, the brightness setting (Blindness)
    /// and the desaturated look of the paused world. Drawn as a low-resolution texture over the camera view (one
    /// texel per cell), above the map objects and below labels, bubbles and the UI.
    /// </summary>
    public class LightingOverlay : MonoBehaviour
    {
        public const int SortingOrder = short.MaxValue - 30;

        static LightingOverlay instance;

        [Tooltip("Darkness (alpha) and colour of each phase (night is deepest at midnight).")]
        public Color dawnTint = new Color(0.663f, 0.769f, 0.867f, 0.22f);
        public Color duskTint = new Color(0.788f, 0.51f, 0.29f, 0.28f);
        public Color nightTint = new Color(0.118f, 0.165f, 0.29f, 0.62f);
        [Tooltip("Strength of the season tint over the whole world.")]
        [Range(0f, 0.4f)] public float seasonStrength = 0.1f;
        [Tooltip("Autumn tint strength compared to the other seasons (soft, so it does not tire the eyes).")]
        [Range(0f, 1f)] public float autumnStrength = 0.5f;
        [Tooltip("Ground tint with high drought (summer).")]
        public Color droughtTint = new Color(0.851f, 0.784f, 0.561f, 0.12f);
        [Tooltip("Seconds between two updates of the darkness texture.")]
        [Min(0.02f)] public float updateInterval = 0.1f;

        Texture2D texture;
        SpriteRenderer overlay, dimmer, pauseVeil;
        Color32[] pixels;
        int texWidth, texHeight, texelCells = 1;
        Vector2Int origin;
        float nextUpdate;
        float brightness = 1f;
        float extraDarkness;

        /// <summary>The brightness setting (1 = 100%). Blindness's fight lowers it.</summary>
        public static float Brightness
        {
            get => instance != null ? instance.brightness : 1f;
            set
            {
                Ensure().brightness = Mathf.Clamp01(value);
            }
        }

        /// <summary>Extra darkness over everything (First Death's Scream, smoke cover); 0..1, reset every frame by owners.</summary>
        public static void AddDarkness(float amount)
        {
            if (instance != null) instance.extraDarkness = Mathf.Max(instance.extraDarkness, Mathf.Clamp01(amount));
        }

        public static LightingOverlay Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<LightingOverlay>();
            if (instance == null) instance = new GameObject("Lighting Overlay").AddComponent<LightingOverlay>();
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            overlay = MakeLayer("Darkness", SortingOrder);
            dimmer = MakeLayer("Brightness", SortingOrder + 25);
            dimmer.sprite = KingOfNothing.Utilities.ProceduralSprites.Square;
            pauseVeil = MakeLayer("Pause Veil", SortingOrder + 26);
            pauseVeil.sprite = KingOfNothing.Utilities.ProceduralSprites.Square;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (texture != null) Destroy(texture);
        }

        SpriteRenderer MakeLayer(string layerName, int order)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = order;
            return r;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var map = MapData.Instance;
            if (cam == null || map == null || !map.IsReady) return;
            float h = cam.orthographicSize * 2f;
            float w = h * cam.aspect;
            Vector2 c = cam.transform.position;

            // Screen-wide layers: brightness setting and the paused veil
            dimmer.transform.position = new Vector3(c.x, c.y, 0f);
            dimmer.transform.localScale = new Vector3(w + 4f, h + 4f, 1f);
            dimmer.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - brightness) * 0.9f);
            pauseVeil.transform.position = dimmer.transform.position;
            pauseVeil.transform.localScale = dimmer.transform.localScale;
            pauseVeil.color = TimeControl.IsHeld ? new Color(0.45f, 0.45f, 0.45f, 0.35f) : Color.clear;

            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + updateInterval;
            Rebuild(c, w, h);
            extraDarkness = 0f;
        }

        void Rebuild(Vector2 center, float viewWidth, float viewHeight)
        {
            int cells = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(viewWidth / 240f, viewHeight / 160f)));
            int width = Mathf.CeilToInt((viewWidth + 6f) / cells) + 1;
            int height = Mathf.CeilToInt((viewHeight + 6f) / cells) + 1;
            if (texture == null || width != texWidth || height != texHeight || cells != texelCells)
            {
                texWidth = width;
                texHeight = height;
                texelCells = cells;
                if (texture != null) Destroy(texture);
                texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave,
                };
                pixels = new Color32[width * height];
                overlay.sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.zero, 1f / cells);
            }
            origin = new Vector2Int(Mathf.FloorToInt((center.x - viewWidth / 2f - 3f) / cells) * cells,
                                    Mathf.FloorToInt((center.y - viewHeight / 2f - 3f) / cells) * cells);
            // Texel centres sit on cell centres
            overlay.transform.position = new Vector3(origin.x - cells * 0.5f + 0.5f, origin.y - cells * 0.5f + 0.5f, 0f);

            var tint = PhaseTint(out float darkness);
            var season = SeasonTint();
            darkness = Mathf.Max(darkness, extraDarkness * 0.85f);
            if (extraDarkness > 0f) tint = Color.Lerp(tint, Color.black, extraDarkness);

            // Base colour: night tint over the season tint
            float a = Mathf.Clamp01(darkness + season.a * (1f - darkness));
            Color baseColor = a > 0f ? Color.Lerp(season, tint, a > 0f ? darkness / a : 0f) : season;
            byte r = (byte)(baseColor.r * 255f), g = (byte)(baseColor.g * 255f), b = (byte)(baseColor.b * 255f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(r, g, b, (byte)(a * 255f));

            if (darkness > 0.01f)
            {
                foreach (var l in LightSource.All)
                {
                    if (l == null || !l.IsLit) continue;
                    var p = l.Point;
                    float radius = l.radius * 1.35f;
                    int x0 = Mathf.FloorToInt((p.x - radius - origin.x) / cells), x1 = Mathf.CeilToInt((p.x + radius - origin.x) / cells);
                    int y0 = Mathf.FloorToInt((p.y - radius - origin.y) / cells), y1 = Mathf.CeilToInt((p.y + radius - origin.y) / cells);
                    if (x1 < 0 || y1 < 0 || x0 >= texWidth || y0 >= texHeight) continue;
                    for (int y = Mathf.Max(0, y0); y <= Mathf.Min(texHeight - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(texWidth - 1, x1); x++)
                    {
                        float wx = origin.x + x * cells + 0.5f, wy = origin.y + y * cells + 0.5f;
                        float d = Mathf.Sqrt((wx - p.x) * (wx - p.x) + (wy - p.y) * (wy - p.y)) / radius;
                        if (d >= 1f) continue;
                        float light = l.intensity * (1f - d * d);
                        int i = x + y * texWidth;
                        var px = pixels[i];
                        // The light lifts the night tint but keeps the season tint
                        float keep = Mathf.Max(season.a, px.a / 255f * (1f - light));
                        px.a = (byte)(keep * 255f);
                        pixels[i] = px;
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
        }

        Color PhaseTint(out float darkness)
        {
            var phase = GameCalendar.Phase;
            switch (phase)
            {
                case DayPhase.Dawn:
                    darkness = dawnTint.a;
                    return dawnTint;
                case DayPhase.Dusk:
                    darkness = duskTint.a;
                    return duskTint;
                case DayPhase.Night:
                    darkness = nightTint.a * (0.7f + 0.3f * GameCalendar.NightDepth);
                    return nightTint;
                default:
                    darkness = 0f;
                    return Color.clear;
            }
        }

        Color SeasonTint()
        {
            Color c;
            switch (GameCalendar.Season)
            {
                // a muted, barely warm brown: the old orange tired the eyes
                case Season.Autumn: ColorUtility.TryParseHtmlString("#B8A08C", out c); break;
                case Season.Winter: ColorUtility.TryParseHtmlString("#C9D3DC", out c); break;
                case Season.Spring: ColorUtility.TryParseHtmlString("#6FA35A", out c); break;
                case Season.Summer: ColorUtility.TryParseHtmlString("#E8D08A", out c); break;
                default: ColorUtility.TryParseHtmlString("#EEF1F4", out c); break;
            }
            c.a = seasonStrength * (GameCalendar.Season == Season.WhiteWinter ? 2.2f : GameCalendar.Season == Season.Autumn ? autumnStrength : 1f);
            float drought = KingOfNothing.World.Weather.WeatherSystem.Instance != null ? KingOfNothing.World.Weather.WeatherSystem.Instance.Drought : 0;
            if (GameCalendar.Season == Season.Summer && drought >= 3)
            {
                float k = Mathf.Clamp01((drought - 2) / 6f);
                c = Color.Lerp(c, droughtTint, k);
                c.a = Mathf.Max(c.a, droughtTint.a * k);
            }
            return c;
        }
    }
}
