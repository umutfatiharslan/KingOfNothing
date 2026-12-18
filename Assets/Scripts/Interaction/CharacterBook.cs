using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Utilities;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The character book drawn with the Paper UI pack: the book lies open on a desk (each character has his own desk
    /// and keeps the page he was left open on). The left page: name ribbon, portrait, bars, inventory and orders. The
    /// right page has three bookmarks: "Özellikler" (stats, titles), "Parşömenler" (every scroll he has read, kept
    /// for good and readable again) and "Günlük" (empty for now). Drawn in book units and scaled to the screen.
    /// </summary>
    public partial class CharacterWindows
    {
        const float DeskWidth = 1344f, DeskHeight = 980f;
        static readonly Rect LeftPage = new Rect(56f, 110f, 604f, 820f);
        static readonly Rect RightPage = new Rect(684f, 110f, 604f, 820f);
        static readonly string[] PageNames = { "Özellikler", "Parşömenler", "Günlük" };

        /// <summary>The open page and scroll positions of one character's book.</summary>
        sealed class BookState
        {
            public int page;
            public Vector2 left, right;
        }

        readonly Dictionary<Villager, BookState> bookStates = new Dictionary<Villager, BookState>();
        GUIStyle ribbonText, tabText, pageTitle;

        /// <summary>Drops the remembered pages of characters who are gone.</summary>
        void ForgetGoneBooks()
        {
            var gone = new List<Villager>();
            foreach (var k in bookStates.Keys) if (k == null) gone.Add(k);
            foreach (var k in gone) bookStates.Remove(k);
        }

        BookState StateOf(Villager v)
        {
            if (!bookStates.TryGetValue(v, out var st))
            {
                st = new BookState();
                bookStates[v] = st;
            }
            return st;
        }

        void BookStyles()
        {
            if (ribbonText != null) return;
            ribbonText = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleCenter, fontSize = 22, clipping = TextClipping.Clip };
            UiText.Fix(ribbonText);
            tabText = new GUIStyle(PaperUi.InkBold) { alignment = TextAnchor.MiddleCenter, fontSize = 13, clipping = TextClipping.Overflow };
            UiText.Fix(tabText);
            pageTitle = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
            UiText.Fix(pageTitle);
        }

        /// <summary>Draws the open book of the shown character (called from OnGUI).</summary>
        void DrawBookSpread()
        {
            var v = book;
            if (v == null) return;
            BookStyles();
            var skin = CharacterSettings.Current.book ?? new BookSkin();
            float s = Mathf.Min(Screen.width * 0.97f / DeskWidth, Screen.height * 0.95f / DeskHeight);
            var origin = new Vector2((Screen.width - DeskWidth * s) * 0.5f, (Screen.height - DeskHeight * s) * 0.5f);
            ScreenUi.Block(new Rect(origin.x, origin.y, DeskWidth * s, DeskHeight * s));
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(origin.x, origin.y, 0f), Quaternion.identity, new Vector3(s, s, 1f));
            try
            {
                var st = StateOf(v);
                DrawDesk(skin, v);
                DrawBookmarks(skin, st);
                DrawPage(skin, LeftPage);
                DrawPage(skin, RightPage);
                DrawRibbon(skin, v);
                DrawLeftPage(v, st, skin);
                DrawRightPage(v, st, skin);
                DrawTooltip();
            }
            finally
            {
                GUI.matrix = oldMatrix;
            }
        }

        // ------------------------------------------------------------------ the paper

        static void DrawDesk(BookSkin skin, Villager v)
        {
            var r = new Rect(0f, 0f, DeskWidth, DeskHeight);
            if (skin.desks != null && skin.desks.Length > 0)
            {
                // the same desk for the same character
                int i = Mathf.Abs((v.FullName ?? "").GetHashCode()) % skin.desks.Length;
                var t = skin.desks[i] != null ? skin.desks[i] : skin.desks[0];
                if (t != null)
                {
                    GUI.DrawTexture(r, t, ScaleMode.StretchToFill);
                    return;
                }
            }
            PaperUi.Fill(r, new Color(0.77f, 0.48f, 0.33f));
        }

        static void DrawPage(BookSkin skin, Rect r)
        {
            if (skin.page == null)
            {
                PaperUi.Fill(r, PaperUi.Paper);
                return;
            }
            NineSlice(r, skin.page, skin.pageBorder, skin.pixelScale);
        }

        /// <summary>A picture with fixed corners and edges (texels at the given scale) and a stretched middle.</summary>
        static void NineSlice(Rect r, Texture2D t, int border, float scale)
        {
            float w = t.width, h = t.height, b = Mathf.Clamp(border, 0, Mathf.Min(t.width, t.height) / 2);
            float bs = b * scale;
            float[] sx = { 0f, b, w - b, w }, dx = { r.x, r.x + bs, r.xMax - bs, r.xMax };
            float[] sy = { 0f, b, h - b, h }, dy = { r.y, r.y + bs, r.yMax - bs, r.yMax };
            for (int ix = 0; ix < 3; ix++)
            for (int iy = 0; iy < 3; iy++)
            {
                var dest = new Rect(dx[ix], dy[iy], dx[ix + 1] - dx[ix], dy[iy + 1] - dy[iy]);
                if (dest.width <= 0f || dest.height <= 0f) continue;
                // texture coordinates start at the bottom
                var uv = new Rect(sx[ix] / w, 1f - sy[iy + 1] / h, (sx[ix + 1] - sx[ix]) / w, (sy[iy + 1] - sy[iy]) / h);
                GUI.DrawTextureWithTexCoords(dest, t, uv);
            }
        }

        void DrawRibbon(BookSkin skin, Villager v)
        {
            float scale = 1.25f;
            float w = skin.ribbon != null ? skin.ribbon.width * scale : 560f, h = skin.ribbon != null ? skin.ribbon.height * scale : 160f;
            var r = new Rect(LeftPage.center.x - w * 0.5f, 40f, w, h);
            if (skin.ribbon != null) GUI.DrawTexture(r, skin.ribbon, ScaleMode.StretchToFill);
            else PaperUi.Fill(new Rect(r.x + 60f, r.y + 30f, r.width - 120f, 70f), PaperUi.PaperDark);
            // the band of the ribbon (texels 25-80 of 128 in height, 63-385 of 448 in width)
            var band = new Rect(r.x + w * 63f / 448f, r.y + h * 28f / 128f, w * 322f / 448f, h * 49f / 128f);
            GUI.Label(band, v.FullName, ribbonText);
        }

        void DrawBookmarks(BookSkin skin, BookState st)
        {
            const float scale = 2f;
            float w = skin.tab != null ? skin.tab.width * scale : 160f, h = skin.tab != null ? skin.tab.height * scale : 64f;
            for (int i = 0; i < PageNames.Length; i++)
            {
                bool open = st.page == i;
                var r = new Rect(RightPage.x + 24f + i * (w + 12f), RightPage.y - h + 14f - (open ? 8f : 0f), w, h);
                var tex = open && skin.tabActive != null ? skin.tabActive : skin.tab;
                if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.StretchToFill);
                else PaperUi.Fill(r, open ? PaperUi.PaperDark : PaperUi.Paper);
                // the label sits on the band between the button and the arrows (texels 14-60 of 80)
                var label = new Rect(r.x + w * 14f / 80f, r.y, w * 46f / 80f, r.height - 6f);
                GUI.Label(label, PageNames[i], tabText);
                int page = i;
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Later(() => st.page = page);
            }
        }

        // ------------------------------------------------------------------ left page

        static Rect Inside(Rect page, float top) => new Rect(page.x + 40f, page.y + top, page.width - 80f, page.height - top - 40f);

        void DrawLeftPage(Villager v, BookState st, BookSkin skin)
        {
            GUILayout.BeginArea(Inside(LeftPage, 60f));
            st.left = GUILayout.BeginScrollView(st.left);
            using (new GUILayout.HorizontalScope())
            {
                var r = GUILayoutUtility.GetRect(120f, 120f, GUILayout.Width(120f), GUILayout.Height(120f));
                if (skin.portraitFrame != null) GUI.DrawTexture(r, skin.portraitFrame, ScaleMode.ScaleToFit);
                else PaperUi.Fill(r, PaperUi.PaperDark);
                DrawAvatar(new Rect(r.x + 28f, r.y + 28f, 64f, 64f), v);
                GUILayout.Space(8f);
                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Space(14f);
                    var parts = new List<string> { VillagerRoles.Name(v.Role), $"{v.Identity.age} yaşında" };
                    if (v.IsSlave) parts.Add("Köle");
                    if (v.Origin == VillagerOrigin.Mercenary) parts.Add("Paralı Asker");
                    if (v.Origin == VillagerOrigin.StrayWarrior) parts.Add("Başıboş Savaşçı");
                    GUILayout.Label(string.Join(" · ", parts), PaperUi.InkBold);
                    if (v.IsHired && v.Memory.contractUntilDay > 0)
                        GUILayout.Label($"Anlaşma {Mathf.Max(0, v.Memory.contractUntilDay - GameCalendar.Day)} gün daha sürer.", PaperUi.InkSmall);
                    if (v.Brain != null) GUILayout.Label(v.Brain.Doing, PaperUi.InkSmall);
                    if (v.HasWound) GUILayout.Label("Dönüşüm Yarası: bedeni eskisi gibi değil.", PaperUi.InkItalic);
                    GUILayout.Label(GameCalendar.DateText, PaperUi.InkSmall);
                }
            }
            GUILayout.Space(6f);
            DrawBars(v);
            foreach (var section in BookSections.All)
                if (section.Order < 100 && section.Visible(v)) section.Draw(v);
            GUILayout.Space(6f);
            DrawInventory(v);
            GUILayout.Space(10f);
            DrawOrders(v);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>The orders of the book, three buttons a row.</summary>
        void DrawOrders(Villager v)
        {
            var orders = new List<(GUIContent label, Action run)>();
            orders.Add((new GUIContent("Haritada göster"), () =>
            {
                var target = v;
                CloseBook();
                Focus(target);
            }));
            if (v.Memory.manualHold) orders.Add((new GUIContent("Düzenine dön"), () => v.Brain?.ResumeRoutine()));
            foreach (var a in BookActions.All)
            {
                if (a.Visible != null && !a.Visible(v)) continue;
                var entry = a;
                orders.Add((new GUIContent(entry.Label, entry.Tooltip), () => entry.Run?.Invoke(v)));
            }
            orders.Add((new GUIContent("Kitabı kapat"), CloseBook));
            for (int i = 0; i < orders.Count; i += 3)
            {
                using (new GUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + 3, orders.Count); j++)
                        if (GUILayout.Button(orders[j].label, PaperUi.Button, GUILayout.Width(170f))) Later(orders[j].run);
                    GUILayout.FlexibleSpace();
                }
            }
        }

        // ------------------------------------------------------------------ right page

        void DrawRightPage(Villager v, BookState st, BookSkin skin)
        {
            var area = Inside(RightPage, 40f);
            GUILayout.BeginArea(area);
            GUILayout.Label(PageNames[Mathf.Clamp(st.page, 0, PageNames.Length - 1)], pageTitle);
            GUILayout.Space(4f);
            st.right = GUILayout.BeginScrollView(st.right);
            switch (st.page)
            {
                case 1:
                    DrawReadScrolls(v, skin);
                    break;
                case 2:
                    if (Villager.JournalsWritten) DrawJournal(v);
                    else GUILayout.Label("Bu sayfalar şimdilik boş.", PaperUi.InkItalic);
                    break;
                default:
                    DrawStats(v);
                    foreach (var section in BookSections.All)
                        if (section.Order >= 100 && section.Visible(v)) section.Draw(v);
                    DrawTitles(v);
                    break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        /// <summary>Every scroll this character has read, in the order he read them; each can be read again.</summary>
        void DrawReadScrolls(Villager v, BookSkin skin)
        {
            var read = v.Memory.readScrolls;
            if (read == null || read.Count == 0)
            {
                GUILayout.Label("Henüz hiçbir parşömen okumadı.", PaperUi.InkItalic);
                return;
            }
            GUILayout.Label($"Okuduğu parşömenler ({read.Count})", PaperUi.InkSmall);
            GUILayout.Space(4f);
            foreach (int n in read)
            {
                var info = ScrollDatabase.Get(n);
                if (info == null) continue;
                using (new GUILayout.HorizontalScope())
                {
                    var tick = GUILayoutUtility.GetRect(20f, 20f, GUILayout.Width(20f), GUILayout.Height(20f));
                    if (skin.check != null) GUI.DrawTexture(new Rect(tick.x + 2f, tick.y + 2f, 16f, 16f), skin.check, ScaleMode.ScaleToFit);
                    GUILayout.Label($"No.{n}  {info.Title}", PaperUi.Ink, GUILayout.ExpandWidth(true));
                    int number = n;
                    if (GUILayout.Button("Yeniden oku", PaperUi.Button, GUILayout.Width(110f)))
                        Later(() => ScrollReaderWindow.Open(number, v, null, true));
                }
                GUILayout.Space(2f);
            }
        }
    }
}
