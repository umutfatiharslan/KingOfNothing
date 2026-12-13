using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>Small helpers for world-space text (placeholder labels, goblin bubbles, name tags).</summary>
    public static class WorldText
    {
        static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        /// <summary>A TextMesh child (the built-in font, drawn above the map objects).</summary>
        public static TextMesh Create(Transform parent, string name, string text, Vector3 localPosition, float characterSize,
            Color color, int sortingOrder, TextAnchor anchor = TextAnchor.LowerCenter, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.anchor = anchor;
            mesh.alignment = TextAlignment.Center;
            mesh.characterSize = characterSize;
            mesh.fontSize = 48;
            mesh.fontStyle = style;
            mesh.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sortingOrder = sortingOrder;
            if (Font != null)
            {
                mesh.font = Font;
                renderer.sharedMaterial = Font.material;
            }
            return mesh;
        }

        /// <summary>Text with a dark shadow copy behind it (readable on any ground).</summary>
        public static TextMesh CreateShadowed(Transform parent, string name, string text, Vector3 localPosition, float characterSize,
            Color color, int sortingOrder, TextAnchor anchor = TextAnchor.LowerCenter, FontStyle style = FontStyle.Normal)
        {
            var main = Create(parent, name, text, localPosition, characterSize, color, sortingOrder, anchor, style);
            Create(main.transform, "Shadow", text, new Vector3(characterSize * 0.4f, -characterSize * 0.4f, 0f), characterSize,
                new Color(0f, 0f, 0f, 0.8f), sortingOrder - 1, anchor, style);
            return main;
        }

        public static void SetText(TextMesh mesh, string text)
        {
            if (mesh == null) return;
            mesh.text = text;
            if (mesh.transform.childCount > 0)
            {
                var shadow = mesh.transform.GetChild(0).GetComponent<TextMesh>();
                if (shadow != null) shadow.text = text;
            }
        }

        public static void SetAlpha(TextMesh mesh, float alpha)
        {
            if (mesh == null) return;
            var c = mesh.color;
            c.a = alpha;
            mesh.color = c;
            if (mesh.transform.childCount > 0)
            {
                var shadow = mesh.transform.GetChild(0).GetComponent<TextMesh>();
                if (shadow != null)
                {
                    var s = shadow.color;
                    s.a = alpha * 0.8f;
                    shadow.color = s;
                }
            }
        }
    }
}
