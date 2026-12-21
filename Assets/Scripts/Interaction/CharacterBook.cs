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
    /// The character book drawn with the Paper UI pack, laid out like a pocket status book: the book lies open on a
    /// desk (each character has his own desk and keeps the page he was left open on). The left page is the Profile:
    /// a big title, the portrait in a round frame ringed with hearts (his health), his name and calling, a strip of
    /// small facts (clock, day, season, the treasury's gold), the bars, the satchel as round slots and the orders. The
    /// right page has bookmarks on its right edge: "Özellikler" (stats, titles), "Parşömenler" (every scroll he has
    /// read, readable again), "Günlük" and "Konum" (a round map of the land around him with his home). Drawn in book
    /// units and scaled to the screen; the writing is enlarged by BookSkin.contentZoom.
    /// </summary>
    public partial class CharacterWindows
    {
        const float DeskWidth = 1344f, DeskHeight = 980f;
        static readonly Rect LeftPage = new Rect(56f, 110f, 604f, 820f);
        static readonly Rect RightPage = new Rect(684f, 110f, 556f, 820f);
        static readonly string[] PageNames = { "Özellikler", "Parşömenler", "Günlük", "Konum" };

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

        GUIStyle bigTitle, nameText, factText;

        void BookStyles()
        {
            if (ribbonText != null) return;
            ribbonText = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleCenter, fontSize = 28, clipping = TextClipping.Clip };
            UiText.Fix(ribbonText);
            tabText = new GUIStyle(PaperUi.InkBold) { alignment = TextAnchor.MiddleCenter, fontSize = 17, clipping = TextClipping.Overflow };
            UiText.Fix(tabText);
            pageTitle = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
            UiText.Fix(pageTitle);
            bigTitle = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleCenter, fontSize = 30 };
            UiText.Fix(bigTitle);
            nameText = new GUIStyle(PaperUi.InkTitle) { alignment = TextAnchor.MiddleLeft, fontSize = 20, wordWrap = true };
            UiText.Fix(nameText);
            factText = new GUIStyle(PaperUi.InkBold) { alignment = TextAnchor.MiddleLeft, fontSize = 13, clipping = TextClipping.Clip };
            UiText.Fix(factText);
        }

        /// <summary>Draws in a zoomed layout area: everything inside (writing, bars, buttons) is z times bigger.</summary>
        static void Zoomed(Rect area, float z, Action draw)
        {
            z = Mathf.Max(0.5f, z);
            var old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.Scale(new Vector3(z, z, 1f));
            try
            {
                GUILayout.BeginArea(new Rect(area.x / z, area.y / z, area.width / z, area.height / z));
                draw();
                GUILayout.EndArea();
            }
            finally
            {
                GUI.matrix = old;
            }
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

        /// <summary>The bookmarks stand out of the right edge of the right page, one under the other.</summary>
        void DrawBookmarks(BookSkin skin, BookState st)
        {
            const float w = 112f, h = 64f;
            for (int i = 0; i < PageNames.Length; i++)
            {
                bool open = st.page == i;
                var r = new Rect(RightPage.xMax - 14f + (open ? 8f : 0f), RightPage.y + 40f + i * (h + 10f), w, h);
                var tex = open && skin.tabActive != null ? skin.tabActive : skin.tab;
                if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.StretchToFill);
                else PaperUi.Fill(r, open ? PaperUi.PaperDark : PaperUi.Paper);
                GUI.Label(new Rect(r.x + 8f, r.y, r.width - 12f, r.height - 6f), PageNames[i], tabText);
                int page = i;
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Later(() => st.page = page);
            }
        }

        // ------------------------------------------------------------------ left page

        static Rect Inside(Rect page, float top) => new Rect(page.x + 40f, page.y + top, page.width - 80f, page.height - top - 40f);

        static float Zoom(BookSkin skin) => skin != null && skin.contentZoom > 0f ? skin.contentZoom : 1.4f;

        void DrawLeftPage(Villager v, BookState st, BookSkin skin)
        {
            float z = Zoom(skin);
            var area = Inside(LeftPage, 60f);
            Zoomed(area, z, () =>
            {
                float width = area.width / z - 20f;
                st.left = GUILayout.BeginScrollView(st.left);
                GUILayout.Label("Profil", bigTitle);
                GUILayout.Space(4f);
                using (new GUILayout.HorizontalScope())
                {
                    var r = GUILayoutUtility.GetRect(150f, 150f, GUILayout.Width(150f), GUILayout.Height(150f));
                    DrawPortrait(r, v, skin);
                    GUILayout.Space(8f);
                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Space(10f);
                        GUILayout.Label(v.FullName, nameText);
                        var parts = new List<string> { VillagerRoles.Name(v.Role), $"{v.Identity.age} yaşında" };
                        if (v.IsSlave) parts.Add("Köle");
                        if (v.Origin == VillagerOrigin.Mercenary) parts.Add("Paralı Asker");
                        if (v.Origin == VillagerOrigin.StrayWarrior) parts.Add("Başıboş Savaşçı");
                        GUILayout.Label(string.Join(" · ", parts), PaperUi.InkBold);
                        if (v.IsHired && v.Memory.contractUntilDay > 0)
                            GUILayout.Label($"Anlaşma {Mathf.Max(0, v.Memory.contractUntilDay - GameCalendar.Day)} gün daha sürer.", PaperUi.InkSmall);
                        if (v.Brain != null) GUILayout.Label(v.Brain.Doing, PaperUi.Ink);
                        if (v.HasWound) GUILayout.Label("Dönüşüm Yarası: bedeni eskisi gibi değil.", PaperUi.InkItalic);
                    }
                }
                GUILayout.Space(6f);
                DrawFacts(width);
                GUILayout.Space(8f);
                DrawBars(v);
                foreach (var section in BookSections.All)
                    if (section.Order < 100 && section.Visible(v)) section.Draw(v);
                GUILayout.Space(8f);
                DrawInventory(v);
                GUILayout.Space(10f);
                DrawOrders(v, width);
                GUILayout.EndScrollView();
            });
        }

        // ------------------------------------------------------------------ the profile pictures

        static Texture2D heartTex, clockTex, dayTex, coinTex, seasonTex;

        /// <summary>A small pixel picture from rows of characters ('#' ink, 'o' colour, '.' empty).</summary>
        static Texture2D Pixels(string[] rows, Color color)
        {
            int h = rows.Length, w = rows[0].Length;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = rows[h - 1 - y][x];
                t.SetPixel(x, y, c == '#' ? new Color(0.16f, 0.1f, 0.08f) : c == 'o' ? color : c == 'w' ? Color.white : Color.clear);
            }
            t.Apply();
            return t;
        }

        static void EnsureIcons()
        {
            if (heartTex != null) return;
            heartTex = Pixels(new[]
            {
                ".##.##.",
                "#ow#oo#",
                "#ooooo#",
                ".#ooo#.",
                "..#o#..",
                "...#...",
            }, Color.white);
            clockTex = Pixels(new[]
            {
                "..###..",
                ".#ooo#.",
                "#oo#oo#",
                "#oo##o#",
                "#ooooo#",
                ".#ooo#.",
                "..###..",
            }, new Color(0.95f, 0.9f, 0.75f));
            dayTex = Pixels(new[]
            {
                "#######",
                "#ooooo#",
                "#######",
                "#wwwww#",
                "#w#w#w#",
                "#wwwww#",
                "#######",
            }, new Color(0.75f, 0.2f, 0.15f));
            coinTex = Pixels(new[]
            {
                "..###..",
                ".#ooo#.",
                "#oo#oo#",
                "#o#oo##",
                "#oo#oo#",
                ".#ooo#.",
                "..###..",
            }, new Color(0.95f, 0.78f, 0.25f));
            seasonTex = Pixels(new[]
            {
                "...#...",
                "..#o#..",
                ".#ooo#.",
                "#ooooo#",
                ".#ooo#.",
                "..###..",
                "...#...",
            }, new Color(0.35f, 0.65f, 0.3f));
        }

        /// <summary>The portrait in its round frame, ringed with twelve hearts: as many are full as his health allows.</summary>
        static void DrawPortrait(Rect r, Villager v, BookSkin skin)
        {
            EnsureIcons();
            var c = r.center;
            float frame = r.width * 0.68f;
            var inner = new Rect(c.x - frame * 0.5f, c.y - frame * 0.5f, frame, frame);
            if (skin != null && skin.portraitFrame != null) GUI.DrawTexture(inner, skin.portraitFrame, ScaleMode.ScaleToFit);
            else PaperUi.Fill(inner, PaperUi.PaperDark);
            float avatar = frame * 0.55f;
            DrawAvatar(new Rect(c.x - avatar * 0.5f, c.y - avatar * 0.5f, avatar, avatar), v);
            const int hearts = 12;
            float share = v.Needs.Health.Normalized;
            int full = Mathf.CeilToInt(share * hearts - 0.001f);
            float radius = r.width * 0.43f, size = r.width * 0.13f;
            var old = GUI.color;
            for (int i = 0; i < hearts; i++)
            {
                float a = Mathf.PI * 0.5f - i * Mathf.PI * 2f / hearts;
                var p = c + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * radius;
                GUI.color = i < full ? PaperUi.HealthColor : new Color(0.55f, 0.5f, 0.45f, 0.8f);
                GUI.DrawTexture(new Rect(p.x - size * 0.5f, p.y - size * 0.45f, size, size * 6f / 7f), heartTex);
            }
            GUI.color = old;
            GUI.Label(r, new GUIContent("", $"Can {Mathf.CeilToInt(v.Needs.Health.current)} / {Mathf.RoundToInt(v.Needs.Health.max)}"));
        }

        /// <summary>The strip of small facts under the portrait: clock, day, season and the treasury's gold.</summary>
        void DrawFacts(float width)
        {
            EnsureIcons();
            var gold = KingOfNothing.World.MapData.Instance != null ? KingOfNothing.World.MapData.Instance.Gameplay.goldCoin : null;
            int coins = gold != null ? KingOfNothing.World.Buildings.Building.TreasuryCount(gold) : 0;
            var facts = new (Texture2D icon, string text)[]
            {
                (clockTex, GameCalendar.ClockText),
                (dayTex, $"Gün {GameCalendar.Day}"),
                (seasonTex, Tr.Season(GameCalendar.Season)),
                (coinTex, $"{coins} altın"),
            };
            var strip = GUILayoutUtility.GetRect(width, 34f, GUILayout.ExpandWidth(true), GUILayout.Height(34f));
            PaperUi.Fill(strip, new Color(0.86f, 0.8f, 0.68f, 0.7f));
            float cell = strip.width / facts.Length;
            for (int i = 0; i < facts.Length; i++)
            {
                var x = strip.x + i * cell;
                GUI.DrawTexture(new Rect(x + 6f, strip.y + 7f, 20f, 20f), facts[i].icon);
                GUI.Label(new Rect(x + 30f, strip.y, cell - 32f, strip.height), facts[i].text, factText);
            }
        }

        /// <summary>The orders of the book, two buttons a row.</summary>
        void DrawOrders(Villager v, float width)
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
            float button = Mathf.Max(120f, (width - 8f) * 0.5f);
            for (int i = 0; i < orders.Count; i += 2)
            {
                using (new GUILayout.HorizontalScope())
                {
                    for (int j = i; j < Mathf.Min(i + 2, orders.Count); j++)
                        if (GUILayout.Button(orders[j].label, PaperUi.Button, GUILayout.Width(button), GUILayout.Height(30f))) Later(orders[j].run);
                    GUILayout.FlexibleSpace();
                }
            }
        }

        // ------------------------------------------------------------------ right page

        void DrawRightPage(Villager v, BookState st, BookSkin skin)
        {
            float z = Zoom(skin);
            var area = Inside(RightPage, 40f);
            Zoomed(area, z, () =>
            {
                int page = Mathf.Clamp(st.page, 0, PageNames.Length - 1);
                GUILayout.Label(PageNames[page], bigTitle);
                GUILayout.Space(4f);
                st.right = GUILayout.BeginScrollView(st.right);
                switch (page)
                {
                    case 1:
                        DrawReadScrolls(v, skin);
                        break;
                    case 2:
                        if (Villager.JournalsWritten) DrawJournal(v);
                        else GUILayout.Label("Bu sayfalar şimdilik boş.", PaperUi.InkItalic);
                        break;
                    case 3:
                        DrawWhere(v, skin, area.width / z - 24f);
                        break;
                    default:
                        DrawStats(v);
                        foreach (var section in BookSections.All)
                            if (section.Order >= 100 && section.Visible(v)) section.Draw(v);
                        DrawTitles(v);
                        break;
                }
                GUILayout.EndScrollView();
            });
        }

        // ------------------------------------------------------------------ "Konum": the land around him

        Texture2D whereTex;
        Villager whereFor;
        float whereAt;
        const int WhereRadius = 24;

        /// <summary>A round map of the land around the character (what the fog hides stays paper) and his home.</summary>
        void DrawWhere(Villager v, BookSkin skin, float width)
        {
            var map = KingOfNothing.World.MapData.Instance;
            if (map == null || !map.IsReady)
            {
                GUILayout.Label("Harita yok.", PaperUi.InkItalic);
                return;
            }
            if (whereTex == null || whereFor != v || Time.unscaledTime - whereAt > 2f) BuildWhere(map, v);
            float size = Mathf.Min(width, 300f);
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                var r = GUILayoutUtility.GetRect(size, size, GUILayout.Width(size), GUILayout.Height(size));
                GUI.DrawTexture(new Rect(r.x + size * 0.06f, r.y + size * 0.06f, size * 0.88f, size * 0.88f), whereTex);
                if (skin != null && skin.portraitFrame != null) GUI.DrawTexture(r, skin.portraitFrame, ScaleMode.StretchToFill);
                GUILayout.FlexibleSpace();
            }
            GUILayout.Space(8f);
            // the home box
            var home = v.Memory.homeUid > 0 ? map.FindObject(v.Memory.homeUid) as KingOfNothing.World.Buildings.Building : null;
            var box = GUILayoutUtility.GetRect(width, 70f, GUILayout.ExpandWidth(true), GUILayout.Height(70f));
            PaperUi.Fill(box, new Color(0.33f, 0.16f, 0.12f));
            PaperUi.Fill(new Rect(box.x + 3f, box.y + 3f, box.width - 6f, box.height - 6f), new Color(0.93f, 0.87f, 0.74f));
            GUI.Label(new Rect(box.x + 12f, box.y + 6f, box.width - 24f, 26f), "Ev", PaperUi.InkBold);
            string homeLine = home != null
                ? $"{home.DisplayName} · {Mathf.RoundToInt(Vector2.Distance(home.DoorPoint, v.GroundPoint))} adım {Direction(home.DoorPoint - v.GroundPoint)}"
                : "Evi yok: geceleri yakındaki bir eve ya da yerleşkeye gider.";
            GUI.Label(new Rect(box.x + 12f, box.y + 32f, box.width - 24f, 34f), homeLine, PaperUi.Ink);
            GUILayout.Space(6f);
            var center = Settlement.Center;
            GUILayout.Label($"Kale: {Mathf.RoundToInt(Vector2.Distance(center, v.GroundPoint))} adım {Direction(center - v.GroundPoint)}", PaperUi.Ink);
            GUILayout.Label("Kırmızı nokta: kendisi · Sarı: evi · Kahverengi: binalar · Koyu yeşil: ağaçlar", PaperUi.InkSmall);
        }

        static string Direction(Vector2 d)
        {
            if (d.sqrMagnitude < 4f) return "(burada)";
            float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            string[] names = { "doğuda", "kuzeydoğuda", "kuzeyde", "kuzeybatıda", "batıda", "güneybatıda", "güneyde", "güneydoğuda" };
            int i = Mathf.RoundToInt(((a + 360f) % 360f) / 45f) % 8;
            return names[i];
        }

        void BuildWhere(KingOfNothing.World.MapData map, Villager v)
        {
            int n = WhereRadius * 2 + 1;
            if (whereTex == null)
                whereTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            whereFor = v;
            whereAt = Time.unscaledTime;
            var origin = KingOfNothing.World.MapData.WorldToCell(v.GroundPoint);
            var home = v.Memory.homeUid > 0 ? map.FindObject(v.Memory.homeUid) as KingOfNothing.World.Buildings.Building : null;
            var paper = new Color(0.86f, 0.8f, 0.68f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int dx = x - WhereRadius, dy = y - WhereRadius;
                if (dx * dx + dy * dy > WhereRadius * WhereRadius)
                {
                    whereTex.SetPixel(x, y, Color.clear);
                    continue;
                }
                var c = origin + new Vector2Int(dx, dy);
                Color col;
                if (!map.InBounds(c)) col = new Color(0.2f, 0.32f, 0.45f);
                else if (KingOfNothing.Visuals.FogOfWar.IsHidden(KingOfNothing.World.MapData.CellCenter(c))) col = paper;
                else if (map.IsWater(c)) col = new Color(0.33f, 0.58f, 0.72f);
                else
                {
                    col = new Color(0.5f, 0.68f, 0.38f);
                    var o = map.GetObjectAt(c);
                    if (o is KingOfNothing.World.Buildings.Building b) col = b == home ? new Color(0.95f, 0.8f, 0.2f) : new Color(0.5f, 0.32f, 0.22f);
                    else if (o is KingOfNothing.World.Objects.TreeResource) col = new Color(0.2f, 0.42f, 0.22f);
                    else if (o != null && o.Definition != null && (o.Definition.Kind == KingOfNothing.World.Objects.WorldObjectKind.Stone || o.Definition.Kind == KingOfNothing.World.Objects.WorldObjectKind.GoldStone))
                        col = new Color(0.55f, 0.55f, 0.55f);
                }
                whereTex.SetPixel(x, y, col);
            }
            // himself: a red dot of 3 x 3
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                whereTex.SetPixel(WhereRadius + x, WhereRadius + y, new Color(0.85f, 0.15f, 0.1f));
            whereTex.Apply();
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
