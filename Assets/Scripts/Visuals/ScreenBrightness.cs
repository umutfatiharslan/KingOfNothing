using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// The brightness setting of the screen (Ayarlar → Parlaklık): a black layer over the whole view, 0 at 100%.
    /// Blindness's fight lowers it. There is no night, season or weather tint in the game.
    /// </summary>
    public class ScreenBrightness : MonoBehaviour
    {
        static ScreenBrightness instance;
        const int SortingOrder = short.MaxValue - 5;

        SpriteRenderer dimmer;
        float brightness = 1f;

        /// <summary>The brightness setting (1 = 100%).</summary>
        public static float Brightness
        {
            get => instance != null ? instance.brightness : 1f;
            set => Ensure().brightness = Mathf.Clamp01(value);
        }

        public static ScreenBrightness Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<ScreenBrightness>();
            if (instance == null) instance = new GameObject("Screen Brightness").AddComponent<ScreenBrightness>();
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
            var go = new GameObject("Dimmer");
            go.transform.SetParent(transform, false);
            dimmer = go.AddComponent<SpriteRenderer>();
            dimmer.sprite = KingOfNothing.Utilities.ProceduralSprites.Square;
            dimmer.sortingOrder = SortingOrder;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            var map = MapData.Instance;
            if (cam == null || map == null || !map.IsReady) return;
            float h = cam.orthographicSize * 2f;
            float w = h * cam.aspect;
            Vector2 c = cam.transform.position;
            dimmer.transform.position = new Vector3(c.x, c.y, 0f);
            dimmer.transform.localScale = new Vector3(w + 4f, h + 4f, 1f);
            float a = Mathf.Clamp01(1f - brightness) * 0.9f;
            dimmer.color = new Color(0f, 0f, 0f, a);
            dimmer.enabled = a > 0.001f;
        }
    }
}
