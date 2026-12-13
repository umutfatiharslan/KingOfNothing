using System.Collections.Generic;
using KingOfNothing.Utilities;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    public enum BubbleStyle
    {
        /// <summary>White bubble with a thin dark frame; only a symbol or an item inside (humans never speak words).</summary>
        Human,
        /// <summary>Green bubble, white bold text: one Gruk word.</summary>
        Goblin,
        /// <summary>Poison green bubble, shaking blood-red word (Last Judgement's "You").</summary>
        LastJudgement,
        /// <summary>Human bubble with broken words (Silence of the Mercy of the God).</summary>
        Silence,
    }

    /// <summary>
    /// Speech bubbles above heads (Köylüler 3.8): soft opening, 2.5 seconds, fading out, no sound, at most five on
    /// screen. Who may speak when (chances, 30-second rest per villager, never in combat) is decided by the caller.
    /// </summary>
    public class SpeechBubble : MonoBehaviour
    {
        public const int SortingOrder = short.MaxValue - 9;
        public const float Seconds = 2.5f;
        public const int MaxOnScreen = 5;

        static readonly List<SpeechBubble> active = new List<SpeechBubble>();

        Transform owner;
        float height;
        float age;
        float life = Seconds;
        SpriteRenderer background, content;
        TextMesh text;
        BubbleStyle style;
        Color backgroundColor = Color.white;
        Vector3 textBase;

        public static int ActiveCount
        {
            get
            {
                active.RemoveAll(b => b == null);
                return active.Count;
            }
        }

        public static bool HasBubble(Transform who)
        {
            foreach (var b in active) if (b != null && b.owner == who) return true;
            return false;
        }

        /// <summary>A symbol / item bubble (placeholder id of a symbol or an item; or a real item sprite).</summary>
        public static SpeechBubble ShowSymbol(Transform owner, float headHeight, string placeholderId, Sprite itemSprite = null)
        {
            var bubble = Create(owner, headHeight, BubbleStyle.Human, 0.62f);
            if (bubble == null) return null;
            var go = new GameObject("Symbol");
            go.transform.SetParent(bubble.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            bubble.content = go.AddComponent<SpriteRenderer>();
            bubble.content.sortingOrder = SortingOrder + 1;
            var entry = PlaceholderCatalog.Current.Get(placeholderId);
            var sprite = itemSprite != null ? itemSprite : entry.HasAsset ? (entry.sprite != null ? entry.sprite : entry.frames[0]) : null;
            if (sprite != null)
            {
                bubble.content.sprite = sprite;
                float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                float s = size > 0f ? 0.3f / size : 1f;
                go.transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                // Placeholder symbol: its coloured square and its name under it
                bubble.content.sprite = ProceduralSprites.Square;
                bubble.content.color = entry.color;
                go.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
                var label = WorldText.Create(bubble.transform, "Symbol Label", entry.displayName, new Vector3(0f, 0.2f, 0f), 0.02f,
                    new Color(0.15f, 0.12f, 0.1f), SortingOrder + 2, TextAnchor.MiddleCenter);
                bubble.text = label;
            }
            return bubble;
        }

        /// <summary>A villager's bubble: one short face (kaomoji) in dark ink on white.</summary>
        public static SpeechBubble ShowFace(Transform owner, float headHeight, string face)
        {
            float width = Mathf.Clamp(0.25f + 0.07f * (face != null ? face.Length : 1), 0.5f, 1.4f);
            var bubble = Create(owner, headHeight, BubbleStyle.Human, width);
            if (bubble == null) return null;
            bubble.text = WorldText.Create(bubble.transform, "Face", face, new Vector3(0f, 0.4f, 0f), 0.035f, new Color(0.15f, 0.12f, 0.1f),
                SortingOrder + 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            bubble.textBase = bubble.text.transform.localPosition;
            return bubble;
        }

        /// <summary>A word bubble (goblins, Last Judgement, Silence).</summary>
        public static SpeechBubble ShowText(Transform owner, float headHeight, string word, BubbleStyle style)
        {
            float width = Mathf.Clamp(0.3f + 0.075f * (word != null ? word.Length : 1), 0.5f, 2.2f);
            var bubble = Create(owner, headHeight, style, width);
            if (bubble == null) return null;
            Color textColor = Color.white;
            if (style == BubbleStyle.LastJudgement) textColor = new Color(0.541f, 0.012f, 0.012f);
            if (style == BubbleStyle.Silence) textColor = new Color(0.12f, 0.1f, 0.09f);
            if (style == BubbleStyle.Silence) word = BreakWord(word);
            bubble.text = WorldText.Create(bubble.transform, "Word", word, new Vector3(0f, 0.4f * 1f, 0f), 0.04f, textColor, SortingOrder + 2,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            bubble.textBase = bubble.text.transform.localPosition;
            return bubble;
        }

        static string BreakWord(string word)
        {
            if (string.IsNullOrEmpty(word)) return word;
            var sb = new System.Text.StringBuilder();
            foreach (char ch in word)
            {
                sb.Append(ch);
                if (Random.value < 0.35f) sb.Append(Random.value < 0.5f ? " " : "-");
            }
            return sb.ToString();
        }

        static SpeechBubble Create(Transform owner, float headHeight, BubbleStyle style, float width)
        {
            if (owner == null) return null;
            active.RemoveAll(b => b == null);
            // One bubble per owner; at most five on screen
            foreach (var b in active)
                if (b != null && b.owner == owner) Destroy(b.gameObject);
            active.RemoveAll(b => b == null || b.owner == owner);
            if (active.Count >= MaxOnScreen) return null;
            var go = new GameObject("Bubble");
            var bubble = go.AddComponent<SpeechBubble>();
            bubble.owner = owner;
            bubble.height = headHeight;
            bubble.style = style;
            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            bubble.background = bg.AddComponent<SpriteRenderer>();
            bubble.background.sprite = ProceduralSprites.Bubble;
            bubble.background.sortingOrder = SortingOrder;
            bg.transform.localScale = new Vector3(width, 0.62f, 1f);
            switch (style)
            {
                case BubbleStyle.Goblin: bubble.backgroundColor = new Color(0.243f, 0.49f, 0.227f); break;
                case BubbleStyle.LastJudgement: bubble.backgroundColor = new Color(0.486f, 0.988f, 0f); break;
                default: bubble.backgroundColor = Color.white; break;
            }
            bubble.background.color = bubble.backgroundColor;
            active.Add(bubble);
            bubble.Place();
            go.transform.localScale = Vector3.one * 0.01f;
            return bubble;
        }

        void Place()
        {
            if (owner == null) return;
            transform.position = owner.position + new Vector3(0f, height, 0f);
        }

        void LateUpdate()
        {
            if (owner == null)
            {
                Destroy(gameObject);
                return;
            }
            // Real seconds, frozen while the game is paused
            if (Time.timeScale > 0f) age += Time.unscaledDeltaTime;
            Place();
            // Soft opening, then fading out
            float open = Mathf.Clamp01(age / 0.2f);
            float fade = Mathf.Clamp01((life - age) / 0.5f);
            float s = Mathf.SmoothStep(0.2f, 1f, open);
            transform.localScale = new Vector3(s, s, 1f);
            float a = fade;
            if (background != null)
            {
                var c = backgroundColor;
                c.a = a;
                background.color = c;
            }
            if (content != null)
            {
                var c = content.color;
                c.a = a;
                content.color = c;
            }
            if (text != null)
            {
                WorldText.SetAlpha(text, a);
                if (style == BubbleStyle.LastJudgement)
                    text.transform.localPosition = textBase + (Vector3)(Random.insideUnitCircle * 0.025f);
            }
            if (age >= life) Destroy(gameObject);
        }

        void OnDestroy() => active.Remove(this);
    }
}
