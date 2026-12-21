using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The Goblin Card (Goblinler 7.1): click a visible goblin (or where one fell within the last game hour). The game
    /// pauses. Level in Roman numerals on top; the picture top left; the name band on a light scroll strip; badges for
    /// AC (blue shield), hit bonus (red circle) and range (purple star); HP, damage and attack interval in boxes on the
    /// right with the Gift box below (Gruk until the Gift is learned); the journal at the bottom in Gruk, decoded
    /// layer by layer; type and camp in the bottom row. Numbers, badges and the level are always readable.
    /// </summary>
    public class GoblinCardWindow : MonoBehaviour
    {
        const int WindowId = 0x474F42;
        static GoblinCardWindow instance;

        Goblin shown;
        GoblinCards.DeadCard dead;
        Rect rect = new Rect(0f, 0f, 540f, 10f);
        Camera cam;
        GUIStyle band, roman, number, small, journal, badge, tooltip;

        public static GoblinCardWindow Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<GoblinCardWindow>();
            if (instance == null) instance = new GameObject("Goblin Card").AddComponent<GoblinCardWindow>();
            return instance;
        }

        public static bool IsOpen => instance != null && (instance.shown != null || instance.dead != null);

        public static void Show(Goblin g)
        {
            var w = Ensure();
            w.shown = g;
            w.dead = null;
            w.rect.height = 10f;
            TimeControl.OpenReading(w);
            if (g != null) GoblinKnowledge.Seen(g.Type);
        }

        static void ShowDead(GoblinCards.DeadCard card)
        {
            var w = Ensure();
            w.shown = null;
            w.dead = card;
            w.rect.height = 10f;
            TimeControl.OpenReading(w);
        }

        void Close()
        {
            shown = null;
            dead = null;
            TimeControl.CloseReading(this);
        }

        void OnDestroy() => TimeControl.CloseReading(this);

        void Update()
        {
            if (IsOpen)
            {
                if (shown != null && shown.IsDead) shown = null;
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || BuildMenuController.CapturesMouse) return;
            Vector2 screen = mouse.position.ReadValue();
            if (ScreenUi.IsPointerOver(screen)) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector2 world = cam.ScreenToWorldPoint(screen);
            Goblin best = null;
            float bestD = 0.8f;
            foreach (var g in Goblin.All)
            {
                if (g == null || g.IsDead || FogOfWar.IsHidden(g.GroundPoint) || GiftEffects.InSmoke(g)) continue;
                var box = g.Hitbox;
                var c = box.center;
                float d = Vector2.Distance(world, c);
                if (box.Contains(world) || d < bestD)
                {
                    bestD = box.Contains(world) ? 0f : d;
                    best = g;
                }
            }
            if (best != null)
            {
                Show(best);
                return;
            }
            foreach (var card in GoblinCards.Dead)
                if (Vector2.Distance(card.Where, world) < 0.7f)
                {
                    ShowDead(card);
                    return;
                }
        }

        void Styles()
        {
            if (band != null) return;
            band = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleLeft };
            KingOfNothing.Utilities.UiText.Fix(band);
            band.normal.textColor = new Color(0.18f, 0.08f, 0.05f);
            KingOfNothing.Utilities.UiText.Fix(band);
            roman = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            KingOfNothing.Utilities.UiText.Fix(roman);
            roman.normal.textColor = new Color(0.33f, 0.1f, 0.06f);
            KingOfNothing.Utilities.UiText.Fix(roman);
            number = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            KingOfNothing.Utilities.UiText.Fix(number);
            number.normal.textColor = new Color(0.15f, 0.07f, 0.04f);
            KingOfNothing.Utilities.UiText.Fix(number);
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            KingOfNothing.Utilities.UiText.Fix(small);
            small.normal.textColor = new Color(0.25f, 0.12f, 0.08f);
            KingOfNothing.Utilities.UiText.Fix(small);
            journal = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Italic, wordWrap = true };
            KingOfNothing.Utilities.UiText.Fix(journal);
            journal.normal.textColor = new Color(0.9f, 0.86f, 0.75f);
            KingOfNothing.Utilities.UiText.Fix(journal);
            badge = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            KingOfNothing.Utilities.UiText.Fix(badge);
            badge.normal.textColor = Color.white;
            KingOfNothing.Utilities.UiText.Fix(badge);
            tooltip = new GUIStyle(GUI.skin.box) { fontSize = 11, wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(6, 6, 4, 4) };
            tooltip.normal.textColor = Color.white;
            KingOfNothing.Utilities.UiText.Fix(tooltip);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            Styles();
            rect.x = (Screen.width - rect.width) * 0.5f;
            if (rect.height < 20f) rect.y = Screen.height * 0.15f;
            rect = GUILayout.Window(WindowId, rect, Draw, GUIContent.none, PaperUi.CardWindow, GUILayout.Width(540f));
            ScreenUi.Block(rect);
        }

        void Draw(int id)
        {
            // what the card shows (a living goblin or the snapshot of a dead one)
            int level;
            string name, typeLine, campLine;
            float hp, maxHp, interval, range;
            int damage, armor, hit, days = -1;
            List<Gift> gifts;
            List<string> lines;
            GoblinType type;
            Color tint = Color.white;
            if (shown != null)
            {
                var g = shown;
                level = g.Level;
                name = GrukCipher.CardName(g);
                typeLine = GrukCipher.TypeLine(g);
                campLine = GoblinCards.CampLine(g);
                hp = g.Health;
                maxHp = g.MaxHealth;
                damage = g.BaseDamage;
                interval = g.Interval;
                armor = g.ArmorClass;
                hit = g.HitBonus;
                range = g.Range > 0f ? g.Range : g.Reach;
                gifts = g.Carried;
                lines = GrukCipher.Journal(g);
                type = g.Type;
                tint = g.BodyTint;
                if (g.Has(Gift.SedimentOfAges)) days = g.DaysLived;
            }
            else
            {
                var d = dead;
                level = d.Data.level;
                name = d.Name;
                typeLine = d.TypeName;
                campLine = d.Camp;
                hp = 0f;
                maxHp = d.Data.maxHealth;
                damage = d.Data.damage;
                interval = d.Interval;
                armor = d.Armor;
                hit = d.Hit;
                range = d.Range;
                gifts = d.Gifts;
                lines = d.Journal;
                type = d.Type;
            }

            GUILayout.Label(level > 0 ? Dice.Roman(level) : "—", roman, GUILayout.Height(26f));
            using (new GUILayout.HorizontalScope())
            {
                // picture
                var picture = GUILayoutUtility.GetRect(96f, 96f, GUILayout.Width(96f), GUILayout.Height(96f));
                PaperUi.Fill(picture, new Color(0.3f, 0.15f, 0.1f));
                var block = GoblinSettings.Current.Stats(type);
                var look = GoblinSettings.Current.Look(type);
                var inner = new Rect(picture.x + 6f, picture.y + 6f, picture.width - 12f, picture.height - 12f);
                if (look != null && look.idle.Length > 0)
                {
                    var old = GUI.color;
                    GUI.color = tint;
                    BuildMenuController.DrawSprite(inner, look.idle[0]);
                    GUI.color = old;
                }
                else CharacterWindows.DrawPlaceholder(inner, block.placeholderId);

                using (new GUILayout.VerticalScope())
                {
                    // name band on a light scroll strip
                    var strip = GUILayoutUtility.GetRect(200f, 30f, GUILayout.ExpandWidth(true), GUILayout.Height(30f));
                    PaperUi.Fill(strip, new Color(0.94f, 0.89f, 0.76f));
                    PaperUi.Fill(new Rect(strip.x, strip.yMax - 2f, strip.width, 2f), new Color(0.55f, 0.4f, 0.3f));
                    GUI.Label(new Rect(strip.x + 8f, strip.y, strip.width - 16f, strip.height), name.ToUpperInvariant() + (days >= 0 ? $"   ({days})" : ""), band);
                    GUILayout.Space(6f);
                    using (new GUILayout.HorizontalScope())
                    {
                        Badge(new Color(0.2f, 0.35f, 0.75f), armor.ToString(), "ZS", 0);
                        Badge(new Color(0.75f, 0.18f, 0.15f), (hit >= 0 ? "+" : "") + hit, "İsabet", 1);
                        Badge(new Color(0.5f, 0.25f, 0.65f), range.ToString("0.#"), "Menzil", 2);
                    }
                }

                using (new GUILayout.VerticalScope(GUILayout.Width(150f)))
                {
                    NumberBox("Can", shown != null ? $"{Mathf.CeilToInt(hp)} / {Mathf.RoundToInt(maxHp)}" : $"0 / {Mathf.RoundToInt(maxHp)}");
                    NumberBox("Hasar", damage.ToString());
                    NumberBox("Aralık", $"{interval:0.0#} sn");
                    // Gift box: a small figure per Gift (max 2)
                    using (new GUILayout.HorizontalScope())
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            var r = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
                            PaperUi.Fill(r, new Color(0.32f, 0.17f, 0.12f));
                            if (i >= gifts.Count) continue;
                            var gift = gifts[i];
                            var info = Gifts.Info(gift);
                            var inside = new Rect(r.x + 5f, r.y + 5f, 26f, 26f);
                            CharacterWindows.DrawPlaceholder(inside, block.placeholderId);
                            string tip = GoblinKnowledge.ShowsGift(gift) && info != null ? $"{info.Name}: {info.Card}" : GrukCipher.Render("Gruk grok. Gruk.", 0f);
                            GUI.Label(r, new GUIContent("", tip));
                            if (GoblinKnowledge.ShowsGift(gift) && info != null)
                                GUI.Label(new Rect(r.x - 10f, r.yMax, 56f, 14f), info.Name, new GUIStyle(small) { fontSize = 9, alignment = TextAnchor.UpperCenter });
                        }
                    }
                    GUILayout.Space(12f);
                }
            }
            GUILayout.Space(6f);
            // journal (Gruk, decoded in layers)
            var box = GUILayoutUtility.GetRect(100f, 74f, GUILayout.ExpandWidth(true), GUILayout.Height(74f));
            PaperUi.Fill(box, new Color(0.16f, 0.09f, 0.07f));
            float y = box.y + 6f;
            for (int i = 0; i < lines.Count && i < 3; i++)
            {
                GUI.Label(new Rect(box.x + 10f, y, box.width - 20f, 22f), lines[i], journal);
                y += 22f;
            }
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label(typeLine, small);
                GUILayout.FlexibleSpace();
                GUILayout.Label(campLine, new GUIStyle(small) { alignment = TextAnchor.MiddleRight });
            }
            if (shown == null) GUILayout.Label("Düştü.", small);
            if (GoblinKnowledge.Revealed) DrawDeveloper(gifts);
            if (GUILayout.Button("Kapat", PaperUi.Button)) Close();
            if (!string.IsNullOrEmpty(GUI.tooltip))
            {
                var m = Event.current.mousePosition;
                var content = new GUIContent(GUI.tooltip);
                float h = tooltip.CalcHeight(content, 240f);
                GUI.Box(new Rect(m.x + 12f, m.y + 10f, 240f, h), content, tooltip);
            }
            GUI.DragWindow();
        }

        /// <summary>Developer mode: every Gift it carries, written out, and the rolled numbers behind the card.</summary>
        void DrawDeveloper(List<Gift> gifts)
        {
            var dev = new GUIStyle(small) { fontSize = 13, wordWrap = true };
            GUILayout.Space(4f);
            GUILayout.Label("Geliştirici görünümü (normal modda gizli)", new GUIStyle(small) { fontSize = 13, fontStyle = FontStyle.Bold });
            if (gifts == null || gifts.Count == 0) GUILayout.Label("Gift taşımıyor.", dev);
            else
                foreach (var gift in gifts)
                {
                    var info = Gifts.Info(gift);
                    GUILayout.Label(info != null ? $"• {info.Name} (No.{info.Scroll}): {info.Card}" : $"• {gift}", dev);
                }
            if (shown != null)
            {
                var g = shown;
                GUILayout.Label($"Tür: {g.Block.typeName} · Seviye {g.Level} · Can {Mathf.CeilToInt(g.Health)}/{Mathf.RoundToInt(g.MaxHealth)} · " +
                                $"Hasar {g.BaseDamage} · ZS {g.ArmorClass} · İsabet +{g.HitBonus} · Hız {g.Block.speed:0.##} · Algı {g.Block.perception:0.#}", dev);
                GUILayout.Label($"Grup: {GoblinCards.CampLine(g)} · Davranış: {(g.Brain != null ? g.Brain.Current.ToString() : "-")}", dev);
            }
        }

        void Badge(Color color, string value, string tip, int shape)
        {
            var r = GUILayoutUtility.GetRect(40f, 40f, GUILayout.Width(40f), GUILayout.Height(40f));
            switch (shape)
            {
                case 0:
                    // shield: a square with a pointed bottom
                    PaperUi.Fill(new Rect(r.x + 4f, r.y + 2f, r.width - 8f, r.height - 14f), color);
                    PaperUi.Fill(new Rect(r.x + 10f, r.yMax - 12f, r.width - 20f, 6f), color);
                    PaperUi.Fill(new Rect(r.x + 15f, r.yMax - 6f, r.width - 30f, 4f), color);
                    break;
                case 1:
                    // circle (a rounded square)
                    PaperUi.Fill(new Rect(r.x + 8f, r.y + 2f, r.width - 16f, r.height - 4f), color);
                    PaperUi.Fill(new Rect(r.x + 4f, r.y + 6f, r.width - 8f, r.height - 12f), color);
                    PaperUi.Fill(new Rect(r.x + 2f, r.y + 10f, r.width - 4f, r.height - 20f), color);
                    break;
                default:
                    // star: a cross and a diamond
                    PaperUi.Fill(new Rect(r.x + 16f, r.y + 1f, 8f, r.height - 2f), color);
                    PaperUi.Fill(new Rect(r.x + 1f, r.y + 15f, r.width - 2f, 10f), color);
                    PaperUi.Fill(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, r.height - 16f), color);
                    break;
            }
            GUI.Label(r, new GUIContent(value, tip), badge);
        }

        void NumberBox(string label, string value)
        {
            var r = GUILayoutUtility.GetRect(140f, 22f, GUILayout.Width(140f), GUILayout.Height(22f));
            PaperUi.Fill(r, new Color(0.33f, 0.16f, 0.12f));
            PaperUi.Fill(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), new Color(0.93f, 0.87f, 0.74f));
            GUI.Label(new Rect(r.x + 4f, r.y, 50f, r.height), label, small);
            GUI.Label(new Rect(r.x + 50f, r.y, r.width - 54f, r.height), value, number);
            GUILayout.Space(2f);
        }
    }
}
