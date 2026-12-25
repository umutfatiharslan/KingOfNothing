using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Utilities;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The character book: one paper window (the procedural Paper UI look, no picture pack). On top the portrait,
    /// name, calling and what he is doing; then the bars, the inventory and, in a scroll area, the stats, titles,
    /// the scrolls he has read (each readable again) and the journal; the orders at the bottom. Clicks run in the
    /// next Update (CharacterWindows.Later).
    /// </summary>
    public partial class CharacterWindows
    {
        const int BookId = 0x424F4F;
        Rect bookRect = new Rect(420f, 80f, 620f, 10f);
        Vector2 bookScroll;
        Villager bookShown;

        /// <summary>Nothing to forget any more (the old book kept a page per character).</summary>
        void ForgetGoneBooks() { }

        void DrawBookWindow()
        {
            if (bookShown != book)
            {
                bookShown = book;
                bookRect.height = 10f;
                bookScroll = Vector2.zero;
            }
            bookRect = GUILayout.Window(BookId, bookRect, DrawBook, GameCalendar.DateText, PaperUi.PaperWindow, GUILayout.Width(620f));
            ScreenUi.Block(bookRect);
        }

        void DrawBook(int id)
        {
            var v = book;
            if (v == null) return;
            using (new GUILayout.HorizontalScope())
            {
                var r = GUILayoutUtility.GetRect(72f, 72f, GUILayout.Width(72f), GUILayout.Height(72f));
                PaperUi.Fill(r, PaperUi.PaperDark);
                DrawAvatar(new Rect(r.x + 4f, r.y + 4f, 64f, 64f), v);
                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Label(v.FullName, PaperUi.InkTitle);
                    var parts = new System.Collections.Generic.List<string> { VillagerRoles.Name(v.Role), $"{v.Identity.age} yaşında" };
                    if (v.IsSlave) parts.Add("Köle");
                    if (v.Origin == VillagerOrigin.Mercenary) parts.Add("Paralı Asker");
                    if (v.Origin == VillagerOrigin.StrayWarrior) parts.Add("Başıboş Savaşçı");
                    GUILayout.Label(string.Join(" · ", parts), PaperUi.Ink);
                    if (v.IsHired && v.Memory.contractUntilDay > 0)
                        GUILayout.Label($"Anlaşma {Mathf.Max(0, v.Memory.contractUntilDay - GameCalendar.Day)} gün daha sürer.", PaperUi.InkSmall);
                    if (v.Brain != null) GUILayout.Label(v.Brain.Doing, PaperUi.InkSmall);
                    if (v.HasWound) GUILayout.Label("Dönüşüm Yarası: bedeni eskisi gibi değil.", PaperUi.InkItalic);
                }
            }
            GUILayout.Space(4f);
            DrawBars(v);
            foreach (var section in BookSections.All)
                if (section.Order < 100 && section.Visible(v)) section.Draw(v);
            DrawInventory(v);
            GUILayout.Space(4f);
            bookScroll = GUILayout.BeginScrollView(bookScroll, GUILayout.Height(Mathf.Min(420f, Screen.height * 0.45f)));
            DrawStats(v);
            foreach (var section in BookSections.All)
                if (section.Order >= 100 && section.Visible(v)) section.Draw(v);
            DrawTitles(v);
            DrawReadScrolls(v);
            if (Villager.JournalsWritten) DrawJournal(v);
            GUILayout.EndScrollView();
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Haritada göster", PaperUi.Button))
                {
                    var target = v;
                    Later(() =>
                    {
                        CloseBook();
                        Focus(target);
                    });
                }
                if (v.Memory.manualHold && GUILayout.Button("Düzenine dön", PaperUi.Button)) Later(() => v.Brain?.ResumeRoutine());
                foreach (var a in BookActions.All)
                {
                    if (a.Visible != null && !a.Visible(v)) continue;
                    var entry = a;
                    if (GUILayout.Button(new GUIContent(entry.Label, entry.Tooltip), PaperUi.Button)) Later(() => entry.Run?.Invoke(v));
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Kapat", PaperUi.Button, GUILayout.Width(80f))) Later(CloseBook);
            }
            DrawTooltip();
            GUI.DragWindow();
        }

        /// <summary>Every scroll this character has read, in the order he read them; each can be read again.</summary>
        void DrawReadScrolls(Villager v)
        {
            var read = v.Memory.readScrolls;
            if (read == null || read.Count == 0) return;
            GUILayout.Space(6f);
            GUILayout.Label($"Okuduğu parşömenler ({read.Count})", PaperUi.InkBold);
            foreach (int n in read)
            {
                var info = ScrollDatabase.Get(n);
                if (info == null) continue;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label($"No.{n}  {info.Title}", PaperUi.Ink, GUILayout.ExpandWidth(true));
                    int number = n;
                    if (GUILayout.Button("Yeniden oku", PaperUi.Button, GUILayout.Width(100f)))
                        Later(() => ScrollReaderWindow.Open(number, v, null, true));
                }
            }
        }
    }
}
