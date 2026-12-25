using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Lore;
using KingOfNothing.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The reading screen (Parşömenler 3.2): the paper of the scroll's kind with black ink; the game pauses; a click on
    /// an empty spot (or Esc) closes it and the effects apply. From the Archive a scroll can be read again (no effect).
    /// </summary>
    public class ScrollReaderWindow : MonoBehaviour
    {
        const int WindowId = 0x524541;
        static ScrollReaderWindow instance;

        int number;
        Villager reader;
        InventoryItem item;
        bool replay;
        Rect rect;
        Vector2 scroll;
        GUIStyle title, header, body, window;
        Texture2D paperTex;
        ScrollPaper paperKind = (ScrollPaper)(-1);

        public static bool IsOpen => instance != null && instance.number > 0;

        public static ScrollReaderWindow Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<ScrollReaderWindow>();
            if (instance == null) instance = new GameObject("Scroll Reader").AddComponent<ScrollReaderWindow>();
            return instance;
        }

        /// <summary>Opens a scroll. Without a reader (the Start Letter) the effects go to nobody in particular.</summary>
        public static void Open(int scrollNumber, Villager by, InventoryItem fromInventory, bool again = false)
        {
            var w = Ensure();
            if (ScrollDatabase.Get(scrollNumber) == null) return;
            w.number = scrollNumber;
            w.reader = by;
            w.item = fromInventory;
            w.replay = again;
            w.scroll = Vector2.zero;
            // the click that opened it (from the Archive, the book or the inventory) must not close it again: the Input
            // System reports that press a frame after the button handled it
            w.openedAt = Time.unscaledTime;
            w.drawn = false;
            TimeControl.OpenReading(w);
        }

        /// <summary>Frame the reader was last closed in (Escape closes only the reader, not the book under it).</summary>
        public static int ClosedFrame { get; private set; } = -1;

        void Close()
        {
            int n = number;
            number = 0;
            ClosedFrame = Time.frameCount;
            TimeControl.CloseReading(this);
            if (replay) return;
            if (item != null) ScrollEffects.FinishReading(reader, item);
            else ScrollEffects.Apply(n, reader);
        }

        void OnDestroy() => TimeControl.CloseReading(this);

        void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) Close();
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var p = mouse.position.ReadValue();
                var gui = new Vector2(p.x, Screen.height - p.y);
                // the Start Letter stays until it is closed on purpose (Kapat / Esc / Space)
                bool startLetter = number == 1 && reader == null && !replay;
                bool settled = drawn && Time.unscaledTime - openedAt > 0.4f;
                if (settled && !rect.Contains(gui) && !startLetter) Close();
            }
        }

        void Styles(ScrollPaper paper)
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                KingOfNothing.Utilities.UiText.Fix(title);
                header = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                KingOfNothing.Utilities.UiText.Fix(header);
                body = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, richText = false };
                KingOfNothing.Utilities.UiText.Fix(body);
                foreach (var s in new[] { title, header, body }) { s.normal.textColor = PaperUi.InkColor; KingOfNothing.Utilities.UiText.Fix(s); }
            }
            if (paper == paperKind && window != null) return;
            paperKind = paper;
            var fill = paper == ScrollPaper.Unworn ? new Color(0.953f, 0.914f, 0.824f) : paper == ScrollPaper.Written ? new Color(0.89f, 0.827f, 0.659f) : new Color(0.749f, 0.655f, 0.478f);
            paperTex = new Texture2D(8, 8) { hideFlags = HideFlags.DontSave };
            var px = new Color[64];
            for (int i = 0; i < 64; i++) px[i] = (i % 8 == 0 || i % 8 == 7 || i < 8 || i >= 56) ? fill * 0.75f : fill;
            paperTex.SetPixels(px);
            paperTex.Apply();
            window = new GUIStyle(GUI.skin.window) { padding = new RectOffset(28, 28, 24, 20), border = new RectOffset(2, 2, 2, 2) };
            foreach (var st in new[] { window.normal, window.onNormal, window.focused, window.onFocused, window.active, window.onActive, window.hover, window.onHover })
            {
                st.background = paperTex;
                st.textColor = PaperUi.InkColor;
            }
        }

        const int ReaderWindowId = 0x524452;

        void OnGUI()
        {
            if (!IsOpen) return;
            var info = ScrollDatabase.Get(number);
            if (info == null) return;
            Styles(info.Paper);
            float w = Mathf.Min(640f, Screen.width - 80f), h = Mathf.Min(620f, Screen.height - 80f);
            rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.depth = -50;
            // a window of its own, always in front: the Archive and the character book are windows too, and a plain
            // box would be drawn behind them
            GUI.Window(ReaderWindowId, rect, DrawPage, GUIContent.none, window);
            if (Event.current.type == EventType.Repaint) drawn = true;
            GUI.BringWindowToFront(ReaderWindowId);
            ScreenUi.Block(new Rect(0f, 0f, Screen.width, Screen.height));
        }

        void DrawPage(int id)
        {
            var info = ScrollDatabase.Get(number);
            if (info == null) return;
            GUILayout.BeginArea(new Rect(28f, 20f, rect.width - 56f, rect.height - 40f));
            // the First Silence: written, but nothing can be seen on it
            if (info.Number != ScrollDatabase.FirstSilence)
            {
                GUILayout.Label(info.Title, title);
                if (!string.IsNullOrEmpty(info.Header) && info.Header != info.Title) GUILayout.Label(info.Header, header);
                GUILayout.Space(10f);
                scroll = GUILayout.BeginScrollView(scroll);
                GUILayout.Label(info.Text, body);
                GUILayout.EndScrollView();
                GUILayout.Space(6f);
                GUILayout.Label($"No. {info.Number}", header);
            }
            else GUILayout.FlexibleSpace();
            if (GUILayout.Button("Kapat", PaperUi.Button)) closeRequested = true;
            GUILayout.EndArea();
        }

        bool closeRequested;
        float openedAt;
        bool drawn;

        void LateUpdate()
        {
            if (!closeRequested) return;
            closeRequested = false;
            if (IsOpen) Close();
        }
    }

    /// <summary>
    /// The Archive (Arşiv; pauses the game): the scrolls by category (unknown ones: "Adı henüz söylenmedi."), the
    /// Gifts of the Gods, the goblins met (their decoded cards), the Universe Lore entries the scrolls opened, the
    /// creatures, the places marked and the rules learned, and the kingdom's standing with the merchants.
    /// </summary>
    public class ArchiveWindow : MonoBehaviour
    {
        const int WindowId = 0x415243;
        static ArchiveWindow instance;
        public static bool IsOpen => instance != null && instance.open;

        bool open;
        int tab;
        Vector2 scroll;
        Rect rect = new Rect(0f, 0f, 760f, 10f);
        static readonly string[] Tabs = { "Parşömenler", "Tanrıların Hediyeleri", "Goblinler", "Evren Bilgisi", "Canlılar ve Yerler", "Ekonomi" };

        /// <summary>The Economy tab's lines (the merchants' system writes its standing here).</summary>
        public static System.Func<List<string>> EconomyLines;

        public static ArchiveWindow Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<ArchiveWindow>();
            if (instance == null) instance = new GameObject("Archive").AddComponent<ArchiveWindow>();
            return instance;
        }

        public static void Toggle()
        {
            var w = Ensure();
            w.open = !w.open;
            w.rect.height = 10f;
            if (w.open) TimeControl.OpenReading(w);
            else TimeControl.CloseReading(w);
        }

        void Close()
        {
            open = false;
            TimeControl.CloseReading(this);
        }

        void OnDestroy() => TimeControl.CloseReading(this);

        void Update()
        {
            if (open && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !ScrollReaderWindow.IsOpen) Close();
        }

        void OnGUI()
        {
            if (!open) return;
            rect.x = (Screen.width - rect.width) * 0.5f;
            rect.y = Mathf.Max(30f, (Screen.height - 640f) * 0.5f);
            rect = GUILayout.Window(WindowId, rect, Draw, "Arşiv", PaperUi.PaperWindow, GUILayout.Width(760f));
            ScreenUi.Block(rect);
        }

        void Draw(int id)
        {
            int newTab = GUILayout.Toolbar(tab, Tabs, PaperUi.Button);
            if (newTab != tab)
            {
                tab = newTab;
                scroll = Vector2.zero;
            }
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(520f, Screen.height * 0.6f)));
            switch (tab)
            {
                case 0: DrawScrolls(); break;
                case 1: DrawGifts(); break;
                case 2: DrawGoblins(); break;
                case 3: DrawLore(); break;
                case 4: DrawPlaces(); break;
                default: DrawEconomy(); break;
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Kapat", PaperUi.Button)) Close();
            GUI.DragWindow();
        }

        static void Unknown() => GUILayout.Label("Adı henüz söylenmedi.", PaperUi.InkItalic);

        void DrawScrolls()
        {
            ScrollCategory? current = null;
            for (int n = 1; n <= 73; n++)
            {
                var cat = ScrollDatabase.CategoryOf(n);
                if (current != cat)
                {
                    current = cat;
                    GUILayout.Space(6f);
                    GUILayout.Label(ScrollDatabase.CategoryName(cat), PaperUi.InkBold);
                }
                var info = ScrollDatabase.Get(n);
                if (info == null || !Archive.HasRead(n))
                {
                    Unknown();
                    continue;
                }
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label($"No. {n} — {info.Title}", PaperUi.Ink);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Oku", PaperUi.Button, GUILayout.Width(60f))) ScrollReaderWindow.Open(n, null, null, true);
                }
            }
        }

        void DrawGifts()
        {
            foreach (var g in Gifts.Pool)
            {
                var info = Gifts.Info(g);
                if (info == null || !GoblinKnowledge.ShowsGift(g))
                {
                    Unknown();
                    continue;
                }
                GUILayout.Label(info.Name, PaperUi.InkBold);
                GUILayout.Label(info.Card, PaperUi.Ink);
            }
            GUILayout.Space(8f);
            GUILayout.Label("Kadim Gift'ler", PaperUi.InkBold);
            foreach (var g in new[] { Gift.BottomlessWomb, Gift.OldBlood, Gift.FlutesLullaby, Gift.OwnerOfAllLives })
            {
                var info = Gifts.Info(g);
                if (info == null || !GoblinKnowledge.ShowsGift(g))
                {
                    Unknown();
                    continue;
                }
                GUILayout.Label(info.Name, PaperUi.InkBold);
                GUILayout.Label(info.Card, PaperUi.Ink);
            }
        }

        void DrawGoblins()
        {
            var s = GoblinSettings.Current;
            bool any = false;
            foreach (GoblinType t in System.Enum.GetValues(typeof(GoblinType)))
            {
                if (!GoblinKnowledge.ShowsType(t)) continue;
                any = true;
                var b = s.Stats(t);
                string name = GoblinKnowledge.ShownLayer >= 1 ? b.typeName : GrukCipher.Render(b.typeName, 0f);
                GUILayout.Label(name, PaperUi.InkBold);
                GUILayout.Label($"ZS {b.armorClass} · İsabet +{b.hitBonus} · Can ~{Mathf.RoundToInt(b.health.Average)} · Hasar ~{Mathf.RoundToInt(b.damage.Average)} · {b.interval:0.0#} sn", PaperUi.InkSmall);
            }
            if (!any) Unknown();
        }

        void DrawLore()
        {
            string section = null;
            bool any = false;
            foreach (var e in LoreDatabase.Entries)
            {
                if (!Archive.LoreOpen(e.Title)) continue;
                any = true;
                if (section != e.Section)
                {
                    section = e.Section;
                    GUILayout.Space(6f);
                    GUILayout.Label(section, PaperUi.InkBold);
                }
                GUILayout.Label(e.Title, PaperUi.InkBold);
                GUILayout.Label(e.Text, PaperUi.Ink);
            }
            if (!any) Unknown();
        }

        void DrawPlaces()
        {
            GUILayout.Label("Tanınan canlılar", PaperUi.InkBold);
            if (Archive.Creatures.Count == 0) Unknown();
            foreach (var c in Archive.Creatures) GUILayout.Label(c, PaperUi.Ink);
            GUILayout.Space(6f);
            GUILayout.Label("İşaretli yerler", PaperUi.InkBold);
            if (Archive.Markers.Count == 0) Unknown();
            foreach (var m in Archive.Markers) GUILayout.Label(m.name, PaperUi.Ink);
            GUILayout.Space(6f);
            GUILayout.Label("Öğrenilen kurallar", PaperUi.InkBold);
            if (Archive.Facts.Count == 0) Unknown();
            foreach (var f in Archive.Facts) GUILayout.Label(f, PaperUi.Ink);
        }

        void DrawEconomy()
        {
            var lines = EconomyLines?.Invoke();
            if (lines == null || lines.Count == 0)
            {
                Unknown();
                return;
            }
            foreach (var l in lines) GUILayout.Label(l, PaperUi.Ink);
        }
    }
}
