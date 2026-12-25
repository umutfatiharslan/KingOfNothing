using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// An extra part of the character book (for example Ozan's Breath bar). Write a class that implements this
    /// interface (with a parameterless constructor): it is found automatically. Order below 100 = right after the
    /// bars, 100 and above = after the stats.
    /// </summary>
    public interface IBookSection
    {
        int Order { get; }
        bool Visible(Villager villager);
        void Draw(Villager villager);
    }

    public static class BookSections
    {
        static List<IBookSection> sections;

        public static IReadOnlyList<IBookSection> All
        {
            get
            {
                if (sections != null) return sections;
                sections = new List<IBookSection>();
                var type = typeof(IBookSection);
                foreach (var t in type.Assembly.GetTypes())
                {
                    if (t.IsAbstract || t.IsInterface || !type.IsAssignableFrom(t) || t.GetConstructor(Type.EmptyTypes) == null) continue;
                    try { sections.Add((IBookSection)Activator.CreateInstance(t)); }
                    catch (Exception e) { Debug.LogWarning($"[Kitap] {t.Name} bölümü oluşturulamadı: {e.Message}"); }
                }
                sections.Sort((a, b) => a.Order.CompareTo(b.Order));
                return sections;
            }
        }
    }

    /// <summary>
    /// Buttons of the character book (Azat Et, Çal / Sus...) and of its inventory slots (Oku...). Each system adds
    /// its own at start-up; the book shows the ones whose condition holds.
    /// </summary>
    public static class BookActions
    {
        public sealed class Entry
        {
            public string Label;
            public string Tooltip;
            public Func<Villager, bool> Visible;
            public Action<Villager> Run;
        }

        public sealed class ItemEntry
        {
            public string Label;
            public Func<Villager, InventoryItem, bool> Visible;
            public Action<Villager, InventoryItem> Run;
        }

        static readonly List<Entry> entries = new List<Entry>();
        static readonly List<ItemEntry> itemEntries = new List<ItemEntry>();

        public static IReadOnlyList<Entry> All => entries;
        public static IReadOnlyList<ItemEntry> Items => itemEntries;

        public static void Register(string label, Func<Villager, bool> visible, Action<Villager> run, string tooltip = null)
        {
            entries.RemoveAll(e => e.Label == label);
            entries.Add(new Entry { Label = label, Visible = visible, Run = run, Tooltip = tooltip });
        }

        public static void RegisterItem(string label, Func<Villager, InventoryItem, bool> visible, Action<Villager, InventoryItem> run)
        {
            itemEntries.RemoveAll(e => e.Label == label);
            itemEntries.Add(new ItemEntry { Label = label, Visible = visible, Run = run });
        }
    }

    /// <summary>
    /// The character windows (Köylüler Belgesi): the list of villagers, the character book (name and
    /// worn title, Health / Satiety / Mood bars, the two inventory slots, every stat with its fixed value,
    /// milestone notches, school tier, aptitude mark and innate lock, titles and the journal), the day plan of
    /// everybody (Gün Planı: work / free time / sleep), the work priorities (İş Öncelikleri) and the school window
    /// (Okul). Opened from the bottom bar, the list, a villager's right click menu and building windows.
    /// </summary>
    public partial class CharacterWindows : MonoBehaviour
    {
        const int ListId = 0x43484C;
        const int ScheduleId = 0x534348;
        const int WorkId = 0x574F52;
        const int TrainingId = 0x545241;
        const int GiveId = 0x474956;

        public static CharacterWindows Instance { get; private set; }

        bool listOpen, scheduleOpen, workOpen;
        Villager book;
        InventoryItem giving;
        Villager trainee;
        Building trainingAt;
        Rect listRect = new Rect(10f, 120f, 380f, 10f);
        Rect scheduleRect = new Rect(60f, 140f, 740f, 10f);
        Rect workRect = new Rect(80f, 160f, 720f, 10f);
        Rect trainingRect = new Rect(420f, 120f, 580f, 10f);
        Rect giveRect = new Rect(700f, 200f, 260f, 10f);
        Vector2 listScroll, scheduleScroll, workScroll, trainingScroll, giveScroll;
        ScheduleBlock brush = ScheduleBlock.Work;
        int[] copiedSchedule;
        Villager lastClicked;
        float lastClickTime;
        string trainingMessage;
        GUIStyle small, rich, center, tooltipStyle;

        static readonly Color WorkColor = new Color(0.95f, 0.6f, 0.2f);
        static readonly Color FreeColor = new Color(0.65f, 0.4f, 0.9f);
        static readonly Color SleepColor = new Color(0.3f, 0.5f, 0.95f);

        public static CharacterWindows Ensure()
        {
            if (Instance != null) return Instance;
            var host = FindAnyObjectByType<SelectionManager>();
            Instance = host != null ? host.gameObject.AddComponent<CharacterWindows>() : new GameObject("Character Windows").AddComponent<CharacterWindows>();
            return Instance;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            TimeControl.CloseReading(this);
            if (Instance == this) Instance = null;
        }

        public bool ListOpen => listOpen;
        public bool ScheduleOpen => scheduleOpen;
        public bool WorkOpen => workOpen;
        public bool BookOpen => book != null;
        public Villager BookOf => book;

        public void ToggleList() => listOpen = !listOpen;
        public void ToggleSchedule() => scheduleOpen = !scheduleOpen;
        public void ToggleWork() => workOpen = !workOpen;

        /// <summary>Opens the character book of a villager (the game pauses while it is open).</summary>
        public void ShowBook(Villager villager)
        {
            book = villager;
            giving = null;
            ForgetGoneBooks();
            if (book != null) TimeControl.OpenReading(this);
        }

        public void CloseBook()
        {
            book = null;
            giving = null;
            TimeControl.CloseReading(this);
        }

        public void ShowTraining(Villager villager, Building building)
        {
            trainee = villager;
            trainingAt = building;
            trainingMessage = null;
            trainingRect.height = 10f;
        }

        void Styles()
        {
            if (small != null) return;
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            KingOfNothing.Utilities.UiText.Fix(small);
            rich = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
            KingOfNothing.Utilities.UiText.Fix(rich);
            center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            KingOfNothing.Utilities.UiText.Fix(center);
            tooltipStyle = new GUIStyle(GUI.skin.box) { wordWrap = true, fontSize = 11, alignment = TextAnchor.UpperLeft, padding = new RectOffset(6, 6, 4, 4) };
            tooltipStyle.normal.textColor = Color.white;
            KingOfNothing.Utilities.UiText.Fix(tooltipStyle);
        }

        /// <summary>
        /// Clicks in the book run here, in the next Update, never in the middle of drawing: a book that changes while
        /// it is being drawn breaks Unity's layout ("Getting control N's position...").
        /// </summary>
        static Action later;

        static void Later(Action action) => later += action;

        void Update()
        {
            if (later != null)
            {
                var run = later;
                later = null;
                run();
            }
            if (book != null && (book == null || book.IsDead)) CloseBook();
            // Escape closes the scroll read from the book first (new Input System only: the old Input class throws)
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (book != null && keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !ScrollReaderWindow.IsOpen
                && ScrollReaderWindow.ClosedFrame != Time.frameCount) CloseBook();
        }

        void OnGUI()
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            Styles();
            if (listOpen)
            {
                listRect = GUILayout.Window(ListId, listRect, DrawList, $"Köylüler ({Villager.All.Count})", UiStyle.Window, GUILayout.Width(380f));
                ScreenUi.Block(listRect);
            }
            if (scheduleOpen)
            {
                scheduleRect = GUILayout.Window(ScheduleId, scheduleRect, DrawSchedule, "Gün Planı", UiStyle.Window, GUILayout.Width(740f));
                ScreenUi.Block(scheduleRect);
            }
            if (workOpen)
            {
                workRect = GUILayout.Window(WorkId, workRect, DrawWork, "İş Öncelikleri", UiStyle.Window, GUILayout.Width(720f));
                ScreenUi.Block(workRect);
            }
            if (trainee != null && trainingAt != null)
            {
                trainingRect = GUILayout.Window(TrainingId, trainingRect, DrawTraining, $"Okul · {trainee.DisplayName}", UiStyle.Window, GUILayout.Width(580f));
                ScreenUi.Block(trainingRect);
            }
            else
            {
                trainee = null;
                trainingAt = null;
            }
            if (book != null)
            {
                DrawBookWindow();
                if (book == null) return;
                if (giving != null)
                {
                    giveRect = GUILayout.Window(GiveId, giveRect, DrawGive, "Kime verilsin?", UiStyle.Window, GUILayout.Width(260f));
                    ScreenUi.Block(giveRect);
                    GUI.BringWindowToFront(GiveId);
                }
            }
        }

        // ------------------------------------------------------------------ helpers

        public static void DrawAvatar(Rect r, Villager v)
        {
            var sprite = v != null ? v.Avatar : null;
            if (sprite != null) BuildMenuController.DrawSprite(r, sprite);
            else GUI.Box(r, GUIContent.none);
        }

        /// <summary>A placeholder in UI: the real sprite when assigned, else its coloured square with the name.</summary>
        public static void DrawPlaceholder(Rect r, string id, Sprite fallback = null)
        {
            var sprite = !string.IsNullOrEmpty(id) ? PlaceholderVisual.UiSprite(id) : null;
            if (sprite == null) sprite = fallback;
            if (sprite != null)
            {
                BuildMenuController.DrawSprite(r, sprite);
                return;
            }
            if (string.IsNullOrEmpty(id)) return;
            var e = PlaceholderCatalog.Current.Get(id);
            PaperUi.Fill(r, e.color);
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 9, wordWrap = true };
            KingOfNothing.Utilities.UiText.Fix(style);
            float lum = e.color.r * 0.3f + e.color.g * 0.59f + e.color.b * 0.11f;
            style.normal.textColor = lum > 0.55f ? PaperUi.InkColor : Color.white;
            KingOfNothing.Utilities.UiText.Fix(style);
            GUI.Label(r, e.displayName, style);
        }

        static Color HealthColor(float share) => share > 0.6f ? new Color(0.35f, 0.8f, 0.35f) : share >= 0.25f ? new Color(0.9f, 0.8f, 0.25f) : new Color(0.9f, 0.3f, 0.25f);

        static void Bar(Rect r, float share, Color color, string text) => PaperUi.Bar(r, share, color, text);

        static void Focus(Villager v)
        {
            if (v == null) return;
            var cam = FindAnyObjectByType<KingOfNothing.CameraControl.RTSCameraController>();
            if (cam != null) cam.FocusOn(v.transform.position, false);
            var selection = SelectionManager.Instance;
            if (selection != null && v.Movement != null && !v.Movement.IsHidden) selection.SelectOnly(v.Movement);
        }

        static List<Villager> Sorted()
        {
            var all = new List<Villager>(Villager.All);
            all.RemoveAll(v => v == null || v.IsDead);
            all.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal));
            return all;
        }

        void DrawTooltip()
        {
            if (string.IsNullOrEmpty(GUI.tooltip)) return;
            var m = Event.current.mousePosition;
            var content = new GUIContent(GUI.tooltip);
            float h = tooltipStyle.CalcHeight(content, 260f);
            GUI.Box(new Rect(m.x + 14f, m.y + 10f, 260f, h), content, tooltipStyle);
        }

        // ------------------------------------------------------------------ list

        void DrawList(int id)
        {
            GUILayout.Label("Tıkla: seç · çift tıkla: kitabını aç.", small);
            var all = Sorted();
            listScroll = GUILayout.BeginScrollView(listScroll, GUILayout.Height(Mathf.Clamp(all.Count * 52f + 8f, 60f, 470f)));
            foreach (var v in all)
            {
                var row = GUILayoutUtility.GetRect(320f, 48f, GUILayout.ExpandWidth(true), GUILayout.Height(48f));
                bool clicked = GUI.Button(row, GUIContent.none);
                DrawAvatar(new Rect(row.x + 4f, row.y + 4f, 40f, 40f), v);
                string origin = v.IsSlave ? " · Köle" : v.Origin == VillagerOrigin.Mercenary ? " · Paralı Asker" : v.Origin == VillagerOrigin.StrayWarrior ? " · Başıboş Savaşçı" : "";
                GUI.Label(new Rect(row.x + 50f, row.y + 2f, row.width - 54f, 18f), $"<b>{v.FullName}</b>  {VillagerRoles.Name(v.Role)}{origin}", rich);
                var brain = v.Brain;
                GUI.Label(new Rect(row.x + 50f, row.y + 18f, row.width - 130f, 28f), brain != null ? brain.Doing : "", small);
                var h = v.Needs.Health;
                Bar(new Rect(row.xMax - 76f, row.y + 22f, 70f, 12f), h.Normalized, HealthColor(h.Normalized), "");
                if (!clicked) continue;
                if (lastClicked == v && Time.unscaledTime - lastClickTime < 0.35f) ShowBook(v);
                else Focus(v);
                lastClicked = v;
                lastClickTime = Time.unscaledTime;
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Kapat")) listOpen = false;
            GUI.DragWindow();
        }

        // ------------------------------------------------------------------ the character book

        static void DrawBars(Villager v)
        {
            var h = v.Needs.Health;
            PaperUi.BarLayout(h.Normalized, PaperUi.HealthColor, $"Can {Mathf.CeilToInt(h.current)} / {Mathf.RoundToInt(h.max)}");
            GUILayout.Space(2f);
            var s = v.Needs.Satiety;
            PaperUi.BarLayout(s.Normalized, PaperUi.SatietyColor, $"Tokluk {Mathf.RoundToInt(s.current)} / {Mathf.RoundToInt(s.max)}");
            GUILayout.Space(2f);
            float cap = v.MoodCap;
            PaperUi.BarLayout(v.MoodShare, PaperUi.MoodColor, $"Ruh Hali · {MoodState.BandName(v.MoodBand)}  {Mathf.RoundToInt(v.MoodValue)} / {Mathf.RoundToInt(cap)}",
                16f, new[] { 0.25f, 0.8f });
            GUILayout.Space(2f);
        }

        /// <summary>The inventory: its slots side by side, each with its item and what can be done with it.</summary>
        void DrawInventory(Villager v)
        {
            GUILayout.Label("Envanter", PaperUi.InkBold);
            using (new GUILayout.HorizontalScope())
            {
                for (int i = 0; i < Villager.InventorySlots; i++)
                {
                    var item = i < v.Inventory.Count ? v.Inventory[i] : null;
                    using (new GUILayout.VerticalScope(GUILayout.Width(290f)))
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            var r = GUILayoutUtility.GetRect(44f, 44f, GUILayout.Width(44f), GUILayout.Height(44f));
                            PaperUi.Fill(r, PaperUi.PaperDark);
                            if (item != null) DrawPlaceholder(new Rect(r.x + 4f, r.y + 4f, 36f, 36f), ItemNames.PlaceholderOf(item), ItemNames.SpriteOf(item));
                            using (new GUILayout.VerticalScope())
                            {
                                GUILayout.Label(item != null ? ItemNames.Of(item) : "boş", item != null ? PaperUi.Ink : PaperUi.InkSmall);
                                if (item == null) continue;
                                using (new GUILayout.HorizontalScope())
                                {
                                    if (GUILayout.Button("Ver", PaperUi.Button, GUILayout.Width(44f))) Later(() => giving = item);
                                    foreach (var a in BookActions.Items)
                                    {
                                        if (a.Visible != null && !a.Visible(v, item)) continue;
                                        var action = a;
                                        if (GUILayout.Button(a.Label, PaperUi.Button)) Later(() => action.Run?.Invoke(v, item));
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        void DrawGive(int id)
        {
            var from = book;
            if (from == null || giving == null)
            {
                giving = null;
                return;
            }
            GUILayout.Label(ItemNames.Of(giving), rich);
            giveScroll = GUILayout.BeginScrollView(giveScroll, GUILayout.Height(240f));
            foreach (var to in Sorted())
            {
                if (to == from || to.IsCaptive || !HasRoomFor(to, giving)) continue;
                if (!GUILayout.Button(to.FullName)) continue;
                Give(from, giving, to);
                giving = null;
                break;
            }
            GUILayout.EndScrollView();
            if (GUILayout.Button("Vazgeç")) giving = null;
            GUI.DragWindow();
        }

        static bool HasRoomFor(Villager to, InventoryItem item) =>
            to.HasFreeSlot || (item != null && item.Stackable && to.RoomFor(item.id) >= item.Count);

        /// <summary>The whole slot goes to another villager; nothing happens when it does not fit there.</summary>
        static void Give(Villager from, InventoryItem item, Villager to)
        {
            if (item == null || !HasRoomFor(to, item) || !from.RemoveItem(item)) return;
            to.AddItem(item);
            from.Say(PH.SymCheck, 0.5f);
        }

        // ------------------------------------------------------------------ stats

        static readonly Color NotchOpen = new Color(0.36f, 0.25f, 0.05f);
        static readonly Color NotchClosed = new Color(0.62f, 0.6f, 0.56f);
        static readonly Color PaleGold = new Color(0.87f, 0.83f, 0.7f);
        static readonly Color XpColor = new Color(0.45f, 0.62f, 0.85f);

        static void DrawStats(Villager v)
        {
            // one plain list in the order of the Stat Table, no group headings
            foreach (var stat in StatInfo.All)
            {
                if (stat == StatType.Healing && !v.IsPriest && v.Stats.Base(stat) <= 0) continue;
                if (stat == StatType.MusicMastery && !v.IsBard && v.Stats.Base(stat) <= 0) continue;
                StatRow(v, stat);
            }
        }

        static void StatRow(Villager v, StatType stat)
        {
            var stats = v.Stats;
            int level = stats.Base(stat);
            int shown = stats.Get(stat);
            int cap = stats.Cap(stat);
            var p = stats.Progress(stat);
            var row = GUILayoutUtility.GetRect(10f, 32f, GUILayout.ExpandWidth(true), GUILayout.Height(32f));
            float x = row.x;
            bool innate = StatInfo.IsInnate(stat);
            if (innate) DrawLock(new Rect(x, row.y + 4f, 10f, 12f));
            x += 14f;
            GUI.Label(new Rect(x, row.y, 132f, 18f), StatInfo.Name(stat), PaperUi.Ink);
            GUI.Label(new Rect(x, row.y + 15f, 150f, 16f), ValueText(v, stat), PaperUi.InkSmall);
            x += 136f;
            // School tier (I-IV)
            int tier = p != null ? p.trainings : 0;
            GUI.Label(new Rect(x, row.y, 30f, 18f), tier > 0 ? Dice.Roman(tier) : "", PaperUi.InkBold);
            x += 30f;
            // Aptitude mark: a small "+"
            if (v.HasAptitude(stat)) GUI.Label(new Rect(x - 2f, row.y - 1f, 14f, 18f), new GUIContent("+", "Yatkın: bu işten daha hızlı öğrenir ve onu sever."), PaperUi.InkBold);
            x += 14f;
            string levelText = level <= 0 && !StatInfo.NeverZero(stat) ? "—" : shown != level ? $"{shown}" : level.ToString();
            GUI.Label(new Rect(x, row.y, 36f, 18f), new GUIContent(levelText, shown != level ? $"Kalıcı {level}, geçici {shown}" : null), PaperUi.InkBold);
            x += 36f;
            float right = row.xMax - (GameModeManager.IsDeveloperMode ? 82f : 4f);
            var bar = new Rect(x, row.y + 3f, Mathf.Max(60f, right - x), 12f);
            StatBar(bar, stat, level, cap);
            // XP strip under the bar
            if (StatInfo.GainsXp(stat) && level > 0 && level < Mathf.Min(cap, StatBlock.MaxLevel))
            {
                float need = StatSettings.Current.XpToNext(level);
                float share = need > 0f ? Mathf.Clamp01(stats.Xp(stat) / need) : 0f;
                var strip = new Rect(bar.x, bar.yMax + 3f, bar.width, 4f);
                PaperUi.Fill(strip, new Color(0.3f, 0.26f, 0.2f, 0.5f));
                PaperUi.Fill(new Rect(strip.x, strip.y, strip.width * share, strip.height), XpColor);
                GUI.Label(new Rect(strip.x, strip.y - 2f, strip.width, 10f), new GUIContent("", $"Deneyim {stats.Xp(stat):0} / {need:0} (×{v.XpMultiplier(stat):0.00})"));
            }
            if (GameModeManager.IsDeveloperMode)
            {
                float bx = row.xMax - 80f;
                if (GUI.Button(new Rect(bx, row.y + 2f, 22f, 18f), "-")) Later(() => stats.Set(stat, level - 1));
                if (GUI.Button(new Rect(bx + 24f, row.y + 2f, 22f, 18f), "+")) Later(() => stats.Set(stat, level + 1));
                if (StatInfo.GainsXp(stat) && level > 0 && GUI.Button(new Rect(bx + 48f, row.y + 2f, 30f, 18f), "XP"))
                    Later(() => v.GainXp(stat, StatSettings.Current.XpToNext(level) * 0.25f));
            }
        }

        /// <summary>The gold stat bar: level / 20 with notches at 5, 10, 15, 20 (open = dark, closed = grey); above a lowered cap cracked and pale.</summary>
        static void StatBar(Rect r, StatType stat, int level, int cap)
        {
            PaperUi.Fill(r, new Color(0.25f, 0.2f, 0.16f));
            var inner = new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f);
            PaperUi.Fill(inner, new Color(0.5f, 0.45f, 0.38f));
            float per = inner.width / StatBlock.MaxLevel;
            PaperUi.Fill(new Rect(inner.x, inner.y, per * Mathf.Clamp(level, 0, StatBlock.MaxLevel), inner.height), PaperUi.StatColor);
            if (cap < StatBlock.MaxLevel)
            {
                var pale = new Rect(inner.x + per * cap, inner.y, per * (StatBlock.MaxLevel - cap), inner.height);
                PaperUi.Fill(pale, PaleGold);
                // the crack: a zigzag of small dark marks
                for (float cx = pale.x + 3f; cx < pale.xMax - 2f; cx += 6f)
                    PaperUi.Fill(new Rect(cx, inner.y + ((int)(cx / 6f) % 2 == 0 ? 1f : inner.height * 0.5f), 3f, 2f), new Color(0.3f, 0.25f, 0.2f));
                GUI.Label(pale, new GUIContent("", "Dönüşüm Yarası: bu statın tavanı düştü."));
            }
            if (!StatInfo.HasMilestones(stat)) return;
            for (int m = StatBlock.MilestoneInterval; m <= StatBlock.MaxLevel; m += StatBlock.MilestoneInterval)
            {
                var notch = new Rect(inner.x + per * m - 3f, r.y - 2f, 5f, r.height + 4f);
                bool open = level >= m && m <= cap;
                PaperUi.Fill(notch, open ? NotchOpen : NotchClosed);
                var info = Milestones.At(stat, m);
                if (info == null) continue;
                string tip = $"{info.Name} ({StatInfo.Name(stat)} {m}){(open ? " · açık" : "")}\n{info.Description}";
                GUI.Label(new Rect(notch.x - 4f, notch.y, notch.width + 8f, notch.height), new GUIContent("", tip));
            }
        }

        static void DrawLock(Rect r)
        {
            var ink = PaperUi.InkFaded;
            // shackle
            PaperUi.Fill(new Rect(r.x + 2f, r.y, r.width - 4f, 2f), ink);
            PaperUi.Fill(new Rect(r.x + 2f, r.y, 2f, 5f), ink);
            PaperUi.Fill(new Rect(r.xMax - 4f, r.y, 2f, 5f), ink);
            // body
            PaperUi.Fill(new Rect(r.x, r.y + 5f, r.width, r.height - 5f), ink);
            GUI.Label(r, new GUIContent("", "Doğuştan: okulda gelişmez."));
        }

        /// <summary>The fixed value of a stat at its level (dice rolled once per level; formulas otherwise).</summary>
        static string ValueText(Villager v, StatType stat)
        {
            var stats = v.Stats;
            if (!stats.CanDo(stat) && !StatInfo.NeverZero(stat) && !StatInfo.IsInnate(stat)) return "hiç yapamaz";
            switch (stat)
            {
                case StatType.Building:
                case StatType.Woodcutting:
                case StatType.Mining:
                case StatType.Hunting:
                case StatType.Fishing:
                    return $"vuruş gücü {stats.Rolled(stat)}";
                case StatType.Farming:
                    return stats.Has(stat, 20) ? $"vuruş gücü {stats.Rolled(stat)} · tırpan {stats.Rolled2(stat)}" : $"vuruş gücü {stats.Rolled(stat)}";
                case StatType.Archery:
                case StatType.Sword:
                case StatType.Spear:
                    return $"hasar {stats.Rolled(stat)}";
                case StatType.Healing:
                    return stats.Has(stat, 10) ? $"iyileştirme {stats.Rolled(stat)} · feda bedeli {stats.Rolled2(stat)}" : $"iyileştirme {stats.Rolled(stat)}";
                case StatType.Defense: return $"zırh sınıfı {v.ArmorClass}";
                case StatType.WalkSpeed: return $"yürüyüş ×{StatSettings.Current.Speed(stats.Get(stat)):0.00}";
                case StatType.Baking: return $"pişirme hızı ×{StatEffects.BakingSpeed(v):0.00}";
                case StatType.Efficiency: return $"taşıma {StatEffects.CarryCapacity(v)}";
                case StatType.Health: return $"en çok can {v.MaxHealth}";
                case StatType.Hunger: return $"acıkma aralığı {v.HungerInterval:0.#} saat";
                case StatType.MoodCap: return $"ruh hali tavanı {Mathf.RoundToInt(v.MoodCap)}";
                case StatType.MoodFactor: return $"kötü ×{v.NegativeMultiplier:0.00} · iyi ×{v.PositiveMultiplier:0.00}";
                case StatType.MusicMastery: return v.IsBard ? "ezgiler" : "";
                default: return "";
            }
        }

        // ------------------------------------------------------------------ titles and journal

        static void DrawTitles(Villager v)
        {
            GUILayout.Space(6f);
            GUILayout.Label("Unvanlar", PaperUi.InkBold);
            var earned = v.Titles.earned;
            if (earned.Count == 0)
            {
                GUILayout.Label("Henüz bir unvanı yok.", PaperUi.InkSmall);
                return;
            }
            foreach (int t in earned)
            {
                var type = (TitleType)t;
                var info = Characters.Titles.Info(type);
                if (info == null) continue;
                bool worn = v.Titles.Wears(type);
                using (new GUILayout.HorizontalScope())
                {
                    using (new GUILayout.VerticalScope())
                    {
                        GUILayout.Label(worn ? $"<b>{info.Name}</b>  (takılı)" : info.Name, PaperUi.Ink);
                        if (!string.IsNullOrEmpty(info.Effect)) GUILayout.Label(info.Effect, PaperUi.InkSmall);
                    }
                    GUILayout.FlexibleSpace();
                    if (!info.Removable) GUILayout.Label("silinmez", PaperUi.InkSmall, GUILayout.Width(60f));
                    else if (worn)
                    {
                        if (GUILayout.Button("Çıkar", PaperUi.Button, GUILayout.Width(60f))) Later(() => v.WearTitle(TitleType.None));
                    }
                    else if (GUILayout.Button("Tak", PaperUi.Button, GUILayout.Width(60f)))
                    {
                        var wear = type;
                        Later(() => v.WearTitle(wear));
                    }
                }
            }
        }

        static void DrawJournal(Villager v)
        {
            GUILayout.Space(6f);
            GUILayout.Label("Günlük", PaperUi.InkBold);
            var journal = v.Journal;
            if (journal.Count == 0)
            {
                GUILayout.Label("Henüz bir şey yazılmadı.", PaperUi.InkSmall);
                return;
            }
            for (int i = journal.Count - 1; i >= 0; i--)
            {
                var e = journal[i];
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label($"Gün {e.day}", PaperUi.InkSmall, GUILayout.Width(52f));
                    GUILayout.Label(e.text, PaperUi.InkItalic);
                }
            }
        }

        // ------------------------------------------------------------------ day plan

        void DrawSchedule(int id)
        {
            GUILayout.Label("Saatleri boya: karelere tıkla ya da üzerlerinden sürükle. Köylüler planına uyar (senin emirlerin önce gelir).", small);
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Fırça:", GUILayout.Width(44f));
                BrushButton(ScheduleBlock.Work, "İş", WorkColor);
                BrushButton(ScheduleBlock.Recreation, "Serbest", FreeColor);
                BrushButton(ScheduleBlock.Sleep, "Uyku", SleepColor);
                GUILayout.FlexibleSpace();
                GUILayout.Label($"Şimdi: {GameCalendar.ClockText}", small, GUILayout.Width(90f));
            }
            const float nameWidth = 120f, cell = 20f, buttons = 120f;
            var header = GUILayoutUtility.GetRect(nameWidth + 24 * cell + buttons, 16f);
            for (int h = 0; h < 24; h++)
                GUI.Label(new Rect(header.x + nameWidth + h * cell, header.y, cell, 16f), h.ToString(), center);
            var all = Sorted();
            scheduleScroll = GUILayout.BeginScrollView(scheduleScroll, GUILayout.Height(Mathf.Clamp(all.Count * 24f + 8f, 50f, 420f)));
            var e = Event.current;
            int now = Mathf.FloorToInt(GameCalendar.Hour);
            foreach (var v in all)
            {
                var row = GUILayoutUtility.GetRect(nameWidth + 24 * cell + buttons, 22f);
                GUI.Label(new Rect(row.x, row.y + 2f, nameWidth - 4f, 18f), v.DisplayName, small);
                for (int h = 0; h < 24; h++)
                {
                    var r = new Rect(row.x + nameWidth + h * cell, row.y + 1f, cell - 2f, 20f);
                    var block = v.BlockAt(h);
                    var old = GUI.color;
                    GUI.color = block == ScheduleBlock.Work ? WorkColor : block == ScheduleBlock.Recreation ? FreeColor : SleepColor;
                    GUI.DrawTexture(r, Texture2D.whiteTexture);
                    GUI.color = old;
                    if (h == now) GUI.Box(new Rect(r.x - 1f, r.y - 1f, r.width + 2f, r.height + 2f), GUIContent.none);
                    if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && r.Contains(e.mousePosition))
                    {
                        v.SetBlock(h, brush);
                        e.Use();
                    }
                }
                float bx = row.x + nameWidth + 24 * cell + 4f;
                if (GUI.Button(new Rect(bx, row.y + 1f, 56f, 20f), "Kopyala")) copiedSchedule = v.ScheduleCopy();
                GUI.enabled = copiedSchedule != null;
                if (GUI.Button(new Rect(bx + 58f, row.y + 1f, 56f, 20f), "Yapıştır")) v.SetSchedule(copiedSchedule);
                GUI.enabled = true;
            }
            GUILayout.EndScrollView();
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Herkese varsayılan plan"))
                {
                    var c = CharacterSettings.Current;
                    foreach (var v in all)
                        for (int h = 0; h < 24; h++) v.SetBlock(h, c.DefaultBlock(h));
                }
                if (GUILayout.Button("Kapat")) scheduleOpen = false;
            }
            GUI.DragWindow();
        }

        void BrushButton(ScheduleBlock block, string label, Color color)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            if (GUILayout.Toggle(brush == block, label, GUI.skin.button, GUILayout.Width(100f))) brush = block;
            GUI.backgroundColor = old;
        }

        // ------------------------------------------------------------------ work priorities

        static string Short(StatType s)
        {
            switch (s)
            {
                case StatType.Building: return "İnşa";
                case StatType.Woodcutting: return "Odun";
                case StatType.Mining: return "Maden";
                case StatType.Farming: return "Tarım";
                case StatType.Hunting: return "Av";
                case StatType.Fishing: return "Balık";
                case StatType.Baking: return "Fırın";
                case StatType.Efficiency: return "Taşıma";
                case StatType.Healing: return "Şifa";
                default: return StatInfo.Name(s);
            }
        }

        void DrawWork(int id)
        {
            GUILayout.Label("1 = önce ... 5 = en son, boş = asla. Sol tık: sonraki, sağ tık: önceki. '—' = yapamaz (stat 0 ya da sınıfı).", small);
            const float nameWidth = 130f, col = 58f;
            var types = WorkTypes.All;
            var header = GUILayoutUtility.GetRect(nameWidth + types.Length * col, 18f);
            for (int i = 0; i < types.Length; i++)
                GUI.Label(new Rect(header.x + nameWidth + i * col, header.y, col, 18f), new GUIContent(Short(types[i]), WorkTypes.Describe(types[i])), center);
            var all = Sorted();
            workScroll = GUILayout.BeginScrollView(workScroll, GUILayout.Height(Mathf.Clamp(all.Count * 26f + 8f, 50f, 420f)));
            var e = Event.current;
            foreach (var v in all)
            {
                var row = GUILayoutUtility.GetRect(nameWidth + types.Length * col, 24f);
                GUI.Label(new Rect(row.x, row.y + 3f, nameWidth - 4f, 18f), v.DisplayName, small);
                if (v.IsSoldier || v.IsBard)
                {
                    string text = v.IsBard ? "Ozan: iş yapmaz, çalar." : "Asker: iş saatinde nöbet tutar, serbest saatte kuklaya vurur.";
                    GUI.Label(new Rect(row.x + nameWidth, row.y + 3f, types.Length * col, 18f), text, small);
                    continue;
                }
                for (int i = 0; i < types.Length; i++)
                {
                    var stat = types[i];
                    var r = new Rect(row.x + nameWidth + i * col + 2f, row.y + 1f, col - 4f, 22f);
                    if (!WorkTypes.CanDo(v, stat))
                    {
                        GUI.Label(r, new GUIContent("—", $"{StatInfo.Name(stat)} {v.Stats.Base(stat)}"), center);
                        continue;
                    }
                    int p = v.PriorityOf(stat);
                    var content = new GUIContent(p > 0 ? p.ToString() : "", $"{StatInfo.Name(stat)} {v.Stats.Base(stat)} · {WorkTypes.Describe(stat)}");
                    if (e.type == EventType.MouseDown && r.Contains(e.mousePosition))
                    {
                        if (e.button == 0) v.SetPriority(stat, p >= 5 ? 0 : p + 1);
                        else if (e.button == 1) v.SetPriority(stat, p <= 0 ? 5 : p - 1);
                        e.Use();
                    }
                    var old = GUI.backgroundColor;
                    GUI.backgroundColor = p == 0 ? Color.gray : Color.Lerp(new Color(0.4f, 1f, 0.4f), new Color(1f, 0.6f, 0.3f), (p - 1) / 4f);
                    GUI.Box(r, content);
                    GUI.backgroundColor = old;
                }
            }
            GUILayout.EndScrollView();
            // always the same space: a label that comes and goes with the tooltip breaks the layout
            GUI.Label(GUILayoutUtility.GetRect(new GUIContent(" "), small, GUILayout.Height(32f)), GUI.tooltip, small);
            if (GUILayout.Button("Kapat")) workOpen = false;
            GUI.DragWindow();
        }

        // ------------------------------------------------------------------ school

        void DrawTraining(int id)
        {
            var v = trainee;
            var b = trainingAt;
            if (v == null || b == null) return;
            var s = StatSettings.Current;
            GUILayout.Label("Okulda geçen günlerde iş yapılmaz. Biten her eğitim o statın öğrenmesini kalıcı olarak hızlandırır ve " +
                            $"bir sonraki seviyenin %{Mathf.RoundToInt(s.trainingXpShare * 100f)}'si kadar deneyim verir. Bedel okulun kendi deposundan bir kez ödenir.", small);
            if (!TrainingService.Eligible(v, out _) && v.Training.active) GUILayout.Label("Eğitim yarıda kaldı.", small);
            trainingScroll = GUILayout.BeginScrollView(trainingScroll, GUILayout.Height(380f));
            foreach (var stat in TrainingService.StatsFor(v))
            {
                var p = v.Stats.Progress(stat);
                int level = v.Stats.Base(stat);
                int done = v.Stats.Trainings(stat);
                int max = TrainingService.MaxTrainings(v, stat);
                GUILayout.BeginVertical(GUI.skin.box);
                string tiers = "";
                for (int i = 1; i <= max; i++) tiers += (i <= done ? Dice.Roman(i) : "·") + " ";
                GUILayout.Label($"<b>{StatInfo.Name(stat)}</b>  seviye {level}   eğitim: {tiers.Trim()}" + (v.HasAptitude(stat) ? "   (yatkın)" : ""), rich);
                if (level <= 0) GUILayout.Label("Bu stat 0: hiç öğrenemez.", small);
                else if (done >= max) GUILayout.Label("Bu statın bütün eğitimleri bitti.", small);
                else
                {
                    bool paid = p != null && p.trainingPaid;
                    var parts = new List<string>();
                    foreach (var c in TrainingService.Cost(v, stat))
                        parts.Add($"{c.item.DisplayName} {(Building.DevInfinite ? c.amount : b.Inventory.Count(c.item))}/{c.amount}" + (b.Requested(c.item) > 0 ? $" ({b.Requested(c.item)} getiriliyor)" : ""));
                    GUILayout.Label(paid ? "Bedel: ödendi (yarım kalan eğitim)" : "Bedel: " + (parts.Count > 0 ? string.Join(", ", parts) : "yok"), small);
                    float hours = TrainingService.HoursFor(v, stat);
                    float progress = p != null ? p.trainingHours : 0f;
                    Bar(GUILayoutUtility.GetRect(100f, 16f, GUILayout.ExpandWidth(true), GUILayout.Height(16f)), hours > 0f ? progress / hours : 0f,
                        new Color(0.45f, 0.7f, 1f), $"{progress / 24f:0.#} / {hours / 24f:0.#} gün · öğrenme ×{1f + s.schoolPerTraining * (done + 1):0.00}");
                    bool running = v.Training.active && v.Training.stat == stat;
                    using (new GUILayout.HorizontalScope())
                    {
                        if (running)
                        {
                            if (GUILayout.Button("Durdur (ilerleme kalır)")) TrainingService.Stop(v);
                            if (GameModeManager.IsDeveloperMode && GUILayout.Button("Bitir (Dev)", GUILayout.Width(90f))) TrainingService.FinishNow(v, stat);
                        }
                        else
                        {
                            bool can = TrainingService.CanStart(v, b, stat, out string reason);
                            GUI.enabled = can;
                            if (GUILayout.Button(progress > 0f ? "Devam et" : "Başla"))
                                trainingMessage = TrainingService.Start(v, b, stat) ? null : reason;
                            GUI.enabled = true;
                            if (!can) GUILayout.Label(reason, small);
                            if (!can && TrainingService.CanRequest(v, b, stat) && GUILayout.Button("Depolardan iste", GUILayout.Width(120f)))
                                TrainingService.RequestCost(v, b, stat);
                        }
                    }
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(trainingMessage)) GUILayout.Label(trainingMessage, small);
            if (GUILayout.Button("Kapat"))
            {
                trainee = null;
                trainingAt = null;
            }
            GUI.DragWindow();
        }
    }
}
