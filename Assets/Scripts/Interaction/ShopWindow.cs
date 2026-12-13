using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Economy;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The shop window (pauses the game): click the merchant. His goods with their prices (the kingdom's reputation
    /// and the bargains change them), the purse he has to buy with, his patience told by his manner, and the bargainer
    /// the player picks. Selling takes from the stores; the money is gold coins.
    /// </summary>
    public class ShopWindow : MonoBehaviour
    {
        const int WindowId = 0x53484F;
        static ShopWindow instance;

        Merchant merchant;
        Villager bargainer;
        int tier;
        string message;
        Vector2 scroll;
        Rect rect = new Rect(0f, 0f, 620f, 10f);
        Camera cam;
        static readonly string[] Tiers = { "Küçük", "Orta", "Büyük" };

        public static ShopWindow Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<ShopWindow>();
            if (instance == null) instance = new GameObject("Shop").AddComponent<ShopWindow>();
            return instance;
        }

        public static bool IsOpen => instance != null && instance.merchant != null;

        public static void Open(Merchant m)
        {
            var w = Ensure();
            w.merchant = m;
            w.message = null;
            w.rect.height = 10f;
            if (w.bargainer == null || w.bargainer.IsDead) w.bargainer = NearestVillager(m);
            TimeControl.OpenReading(w);
        }

        static Villager NearestVillager(Merchant m)
        {
            Villager best = null;
            float bestD = float.MaxValue;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead || m.Figure == null) continue;
                float d = (v.GroundPoint - m.Figure.GroundPoint).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = v;
                }
            }
            return best;
        }

        void Close()
        {
            merchant = null;
            TimeControl.CloseReading(this);
        }

        void OnDestroy() => TimeControl.CloseReading(this);

        void Update()
        {
            if (merchant != null && (merchant.Figure == null))
            {
                Close();
                return;
            }
            if (IsOpen)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
                return;
            }
            var m = Merchant.Current;
            var mouse = Mouse.current;
            if (m == null || m.Figure == null || mouse == null || !mouse.leftButton.wasPressedThisFrame || BuildMenuController.CapturesMouse) return;
            var screen = mouse.position.ReadValue();
            if (ScreenUi.IsPointerOver(screen)) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector2 world = cam.ScreenToWorldPoint(screen);
            var box = m.Figure.Hitbox;
            box.xMin -= 0.2f;
            box.xMax += 0.2f;
            if (box.Contains(world)) Open(m);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            rect.x = (Screen.width - rect.width) * 0.5f;
            rect.y = Mathf.Max(30f, Screen.height * 0.12f);
            rect = GUILayout.Window(WindowId, rect, Draw, merchant.IsRed ? "Kızıl Tüccar" : "Gezgin Tüccar", PaperUi.PaperWindow, GUILayout.Width(620f));
            ScreenUi.Block(rect);
        }

        void Draw(int id)
        {
            var m = merchant;
            if (m == null) return;
            var gold = MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;
            int coins = gold != null ? Building.TreasuryCount(gold) : 0;
            GUILayout.Label(m.PatienceText, PaperUi.InkItalic);
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label($"Hazine: {coins} altın", PaperUi.InkBold);
                GUILayout.FlexibleSpace();
                if (!m.IsRed) GUILayout.Label($"Tüccarın kesesi: {m.Purse} altın", PaperUi.Ink);
            }
            if (!m.IsRed)
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label("Pazarlıkçı:", PaperUi.Ink, GUILayout.Width(80f));
                    if (GUILayout.Button(bargainer != null ? bargainer.FullName : "seç", PaperUi.Button, GUILayout.Width(180f))) bargainer = NextBargainer();
                    GUILayout.Label("İndirim:", PaperUi.Ink, GUILayout.Width(56f));
                    tier = GUILayout.Toolbar(tier, Tiers, PaperUi.Button, GUILayout.Width(200f));
                }
            }
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(380f, Screen.height * 0.5f)));
            GUILayout.Label("Satılanlar", PaperUi.InkBold);
            foreach (var g in m.Goods)
            {
                if (g.stock <= 0) continue;
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Label(g.kind == GoodsKind.Slave ? $"{g.name} — {SlaveSummary(g)}" : g.name, PaperUi.Ink, GUILayout.Width(280f));
                    GUILayout.Label($"{m.PriceOf(g):0} altın", PaperUi.InkBold, GUILayout.Width(80f));
                    GUILayout.Label(g.stock > 1 ? $"x{g.stock}" : "", PaperUi.InkSmall, GUILayout.Width(36f));
                    if (GUILayout.Button("Al", PaperUi.Button, GUILayout.Width(50f))) message = m.Buy(g, bargainer) ?? "Alındı.";
                    if (!m.IsRed && GUILayout.Button("Pazarlık", PaperUi.Button, GUILayout.Width(70f)))
                    {
                        message = m.Bargain(g, bargainer, tier);
                        if (Merchant.Current != m)
                        {
                            Close();
                            return;
                        }
                    }
                }
            }
            if (!m.IsRed)
            {
                GUILayout.Space(8f);
                GUILayout.Label("Tüccarın aldıkları", PaperUi.InkBold);
                foreach (var g in m.Goods)
                {
                    float pay = m.BuyBackOf(g);
                    if (pay <= 0f || g.kind == GoodsKind.Mercenary || g.kind == GoodsKind.Scroll || g.kind == GoodsKind.SealedScroll || g.kind == GoodsKind.Sheep) continue;
                    using (new GUILayout.HorizontalScope())
                    {
                        int have = g.kind == GoodsKind.Item && g.Item != null ? Building.TreasuryCount(g.Item) : InscriptionsHeld();
                        GUILayout.Label($"{g.name} (elde {have})", PaperUi.Ink, GUILayout.Width(280f));
                        GUILayout.Label($"{pay:0} altın", PaperUi.InkBold, GUILayout.Width(80f));
                        GUILayout.Space(36f);
                        if (GUILayout.Button("Sat", PaperUi.Button, GUILayout.Width(50f)))
                        {
                            if (g.kind == GoodsKind.Inscription)
                            {
                                var holder = FindInscription(out var item);
                                message = m.Sell(g, item, holder) ?? "Satıldı.";
                            }
                            else message = m.Sell(g) ?? "Satıldı.";
                        }
                    }
                }
            }
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, PaperUi.InkItalic);
            if (GUILayout.Button("Kapat", PaperUi.Button)) Close();
            GUI.DragWindow();
        }

        Villager NextBargainer()
        {
            var all = new List<Villager>();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) all.Add(v);
            if (all.Count == 0) return null;
            int i = bargainer != null ? all.IndexOf(bargainer) : -1;
            return all[(i + 1) % all.Count];
        }

        static int InscriptionsHeld()
        {
            int n = 0;
            foreach (var v in Villager.All)
                if (v != null) foreach (var it in v.Inventory) if (it != null && it.id == ItemIds.Inscription) n++;
            return n;
        }

        static Villager FindInscription(out InventoryItem item)
        {
            foreach (var v in Villager.All)
                if (v != null)
                    foreach (var it in v.Inventory)
                        if (it != null && it.id == ItemIds.Inscription)
                        {
                            item = it;
                            return v;
                        }
            item = null;
            return null;
        }

        /// <summary>A slave's strongest stats (the merchant shows them like a horse's teeth).</summary>
        static string SlaveSummary(Goods g)
        {
            var convoy = RedMerchant.Convoy;
            if (g.slaveIndex < 0 || g.slaveIndex >= convoy.Count || convoy[g.slaveIndex] == null) return "";
            var stats = new List<StatProgress>(convoy[g.slaveIndex].stats);
            stats.RemoveAll(s => s == null || StatInfo.IsInnate(s.type));
            stats.Sort((a, b) => b.level.CompareTo(a.level));
            var parts = new List<string>();
            for (int i = 0; i < 3 && i < stats.Count; i++) parts.Add($"{StatInfo.Name(stats[i].type)} {stats[i].level}");
            return string.Join(", ", parts);
        }
    }
}
