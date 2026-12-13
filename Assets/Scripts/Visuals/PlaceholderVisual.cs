using KingOfNothing.Utilities;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>
    /// The look of a thing whose asset does not exist yet: a coloured square (its colour label) with its Turkish name
    /// written above it. It only draws; every behaviour lives in the thing's own component, so replacing the square
    /// with the real sprite (assigned in the PlaceholderCatalog) changes nothing else. With a real asset assigned the
    /// sprite (or its animation) is shown and the label disappears.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlaceholderVisual : MonoBehaviour
    {
        string id;
        PlaceholderEntry entry;
        SpriteRenderer square;
        TextMesh label;
        Transform root;
        float scale = 1f;
        Color? colorOverride;
        Color tint = Color.white;
        float alpha = 1f;
        bool dynamicSorting;
        int sortingOffset;
        float frameTime;
        Vector2 groundOffset;

        public string Id => id;
        public PlaceholderEntry Entry => entry;
        public SpriteRenderer Renderer => square;
        public TextMesh Label => label;
        public bool HasRealAsset => entry != null && entry.HasAsset;
        /// <summary>Height of the visible square / sprite in world units.</summary>
        public float Height => entry == null ? 0f : (HasRealAsset && square != null && square.sprite != null
            ? square.sprite.bounds.size.y * entry.spriteScale * scale : entry.size.y * scale);

        /// <summary>Adds (or replaces) the placeholder look of an object.</summary>
        public static PlaceholderVisual Attach(GameObject host, string placeholderId, float scale = 1f, Vector2 localOffset = default,
            bool movesAround = false, int sortingOffset = 0)
        {
            if (host == null) return null;
            var visual = host.GetComponent<PlaceholderVisual>();
            if (visual == null) visual = host.AddComponent<PlaceholderVisual>();
            visual.dynamicSorting = movesAround;
            visual.sortingOffset = sortingOffset;
            visual.groundOffset = localOffset;
            visual.Build(placeholderId, scale);
            return visual;
        }

        void Build(string placeholderId, float newScale)
        {
            id = placeholderId;
            scale = Mathf.Max(0.01f, newScale);
            entry = PlaceholderCatalog.Current.Get(id);
            if (root == null)
            {
                root = new GameObject("Placeholder").transform;
                root.SetParent(transform, false);
                var squareGo = new GameObject("Square");
                squareGo.transform.SetParent(root, false);
                square = squareGo.AddComponent<SpriteRenderer>();
            }
            root.localPosition = groundOffset;
            ApplyLook();
            UpdateSorting();
        }

        /// <summary>Switches to another placeholder id (a field turning from growing to ripe, a lantern blooming...).</summary>
        public void SetId(string placeholderId)
        {
            if (placeholderId == id) return;
            Build(placeholderId, scale);
        }

        public void SetScale(float newScale)
        {
            scale = Mathf.Max(0.01f, newScale);
            ApplyLook();
        }

        /// <summary>Overrides the square's colour (growth stages, withered, snow cover); null = the catalog colour.</summary>
        public void SetColor(Color? color)
        {
            colorOverride = color;
            ApplyColor();
        }

        /// <summary>Multiplied with the colour (states: wet, frozen, pale...).</summary>
        public void SetTint(Color multiply)
        {
            tint = multiply;
            ApplyColor();
        }

        public void SetAlpha(float value)
        {
            alpha = Mathf.Clamp01(value);
            ApplyColor();
            if (label != null) WorldText.SetAlpha(label, alpha);
        }

        public void SetVisible(bool visible)
        {
            if (root != null) root.gameObject.SetActive(visible);
        }

        public void SetLabelVisible(bool visible)
        {
            if (label != null) label.gameObject.SetActive(visible && !HasRealAsset && PlaceholderCatalog.Current.showLabels);
        }

        /// <summary>Label text other than the name (e.g. "Tarla (Tahıl)"). Null = the name.</summary>
        public void SetLabelText(string text)
        {
            if (label != null) WorldText.SetText(label, string.IsNullOrEmpty(text) ? entry.displayName : text);
        }

        void ApplyLook()
        {
            if (square == null) return;
            var catalog = PlaceholderCatalog.Current;
            if (HasRealAsset)
            {
                square.sprite = entry.sprite != null ? entry.sprite : entry.frames[0];
                float s = entry.spriteScale * scale;
                square.transform.localScale = new Vector3(s, s, 1f);
                square.transform.localPosition = Vector3.zero;
                if (label != null) label.gameObject.SetActive(false);
            }
            else
            {
                square.sprite = ProceduralSprites.BottomSquare;
                square.transform.localScale = new Vector3(entry.size.x * scale, entry.size.y * scale, 1f);
                square.transform.localPosition = Vector3.zero;
                if (catalog.showLabels)
                {
                    if (label == null)
                        label = WorldText.CreateShadowed(root, "Label", entry.displayName, Vector3.zero, catalog.labelSize, catalog.labelColor,
                            short.MaxValue - 12);
                    WorldText.SetText(label, entry.displayName);
                    label.transform.localPosition = new Vector3(0f, entry.size.y * scale + 0.04f, 0f);
                    label.gameObject.SetActive(true);
                }
            }
            ApplyColor();
        }

        void ApplyColor()
        {
            if (square == null || entry == null) return;
            var c = HasRealAsset ? Color.white : (colorOverride ?? entry.color);
            c *= tint;
            c.a = (HasRealAsset ? 1f : (colorOverride ?? entry.color).a) * alpha * tint.a;
            square.color = c;
        }

        void Update()
        {
            if (HasRealAsset && entry.frames != null && entry.frames.Length > 1 && square != null)
            {
                frameTime += Time.deltaTime;
                square.sprite = entry.frames[(int)(frameTime * 8f) % entry.frames.Length];
            }
            if (dynamicSorting) UpdateSorting();
        }

        public void UpdateSorting()
        {
            if (square == null) return;
            Vector2 p = transform.position;
            square.sortingOrder = MapSorting.Order(p.x, p.y) + sortingOffset;
        }

        /// <summary>A sprite to show this placeholder inside UI (the real asset or null when it is still a square).</summary>
        public static Sprite UiSprite(string placeholderId)
        {
            var e = PlaceholderCatalog.Current.Get(placeholderId);
            return e.sprite != null ? e.sprite : e.frames != null && e.frames.Length > 0 ? e.frames[0] : null;
        }
    }
}
