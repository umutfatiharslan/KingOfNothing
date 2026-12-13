using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// Look of the reading screens (character book, scrolls, Archive, Goblin Card, shop): paper backgrounds and ink
    /// (Asset Listesi: paper #F3E9D2, black ink #1F1A17), the bars of the book (all drawn like the satiety bar, in
    /// their own colours) and small helpers. IMGUI only.
    /// </summary>
    public static class PaperUi
    {
        public static readonly Color Paper = new Color(0.953f, 0.914f, 0.824f);
        public static readonly Color PaperDark = new Color(0.86f, 0.8f, 0.68f);
        public static readonly Color InkColor = new Color(0.122f, 0.102f, 0.09f);
        public static readonly Color InkFaded = new Color(0.36f, 0.31f, 0.27f);
        public static readonly Color HealthColor = new Color(0.753f, 0.224f, 0.169f);
        public static readonly Color SatietyColor = new Color(0.788f, 0.541f, 0.239f);
        public static readonly Color MoodColor = new Color(0.306f, 0.604f, 0.416f);
        public static readonly Color ColdColor = new Color(0.29f, 0.565f, 0.851f);
        public static readonly Color HeatColor = new Color(0.851f, 0.325f, 0.31f);
        public static readonly Color MildColor = new Color(0.725f, 0.706f, 0.667f);
        public static readonly Color StatColor = new Color(0.831f, 0.686f, 0.216f);
        public static readonly Color BreathColor = new Color(0.749f, 0.843f, 0.918f);
        public static readonly Color CardFrame = new Color(0.33f, 0.16f, 0.12f);

        static GUIStyle paperWindow, cardWindow, ink, inkBold, inkSmall, inkTitle, inkItalic, inkButton;
        static Texture2D paperTex, cardTex, white;

        public static Texture2D White
        {
            get
            {
                if (white == null)
                {
                    white = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
                    white.SetPixel(0, 0, Color.white);
                    white.Apply();
                }
                return white;
            }
        }

        static Texture2D Make(Color fill, Color border, int edge = 3)
        {
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                t.SetPixel(x, y, x < edge || y < edge || x >= 16 - edge || y >= 16 - edge ? border : fill);
            t.Apply();
            return t;
        }

        public static GUIStyle PaperWindow
        {
            get
            {
                if (paperWindow != null && paperTex != null) return paperWindow;
                paperTex = Make(Paper, new Color(0.55f, 0.45f, 0.32f));
                paperWindow = new GUIStyle(GUI.skin.window)
                {
                    border = new RectOffset(4, 4, 4, 4),
                    padding = new RectOffset(14, 14, 28, 12),
                    contentOffset = new Vector2(0f, -20f),
                    alignment = TextAnchor.UpperCenter,
                    fontStyle = FontStyle.Bold,
                    fontSize = 15,
                };
                foreach (var s in new[] { paperWindow.normal, paperWindow.onNormal, paperWindow.hover, paperWindow.onHover, paperWindow.focused, paperWindow.onFocused, paperWindow.active, paperWindow.onActive })
                {
                    s.background = paperTex;
                    s.textColor = InkColor;
                }
                return paperWindow;
            }
        }

        /// <summary>The Goblin Card: thick, stained, dark reddish brown frame.</summary>
        public static GUIStyle CardWindow
        {
            get
            {
                if (cardWindow != null && cardTex != null) return cardWindow;
                cardTex = Make(new Color(0.88f, 0.82f, 0.7f), CardFrame, 5);
                cardWindow = new GUIStyle(PaperWindow) { border = new RectOffset(6, 6, 6, 6) };
                KingOfNothing.Utilities.UiText.Fix(cardWindow);
                foreach (var s in new[] { cardWindow.normal, cardWindow.onNormal, cardWindow.hover, cardWindow.onHover, cardWindow.focused, cardWindow.onFocused, cardWindow.active, cardWindow.onActive })
                {
                    s.background = cardTex;
                    s.textColor = new Color(0.25f, 0.08f, 0.05f);
                }
                return cardWindow;
            }
        }

        public static GUIStyle Ink
        {
            get
            {
                if (ink == null)
                {
                    ink = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 13 };
                    KingOfNothing.Utilities.UiText.Fix(ink);
                    ink.normal.textColor = PaperUi.InkColor;
                    KingOfNothing.Utilities.UiText.Fix(ink);
                }
                return ink;
            }
        }

        public static GUIStyle InkBold
        {
            get
            {
                if (inkBold == null)
                {
                    inkBold = new GUIStyle(Ink) { fontStyle = FontStyle.Bold };
                    KingOfNothing.Utilities.UiText.Fix(inkBold);
                    inkBold.normal.textColor = PaperUi.InkColor;
                    KingOfNothing.Utilities.UiText.Fix(inkBold);
                }
                return inkBold;
            }
        }

        public static GUIStyle InkSmall
        {
            get
            {
                if (inkSmall == null)
                {
                    inkSmall = new GUIStyle(Ink) { fontSize = 11 };
                    KingOfNothing.Utilities.UiText.Fix(inkSmall);
                    inkSmall.normal.textColor = InkFaded;
                    KingOfNothing.Utilities.UiText.Fix(inkSmall);
                }
                return inkSmall;
            }
        }

        public static GUIStyle InkTitle
        {
            get
            {
                if (inkTitle == null)
                {
                    inkTitle = new GUIStyle(InkBold) { fontSize = 18, alignment = TextAnchor.MiddleLeft };
                    KingOfNothing.Utilities.UiText.Fix(inkTitle);
                    inkTitle.normal.textColor = PaperUi.InkColor;
                    KingOfNothing.Utilities.UiText.Fix(inkTitle);
                }
                return inkTitle;
            }
        }

        /// <summary>Handwriting stand-in (journal, letters): italic ink.</summary>
        public static GUIStyle InkItalic
        {
            get
            {
                if (inkItalic == null)
                {
                    inkItalic = new GUIStyle(Ink) { fontStyle = FontStyle.Italic, fontSize = 13 };
                    KingOfNothing.Utilities.UiText.Fix(inkItalic);
                    inkItalic.normal.textColor = new Color(0.16f, 0.13f, 0.11f);
                    KingOfNothing.Utilities.UiText.Fix(inkItalic);
                }
                return inkItalic;
            }
        }

        public static GUIStyle Button
        {
            get
            {
                if (inkButton == null) inkButton = new GUIStyle(GUI.skin.button) { fontSize = 12 };
                return inkButton;
            }
        }

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }

        /// <summary>A bar like the satiety bar: frame, fill, optional threshold lines, text on top.</summary>
        public static void Bar(Rect r, float share, Color color, string text, float[] lines = null, float alpha = 1f)
        {
            Fill(r, new Color(0.25f, 0.2f, 0.16f, alpha));
            var inner = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
            Fill(inner, new Color(0.45f, 0.4f, 0.34f, alpha));
            var c = color;
            c.a *= alpha;
            Fill(new Rect(inner.x, inner.y, inner.width * Mathf.Clamp01(share), inner.height), c);
            if (lines != null)
                foreach (var l in lines) Fill(new Rect(inner.x + inner.width * l - 1f, inner.y, 2f, inner.height), new Color(0.1f, 0.08f, 0.07f, 0.8f * alpha));
            if (!string.IsNullOrEmpty(text))
            {
                var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11, fontStyle = FontStyle.Bold };
                KingOfNothing.Utilities.UiText.Fix(style);
                style.normal.textColor = Color.white;
                KingOfNothing.Utilities.UiText.Fix(style);
                GUI.Label(r, text, style);
            }
        }

        public static void BarLayout(float share, Color color, string text, float height = 16f, float[] lines = null, float alpha = 1f)
        {
            var r = GUILayoutUtility.GetRect(10f, height, GUILayout.ExpandWidth(true));
            Bar(r, share, color, text, lines, alpha);
        }
    }
}
