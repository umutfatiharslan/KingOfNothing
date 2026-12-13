using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Utilities;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>Rain streaks, snowflakes and White Winter snowstorms over the camera view (code-drawn).</summary>
    public class WeatherVisuals : MonoBehaviour
    {
        sealed class Drop
        {
            public SpriteRenderer Renderer;
            public Vector2 Offset;
            public float Speed;
            public float Drift;
        }

        static WeatherVisuals instance;

        [Tooltip("Drops per 100 square cells of view: rain, snow, snowstorm.")]
        public float rainDensity = 9f;
        public float snowDensity = 6f;
        public float stormDensity = 16f;
        [Min(16)] public int maxDrops = 700;
        public Color rainColor = new Color(0.72f, 0.8f, 0.9f, 0.45f);
        public Color snowColor = new Color(1f, 1f, 1f, 0.85f);

        readonly List<Drop> drops = new List<Drop>();
        int visible;

        public static WeatherVisuals Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<WeatherVisuals>();
            if (instance == null) instance = new GameObject("Weather Visuals").AddComponent<WeatherVisuals>();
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
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var weather = WeatherSystem.Instance;
            if (cam == null) return;
            bool rain = weather != null && weather.IsRaining;
            bool snow = weather != null && weather.IsSnowing;
            bool storm = snow && GameCalendar.Season == Season.WhiteWinter;
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            float density = rain ? rainDensity : storm ? stormDensity : snow ? snowDensity : 0f;
            int wanted = Mathf.Min(maxDrops, Mathf.RoundToInt(w * h / 100f * density));
            while (drops.Count < wanted) drops.Add(NewDrop(w, h));
            visible = wanted;
            Vector2 c = cam.transform.position;
            float dt = Time.deltaTime;
            for (int i = 0; i < drops.Count; i++)
            {
                var d = drops[i];
                bool on = i < visible;
                if (d.Renderer.enabled != on) d.Renderer.enabled = on;
                if (!on) continue;
                if (rain)
                {
                    d.Renderer.sprite = ProceduralSprites.Streak;
                    d.Renderer.color = rainColor;
                    d.Renderer.transform.localScale = new Vector3(0.35f, 0.7f, 1f);
                    d.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, 12f);
                    d.Offset += new Vector2(-0.25f, -1f) * d.Speed * 16f * dt;
                }
                else
                {
                    d.Renderer.sprite = ProceduralSprites.SoftCircle;
                    d.Renderer.color = snowColor;
                    float s = storm ? 0.16f : 0.12f;
                    d.Renderer.transform.localScale = new Vector3(s, s, 1f);
                    d.Renderer.transform.rotation = Quaternion.identity;
                    float wind = storm ? -5f : Mathf.Sin(Time.time * 0.7f + d.Drift * 6f) * 0.6f;
                    d.Offset += new Vector2(wind, -d.Speed * (storm ? 4f : 1.6f)) * dt;
                }
                // Wrap around the view
                if (d.Offset.y < -h / 2f - 1f) d.Offset.y += h + 2f;
                if (d.Offset.x < -w / 2f - 1f) d.Offset.x += w + 2f;
                if (d.Offset.x > w / 2f + 1f) d.Offset.x -= w + 2f;
                d.Renderer.transform.position = new Vector3(c.x + d.Offset.x, c.y + d.Offset.y, 0f);
            }
        }

        Drop NewDrop(float w, float h)
        {
            var go = new GameObject("Drop");
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = LightingOverlay.SortingOrder - 1;
            return new Drop
            {
                Renderer = r,
                Offset = new Vector2(Random.Range(-w / 2f, w / 2f), Random.Range(-h / 2f, h / 2f)),
                Speed = Random.Range(0.8f, 1.2f),
                Drift = Random.value,
            };
        }
    }
}
