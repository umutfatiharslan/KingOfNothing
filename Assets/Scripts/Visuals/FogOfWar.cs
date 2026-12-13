using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// Fog of war (Harita ve Dünya): unexplored land is covered by clouds (Tiny Swords cloud sprites over a soft cloud
    /// coloured sheet); the player's characters reveal the land around them while they walk and the clouds there melt
    /// away; some scrolls reveal remote places. In the Purple Crowned Plain the fog closes again behind the characters.
    /// On in the default mode; the developer panel can hide it. The explored state is saved.
    /// </summary>
    public class FogOfWar : MonoBehaviour
    {
        public const int SortingOrder = short.MaxValue - 6;

        static FogOfWar instance;

        [Tooltip("Cells revealed around a walking character / around a tower.")]
        public float sightRadius = 9f;
        public float towerSightRadius = 14f;
        [Tooltip("Cells per fog texel (2 = 900x400 texels for the 1800x800 map).")]
        [Range(1, 4)] public int texelCells = 2;
        [Tooltip("Seconds between two reveal passes.")]
        [Min(0.05f)] public float revealInterval = 0.25f;
        [Tooltip("Colour of the sheet under the clouds (unexplored land).")]
        public Color fogColor = new Color(0.84f, 0.88f, 0.93f, 1f);
        [Tooltip("Distance between two clouds (cells) and the width of one cloud (cells).")]
        public float cloudSpacing = 16f;
        public float cloudWidth = 30f;
        [Tooltip("Seconds a cloud takes to melt away once the land under it is explored.")]
        public float cloudFadeSeconds = 1.5f;

        sealed class Cloud
        {
            public SpriteRenderer renderer;
            public Vector2 point;
            public Vector2 half;
            public float alpha = 1f;
            public bool melting;
        }

        readonly List<Cloud> cloudList = new List<Cloud>();
        Transform cloudLayer;
        bool cloudsBuilt;

        Texture2D texture;
        SpriteRenderer fogRenderer;
        Color32[] pixels;
        bool[] explored;
        int width, height;
        float nextReveal;
        bool dirty;
        bool hiddenByDeveloper;
        readonly List<RectInt> closingAreas = new List<RectInt>();
        readonly List<Func<Vector2, float>> revealers = new List<Func<Vector2, float>>();

        public static FogOfWar Instance => instance;
        /// <summary>The developer panel's switch (the fog still records what was explored).</summary>
        public static bool HiddenByDeveloper
        {
            get => instance != null && instance.hiddenByDeveloper;
            set
            {
                if (instance == null) return;
                instance.hiddenByDeveloper = value;
                instance.ApplyVisibility();
            }
        }

        /// <summary>Called by every reveal pass with the points that reveal (characters, towers).</summary>
        public static event Action<List<(Vector2 point, float radius)>> CollectRevealers;

        public static FogOfWar Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<FogOfWar>();
            if (instance == null) instance = new GameObject("Fog of War").AddComponent<FogOfWar>();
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
            var go = new GameObject("Fog");
            go.transform.SetParent(transform, false);
            fogRenderer = go.AddComponent<SpriteRenderer>();
            fogRenderer.sortingOrder = SortingOrder;
            KingOfNothing.Core.GameModeManager.ModeChanged += OnModeChanged;
        }

        void OnDestroy()
        {
            KingOfNothing.Core.GameModeManager.ModeChanged -= OnModeChanged;
            if (instance == this) instance = null;
            if (texture != null) Destroy(texture);
        }

        void OnModeChanged(GameMode mode) => ApplyVisibility();

        void ApplyVisibility()
        {
            bool hidden = HiddenNow;
            if (fogRenderer != null) fogRenderer.enabled = !hidden;
            if (cloudLayer != null) cloudLayer.gameObject.SetActive(!hidden);
        }

        // ------------------------------------------------------------------ clouds

        void DestroyClouds()
        {
            if (cloudLayer != null) Destroy(cloudLayer.gameObject);
            cloudLayer = null;
            cloudList.Clear();
            cloudsBuilt = false;
        }

        /// <summary>One cloud on every grid point that is still unexplored (random sprite, size and jitter).</summary>
        void BuildClouds()
        {
            cloudsBuilt = true;
            var sprites = EffectLibrary.Current.clouds;
            var map = MapData.Instance;
            if (sprites == null || sprites.Length == 0 || map == null) return;
            cloudLayer = new GameObject("Clouds").transform;
            cloudLayer.SetParent(transform, false);
            var rng = new System.Random(1234);
            float spacing = Mathf.Max(4f, cloudSpacing);
            for (float y = spacing * 0.5f; y < map.Height; y += spacing)
            for (float x = spacing * 0.5f; x < map.Width; x += spacing)
            {
                var p = new Vector2(x + (float)(rng.NextDouble() - 0.5) * spacing * 0.6f, y + (float)(rng.NextDouble() - 0.5) * spacing * 0.6f);
                if (IsExplored(p)) continue;
                var sprite = sprites[rng.Next(sprites.Length)];
                if (sprite == null) continue;
                var go = new GameObject("Cloud");
                go.transform.SetParent(cloudLayer, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprite;
                r.sortingOrder = SortingOrder + 1;
                r.flipX = rng.Next(2) == 0;
                float w = Mathf.Max(0.01f, sprite.bounds.size.x);
                float scale = cloudWidth * (0.8f + (float)rng.NextDouble() * 0.5f) / w;
                go.transform.localScale = new Vector3(scale, scale, 1f);
                go.transform.position = new Vector3(p.x, p.y, 0f);
                var size = sprite.bounds.size * scale;
                cloudList.Add(new Cloud { renderer = r, point = p, half = new Vector2(size.x * 0.35f, size.y * 0.35f) });
            }
            ApplyVisibility();
        }

        /// <summary>Clouds over explored land melt away (checked at their middle and four inner points).</summary>
        void UpdateClouds()
        {
            if (cloudLayer == null) return;
            // a slow drift of the whole sky
            cloudLayer.position = new Vector3(Mathf.Sin(Time.unscaledTime * 0.05f) * 0.8f, Mathf.Cos(Time.unscaledTime * 0.037f) * 0.4f, 0f);
            float dt = Time.unscaledDeltaTime;
            for (int i = cloudList.Count - 1; i >= 0; i--)
            {
                var c = cloudList[i];
                if (!c.melting) continue;
                c.alpha -= dt / Mathf.Max(0.05f, cloudFadeSeconds);
                if (c.alpha <= 0f)
                {
                    if (c.renderer != null) Destroy(c.renderer.gameObject);
                    cloudList.RemoveAt(i);
                    continue;
                }
                if (c.renderer != null)
                {
                    var col = c.renderer.color;
                    col.a = c.alpha;
                    c.renderer.color = col;
                }
            }
        }

        void CheckClouds()
        {
            foreach (var c in cloudList)
            {
                if (c.melting) continue;
                if (IsExplored(c.point) || IsExplored(c.point + new Vector2(c.half.x, 0f)) || IsExplored(c.point - new Vector2(c.half.x, 0f))
                    || IsExplored(c.point + new Vector2(0f, c.half.y)) || IsExplored(c.point - new Vector2(0f, c.half.y)))
                    c.melting = true;
            }
        }

        bool EnsureTexture()
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return false;
            int w = Mathf.CeilToInt(map.Width / (float)texelCells), h = Mathf.CeilToInt(map.Height / (float)texelCells);
            if (texture != null && w == width && h == height) return true;
            width = w;
            height = h;
            if (texture != null) Destroy(texture);
            texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            pixels = new Color32[width * height];
            if (explored == null || explored.Length != width * height) explored = new bool[width * height];
            Color32 fog = fogColor;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = explored[i] ? new Color32(fog.r, fog.g, fog.b, 0) : fog;
            texture.SetPixels32(pixels);
            texture.Apply(false);
            fogRenderer.sprite = Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.zero, 1f / texelCells);
            fogRenderer.transform.position = Vector3.zero;
            ApplyVisibility();
            return true;
        }

        void Update()
        {
            if (!EnsureTexture()) return;
            if (!cloudsBuilt) BuildClouds();
            if (Time.unscaledTime >= nextReveal)
            {
                nextReveal = Time.unscaledTime + revealInterval;
                RevealPass();
                CheckClouds();
            }
            UpdateClouds();
            if (dirty)
            {
                dirty = false;
                texture.SetPixels32(pixels);
                texture.Apply(false);
            }
        }

        readonly List<(Vector2 point, float radius)> points = new List<(Vector2, float)>();

        /// <summary>A place that limits how far characters see (the Purple Crowned Plain: 4 cells), or null.</summary>
        public static Func<Vector2, float?> SightLimit;

        void RevealPass()
        {
            points.Clear();
            // The player's characters (a tower lets its archer see farther; inside a building nobody looks out)
            foreach (var v in KingOfNothing.Characters.Villager.All)
            {
                if (v == null || v.IsDead || v.Movement == null) continue;
                var u = v.Movement;
                float r = u.IsPerched ? towerSightRadius : u.IsHidden ? 0f : sightRadius;
                if (r <= 0f) continue;
                var limit = SightLimit?.Invoke(v.GroundPoint);
                if (limit.HasValue) r = Mathf.Min(r, limit.Value);
                points.Add((v.GroundPoint, r));
            }
            CollectRevealers?.Invoke(points);
            // Areas where the fog closes again: re-cover cells no character sees now
            foreach (var area in closingAreas)
            {
                for (int y = area.yMin / texelCells; y <= area.yMax / texelCells; y++)
                for (int x = area.xMin / texelCells; x <= area.xMax / texelCells; x++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    int i = x + y * width;
                    if (!explored[i]) continue;
                    Vector2 world = new Vector2((x + 0.5f) * texelCells, (y + 0.5f) * texelCells);
                    bool seen = false;
                    foreach (var p in points)
                        if ((p.point - world).sqrMagnitude <= p.radius * p.radius) { seen = true; break; }
                    if (seen) continue;
                    explored[i] = false;
                    var c = pixels[i];
                    c.a = 255;
                    pixels[i] = c;
                    dirty = true;
                }
            }
            foreach (var p in points) RevealCircle(p.point, p.radius);
        }

        void RevealCircle(Vector2 center, float radius)
        {
            float r = radius / texelCells;
            float cx = center.x / texelCells, cy = center.y / texelCells;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r)), x1 = Mathf.Min(width - 1, Mathf.CeilToInt(cx + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r)), y1 = Mathf.Min(height - 1, Mathf.CeilToInt(cy + r));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy > r2) continue;
                int i = x + y * width;
                if (explored[i]) continue;
                explored[i] = true;
                var c = pixels[i];
                c.a = 0;
                pixels[i] = c;
                dirty = true;
            }
        }

        /// <summary>Reveals a remote place (Traveller's Note scrolls, Map scrolls).</summary>
        public static void Reveal(Vector2 center, float radius)
        {
            var fog = Ensure();
            if (!fog.EnsureTexture()) return;
            fog.RevealCircle(center, radius);
        }

        /// <summary>Has the player's side ever seen this cell? (True everywhere when there is no fog yet.)</summary>
        public static bool IsExplored(Vector2 point)
        {
            if (instance == null || instance.explored == null || instance.width == 0) return true;
            int x = Mathf.FloorToInt(point.x / instance.texelCells), y = Mathf.FloorToInt(point.y / instance.texelCells);
            if (x < 0 || y < 0 || x >= instance.width || y >= instance.height) return false;
            return instance.explored[x + y * instance.width];
        }

        /// <summary>Hidden from the player: unexplored and the fog is shown (developer view sees everything).</summary>
        public static bool IsHidden(Vector2 point) => instance != null && !instance.HiddenNow && !IsExplored(point);

        /// <summary>The developer's switch works only in developer mode: the default mode always has its fog.</summary>
        bool HiddenNow => hiddenByDeveloper && KingOfNothing.Core.GameModeManager.IsDeveloperMode;

        /// <summary>The fog closes again behind the characters inside this area (Purple Crowned Plain).</summary>
        public static void AddClosingArea(RectInt area)
        {
            var fog = Ensure();
            if (!fog.closingAreas.Contains(area)) fog.closingAreas.Add(area);
        }

        public static void ClearClosingAreas()
        {
            if (instance != null) instance.closingAreas.Clear();
        }

        // ------------------------------------------------------------------ save (bit string, run-length encoded)

        public static string Save()
        {
            if (instance == null || instance.explored == null) return "";
            var e = instance.explored;
            var sb = new System.Text.StringBuilder();
            sb.Append(instance.width).Append('x').Append(instance.height).Append(':');
            bool current = false;
            int run = 0;
            for (int i = 0; i < e.Length; i++)
            {
                if (e[i] == current) { run++; continue; }
                sb.Append(run).Append(',');
                current = e[i];
                run = 1;
            }
            sb.Append(run);
            return sb.ToString();
        }

        public static void Load(string data)
        {
            var fog = Ensure();
            if (string.IsNullOrEmpty(data)) return;
            int colon = data.IndexOf(':');
            if (colon < 0) return;
            var size = data.Substring(0, colon).Split('x');
            if (size.Length != 2 || !int.TryParse(size[0], out int w) || !int.TryParse(size[1], out int h)) return;
            var e = new bool[w * h];
            bool current = false;
            int index = 0;
            foreach (var part in data.Substring(colon + 1).Split(','))
            {
                if (!int.TryParse(part, out int run)) continue;
                for (int i = 0; i < run && index < e.Length; i++) e[index++] = current;
                current = !current;
            }
            fog.explored = e;
            fog.DestroyClouds();
            fog.width = 0; // rebuild the texture with the loaded state
            if (fog.texture != null) Destroy(fog.texture);
            fog.texture = null;
            fog.EnsureTexture();
        }

        /// <summary>Covers everything again (new game).</summary>
        public static void ResetAll()
        {
            var fog = Ensure();
            fog.explored = null;
            fog.DestroyClouds();
            fog.width = 0;
            if (fog.texture != null) Destroy(fog.texture);
            fog.texture = null;
            fog.closingAreas.Clear();
        }
    }
}
