using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// The light of a torch: a warm soft glow around it that flickers a little. A torch lying on the ground
    /// (any object whose definition has a light radius) gets it by itself; it burns out after its hours and turns into
    /// its burned item (Torch_Burned).
    /// </summary>
    public class TorchLight : MonoBehaviour
    {
        SpriteRenderer glow;
        float radius;
        Color color;
        float seed;
        WorldObject ground;
        float burnLeftHours = -1f;
        System.Func<int> sorting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            WorldObject.AnyCreated -= OnCreated;
            WorldObject.AnyCreated += OnCreated;
        }

        static void OnCreated(WorldObject o)
        {
            if (o == null || o.Definition == null || o.Definition.LightRadius <= 0f) return;
            var light = Attach(o.gameObject, o.Definition.LightRadius, o.Definition.LightColor, null);
            light.ground = o;
            light.burnLeftHours = o.Definition.BurnsOutHours > 0f ? o.Definition.BurnsOutHours : -1f;
        }

        /// <summary>Adds (or retunes) the glow on an object; <paramref name="order"/> gives the draw order to stay under.</summary>
        public static TorchLight Attach(GameObject host, float radius, Color color, System.Func<int> order)
        {
            var light = host.GetComponent<TorchLight>();
            if (light == null) light = host.AddComponent<TorchLight>();
            light.radius = Mathf.Max(0.1f, radius);
            light.color = color;
            light.sorting = order;
            light.seed = Random.value * 10f;
            if (light.glow == null)
            {
                var go = new GameObject("Torch Glow");
                go.transform.SetParent(host.transform, false);
                go.AddComponent<SpriteEffectMarker>();
                light.glow = go.AddComponent<SpriteRenderer>();
                light.glow.sprite = ProceduralSprites.SoftCircle;
            }
            light.glow.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            return light;
        }

        public void SetVisible(bool on)
        {
            if (glow != null) glow.enabled = on;
        }

        void LateUpdate()
        {
            if (glow == null) return;
            // a soft flicker
            float t = Time.time * 7f + seed;
            float flicker = 1f + Mathf.Sin(t) * 0.04f + Mathf.Sin(t * 2.3f) * 0.03f;
            float size = radius * 2f * flicker;
            var parentScale = transform.lossyScale;
            glow.transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)), size / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
            var c = color;
            c.a = color.a * (0.9f + Mathf.Sin(t * 1.7f) * 0.1f);
            glow.color = c;
            Vector2 p = transform.position;
            glow.sortingOrder = sorting != null ? sorting() - 1 : MapSorting.Order(p.x, p.y) - 2;
            if (ground != null) glow.enabled = !FogOfWar.IsHidden(p);
            BurnOnGround();
        }

        /// <summary>A torch on the ground burns down and becomes a burned torch.</summary>
        void BurnOnGround()
        {
            if (ground == null || burnLeftHours < 0f || ground.IsCarried) return;
            burnLeftHours -= GameClock.HoursFromSeconds(Time.deltaTime);
            if (burnLeftHours > 0f) return;
            burnLeftHours = -1f;
            var burnt = ground.Definition != null ? ground.Definition.BurntInto : null;
            var map = MapData.Instance;
            var cell = ground.Cell;
            int amount = Mathf.Max(1, ground.Amount);
            ground.Remove();
            if (burnt != null && map != null && map.IsReady)
                WorldObjectFactory.Create(burnt, cell, Vector2.zero, null, map, configure: o => o.Amount = amount);
        }
    }

    /// <summary>A lit torch in a villager's hand: its burning picture at the hand and its light around him.</summary>
    public class HeldTorch : MonoBehaviour
    {
        SpriteRenderer flame;
        Sprite[] frames;
        Unit unit;
        TorchLight glow;
        Vector2 offset;
        float animTime;

        public static void Show(Component owner, SpawnableDefinition torch, Vector2 handOffset, float height)
        {
            if (owner == null || torch == null) return;
            var h = owner.GetComponent<HeldTorch>();
            if (h == null) h = owner.gameObject.AddComponent<HeldTorch>();
            h.Set(torch, handOffset, height);
        }

        public static void Hide(Component owner)
        {
            var h = owner != null ? owner.GetComponent<HeldTorch>() : null;
            if (h == null) return;
            if (h.flame != null) Destroy(h.flame.gameObject);
            if (h.glow != null)
            {
                foreach (Transform child in h.transform)
                    if (child.name == "Torch Glow") Destroy(child.gameObject);
                Destroy(h.glow);
            }
            Destroy(h);
        }

        void Set(SpawnableDefinition torch, Vector2 handOffset, float height)
        {
            unit = GetComponent<Unit>();
            frames = torch.Frames;
            offset = handOffset;
            if (flame == null)
            {
                var go = new GameObject("Held Torch");
                go.transform.SetParent(transform, false);
                flame = go.AddComponent<SpriteRenderer>();
            }
            var first = frames != null && frames.Length > 0 ? frames[0] : null;
            flame.sprite = first;
            float h = first != null ? first.bounds.size.y : 1f;
            float k = h > 0.0001f ? height / h : 1f;
            flame.transform.localScale = new Vector3(k, k, 1f);
            glow = TorchLight.Attach(gameObject, torch.LightRadius, torch.LightColor, () => unit != null ? unit.SortingOrder : 0);
        }

        void LateUpdate()
        {
            if (flame == null) return;
            var body = unit != null ? unit.Body : null;
            bool left = body != null && body.flipX;
            flame.transform.localPosition = new Vector3(left ? -offset.x : offset.x, offset.y, 0f);
            flame.flipX = left;
            flame.sortingOrder = (unit != null ? unit.SortingOrder : 0) + 2;
            bool visible = body == null || body.enabled;
            flame.enabled = visible;
            if (glow != null) glow.SetVisible(visible);
            if (frames != null && frames.Length > 1)
            {
                animTime += Time.deltaTime;
                flame.sprite = frames[(int)(animTime * 10f) % frames.Length];
            }
        }
    }
}
