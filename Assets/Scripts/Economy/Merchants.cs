using System;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Economy
{
    public enum GoodsKind
    {
        Item,
        Sheep,
        SealedScroll,
        Inscription,
        Scroll,
        Mercenary,
        Slave,
    }

    /// <summary>One line of a merchant's goods: the price he sells for, the price he pays, his stock this visit.</summary>
    [Serializable]
    public class Goods
    {
        public GoodsKind kind;
        public string name;
        public string itemId;
        public int bundle = 1;
        public float price;
        public float buyBack;
        public int stock;
        public int scroll;
        public float priceMod = 1f;
        public int slaveIndex = -1;
        [NonSerialized] public SpawnableDefinition item;

        public SpawnableDefinition Item => item != null ? item : item = ItemNames.Definition(itemId);
    }

    /// <summary>
    /// The wandering merchant (Tüccarlar ve Ekonomi 3.1): comes every 2d4+3 days in the morning and walks around the
    /// Castle with his pack animal for a day. His stock, his purse (4d100 gold) and his Patience (1d4+2) are rolled on
    /// arrival. Bargaining: 1d20 + bonus against DC 10 / 14 / 18 for 1d6+4% / 2d6+8% / 3d6+12% off one purchase; every
    /// failure costs a point of Patience and +5% on that purchase; at 0 Patience he sulks (x1.2 for the visit,
    /// reputation -2); a natural 1 and he leaves. Prices follow the kingdom's reputation. Gold coins are the money.
    /// </summary>
    public class Merchant : MonoBehaviour
    {
        public static Merchant Current { get; private set; }
        public static event Action<Merchant> Arrived;

        public NpcFigure Figure { get; private set; }
        public NpcFigure Pack { get; private set; }
        public readonly List<Goods> Goods = new List<Goods>();
        public int Purse;
        public int Patience;
        public bool Sulking;
        public bool IsRed;
        public int LeaveDay;
        public bool Tracked;
        float nextStroll;
        Vector2 home;
        bool leaving;

        static CharacterSettings C => CharacterSettings.Current;
        static SpawnableDefinition Gold => MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;

        public static Merchant Spawn(bool red)
        {
            var center = Settlement.Center;
            var castle = CastleDoor();
            bool edge = !red && Reputation.Value < 40f;
            var at = edge ? center + UnityEngine.Random.insideUnitCircle.normalized * 12f : castle + new Vector2(2.5f, -1.5f);
            var go = new GameObject(red ? "Red Merchant" : "Merchant");
            var m = go.AddComponent<Merchant>();
            m.IsRed = red;
            m.home = at;
            m.Figure = NpcFigure.Create(red ? "Kızıl Tüccar" : "Gezgin Tüccar", red ? PH.RedMerchant : PH.Merchant, at, 40f);
            m.Figure.HasOwnWindow = true;
            m.Figure.Speed = 1.4f;
            m.Figure.Died += _ => m.OnMerchantDied();
            m.Figure.Struck += (f, hit, dmg) => m.OnStruck(hit);
            if (!red)
            {
                m.Pack = NpcFigure.Create("Yük Hayvanı", PH.PackAnimal, at + new Vector2(1f, 0f), 60f);
                m.Pack.Speed = 1.4f;
            }
            m.LeaveDay = GameCalendar.Day + 1;
            Effects.Play(FxKind.DustBig, at, 1.5f);
            Current = m;
            Arrived?.Invoke(m);
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && UnityEngine.Random.value < 0.3f) v.AddJournal(JournalLines.MerchantCame);
            return m;
        }

        static Vector2 CastleDoor()
        {
            foreach (var b in Building.All)
                if (b != null && b.Type == BuildingType.Castle && !b.IsDepleted) return b.DoorPoint;
            return Settlement.Center;
        }

        /// <summary>The wandering merchant's stock of this visit.</summary>
        public void RollGoods()
        {
            Goods.Clear();
            Purse = Dice.Roll(4, 100, 0);
            Patience = Dice.Roll(1, 4, 2) + RoadsideTrust.PatienceBonus;
            var c = C;
            void Item(SpawnableDefinition def, string label, float price, float buy, int stock, int bundle = 1)
            {
                if (def == null) return;
                Goods.Add(new Goods { kind = GoodsKind.Item, name = label, itemId = def.name, item = def, price = price, buyBack = buy, stock = stock, bundle = bundle });
            }
            Item(c.bread, "Ekmek", 2f, 1f, Dice.Roll(2, 10, 0));
            Item(c.rawMeat, "Çiğ Et", 2f, 1f, Dice.Roll(1, 10, 0));
            Item(c.rawFish, "Çiğ Balık", 2f, 1f, Dice.Roll(1, 10, 0));
            Item(c.cookedMeat, "Pişmiş Et", 3f, 1.5f, Dice.Roll(1, 6, 0));
            Item(c.cookedFish, "Pişmiş Balık", 3f, 1.5f, Dice.Roll(1, 6, 0));
            Item(c.vegetable, "Sebze", 1f, 0.5f, Dice.Roll(2, 10, 0));
            Item(c.fruit, "Meyve", 1f, 0.5f, Dice.Roll(2, 10, 0));
            Item(c.seed, "Tohum", 2f, 1f, Dice.Roll(1, 10, 0));
            Item(c.wood, "Odun (10)", 6f, 3f, Dice.Roll(3, 20, 0) / 10, 10);
            Item(c.stone, "Taş (10)", 8f, 4f, Dice.Roll(3, 20, 0) / 10, 10);
            Item(c.smallBone, "Küçük Kemik", 6f, 3f, Dice.Roll(1, 4, 0));
            Item(c.skull, "Kafatası", 12f, 6f, Dice.D20() >= 13 ? 1 : 0);
            Item(c.wool, "Yün", 2f, 1f, 0);
            if (Dice.D20() >= 15) Goods.Add(new Goods { kind = GoodsKind.Sheep, name = "Koyun", price = 10f, buyBack = 5f, stock = Dice.Range(1, 2) });
            if (Dice.D20() >= 15)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Merchant);
                if (n > 0) Goods.Add(new Goods { kind = GoodsKind.SealedScroll, name = "Mühürlü Parşömen", price = Dice.Roll(4, 10, 18), stock = 1, scroll = n });
            }
            if (Dice.D20() >= 18)
            {
                int n = PickInscription();
                if (n > 0) Goods.Add(new Goods { kind = GoodsKind.Inscription, name = "Kadim Yazıt", price = Dice.Roll(6, 10, 40), buyBack = Dice.Roll(3, 10, 20), stock = 1, scroll = n });
            }
            else Goods.Add(new Goods { kind = GoodsKind.Inscription, name = "Kadim Yazıt", price = 0f, buyBack = Dice.Roll(3, 10, 20), stock = 0 });
            if (!Archive.HasRead(10)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Gruk Sözlüğü (No.10)", price = 15f, stock = 1, scroll = 10 });
            if (!Archive.HasRead(11) && !Archive.WasFound(11) && Dice.D20() >= 17)
                Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Goblin Hiyerarşisi (No.11)", price = Dice.Roll(4, 10, 18), stock = 1, scroll = 11 });
            if (GameCalendar.Day >= 35)
            {
                if (!Archive.HasRead(12)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Goblinlerin Son Kralı (No.12)", price = 20f, stock = 1, scroll = 12 });
                if (!Archive.HasRead(13)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Dört Zincirin Yemini (No.13)", price = 20f, stock = 1, scroll = 13 });
            }
            if (Dice.D20() >= 11) Goods.Add(new Goods { kind = GoodsKind.Mercenary, name = "Paralı Asker (3 gün)", price = Dice.Roll(3, 20, 30), stock = Dice.Range(1, 3) });
        }

        static int PickInscription()
        {
            var pool = new List<int>();
            for (int n = 25; n <= 40; n++) if (!Archive.WasFound(n)) pool.Add(n);
            return pool.Count == 0 ? 0 : pool[Dice.Range(0, pool.Count - 1)];
        }

        // ------------------------------------------------------------------ prices

        public float PriceOf(Goods g)
        {
            float p = g.price * g.priceMod * (Sulking ? 1.2f : 1f) * RoadsideTrust.DiscountFor(this);
            if (!IsRed) p *= Reputation.SellMultiplier;
            return Mathf.Max(1f, Mathf.Ceil(p));
        }

        public float BuyBackOf(Goods g) => Mathf.Max(0f, Mathf.Floor(g.buyBack * Reputation.BuyMultiplier));

        static int Coins => Gold != null ? Building.TreasuryCount(Gold) : 0;

        /// <summary>The kingdom buys one unit (a bundle). Returns a Turkish message, or null on success.</summary>
        public string Buy(Goods g, Villager bargainer)
        {
            if (g.stock <= 0) return "Kalmadı.";
            int price = Mathf.RoundToInt(PriceOf(g));
            if (Gold == null || Coins < price) return "Yeterli altın yok.";
            if (!Building.SpendFromTreasury(Gold, price)) return "Yeterli altın yok.";
            Purse += price;
            g.stock--;
            g.priceMod = 1f;
            Deliver(g, bargainer);
            if (!Tracked)
            {
                Tracked = true;
                Reputation.Change(1f, "Tüccarla alışveriş");
            }
            bargainer?.Say(PH.SymCoin, 0.4f);
            return null;
        }

        void Deliver(Goods g, Villager bargainer)
        {
            var map = MapData.Instance;
            var at = Figure != null ? Figure.GroundPoint : Settlement.Center;
            var area = new RectInt(MapData.WorldToCell(at) + new Vector2Int(-1, -2), new Vector2Int(3, 1));
            switch (g.kind)
            {
                case GoodsKind.Item:
                    if (map != null && g.Item != null) ItemDropper.Drop(new List<DropEntry> { new DropEntry(g.Item, g.bundle) }, area, null, map);
                    break;
                case GoodsKind.Sheep:
                    SheepHerds.Ensure().Add(at + new Vector2(0f, -1.5f), -1, at, Sheep.RollColor());
                    break;
                case GoodsKind.SealedScroll:
                case GoodsKind.Scroll:
                case GoodsKind.Inscription:
                    ScrollDrops.Give(g.scroll, at + new Vector2(0f, -1f), bargainer);
                    if (g.kind == GoodsKind.Inscription) g.stock = 0;
                    break;
                case GoodsKind.Mercenary:
                    Mercenaries.Hire(at + new Vector2(UnityEngine.Random.Range(-1f, 1f), -1.5f));
                    break;
                case GoodsKind.Slave:
                    RedMerchant.BuySlave(this, g, at);
                    break;
            }
        }

        /// <summary>The kingdom sells one unit to the merchant (from the stores; paid from his purse).</summary>
        public string Sell(Goods g, InventoryItem inscription = null, Villager holder = null)
        {
            int pay = Mathf.RoundToInt(BuyBackOf(g));
            if (pay <= 0) return "Bunu almaz.";
            if (Purse < pay) return "Kesesinde para kalmadı.";
            if (g.kind == GoodsKind.Inscription)
            {
                if (inscription == null || holder == null || !holder.RemoveItem(inscription)) return "Satılacak bir yazıt yok.";
            }
            else if (g.kind == GoodsKind.Item)
            {
                if (g.Item == null || Building.TreasuryCount(g.Item) < g.bundle || !Building.SpendFromTreasury(g.Item, g.bundle)) return "Depoda yok.";
            }
            else return "Bunu almaz.";
            Purse -= pay;
            Building.Deposit(Gold, pay);
            return null;
        }

        // ------------------------------------------------------------------ bargaining

        /// <summary>Tries a discount on one purchase. tier 0 small (DC 10), 1 medium (DC 14), 2 large (DC 18).</summary>
        public string Bargain(Goods g, Villager bargainer, int tier)
        {
            if (IsRed) return "Kızıl Tüccar pazarlık etmez.";
            if (bargainer == null) return "Önce pazarlık edecek birini seç.";
            int dc = tier == 0 ? 10 : tier == 1 ? 14 : 18;
            int bonus = 0;
            var band = bargainer.MoodBand;
            if (band == MoodBand.High) bonus += 2;
            if (band == MoodBand.Critical || band == MoodBand.Collapse) bonus -= 2;
            bonus += RoadsideTrust.BargainBonus;
            if (Reputation.Value >= 80f) bonus += 2;
            bonus += bargainer.Memory.bargainBonus;
            bargainer.Memory.bargainBonus = 0;
            int d20 = Dice.D20();
            if (GameModeManager.IsDeveloperMode) DevNumbers.Show(bargainer.transform, $"d20 {d20}+{bonus} / ZD {dc}", new Color(1f, 0.9f, 0.5f));
            if (d20 == 1)
            {
                Leave();
                return "Tüccar hiçbir şey söylemeden toparlandı ve gitti.";
            }
            if (d20 + bonus >= dc)
            {
                int off = tier == 0 ? Dice.Roll(1, 6, 4) : tier == 1 ? Dice.Roll(2, 6, 8) : Dice.Roll(3, 6, 12);
                g.priceMod *= 1f - off / 100f;
                bargainer.AddJournal(JournalLines.BargainWon);
                BodyLanguage.Play(bargainer, BodyCue.Celebrate, 1f, true);
                return "Tüccar omuz silkip güldü: fiyat düştü.";
            }
            g.priceMod *= 1.05f;
            Patience--;
            bargainer.Say(PH.SymAngry, 0.3f);
            if (Patience > 0) return Patience <= 1 ? "Tüccar başını çevirdi." : "Tüccar kollarını kavuşturdu.";
            if (!Sulking)
            {
                Sulking = true;
                Reputation.Change(-2f, "Tüccar küstü");
                bargainer.AddJournal(JournalLines.BargainLost);
            }
            return "Tüccar küstü, yük hayvanına döndü: bu ziyaret her şey pahalı.";
        }

        public string PatienceText => IsRed ? "Soğuk ve aceleci." : Sulking ? "Küs; yük hayvanıyla uğraşıyor." : Patience >= 4 ? "Sakin, keyfi yerinde." : Patience >= 2 ? "Sabırsızlanıyor, kollarını kavuşturdu." : "Başını çevirdi; az kaldı.";

        // ------------------------------------------------------------------ life

        void Update()
        {
            if (Figure == null)
            {
                if (!leaving) Leave();
                return;
            }
            if (GameCalendar.Day >= LeaveDay && GameCalendar.Hour >= 6f)
            {
                Leave();
                return;
            }
            // Goblins in the village: he hides behind his pack animal
            bool danger = false;
            foreach (var g in KingOfNothing.Goblins.Goblin.All)
                if (g != null && !g.IsDead && (g.GroundPoint - Figure.GroundPoint).sqrMagnitude < 100f) { danger = true; break; }
            if (danger && Pack != null)
            {
                Figure.MoveTo(Pack.GroundPoint + new Vector2(0.6f, 0f));
                return;
            }
            if (Time.time < nextStroll) return;
            nextStroll = Time.time + UnityEngine.Random.Range(8f, 16f);
            var center = IsRed || Reputation.Value >= 40f ? CastleDoor() : home;
            var p = center + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 6f);
            Figure.MoveTo(p);
            if (Pack != null) Pack.MoveTo(p + new Vector2(1f, 0f));
            RedMerchant.FollowConvoy(this);
        }

        public void Leave()
        {
            if (leaving) return;
            leaving = true;
            if (IsRed) RedMerchant.OnLeaving(this);
            if (Figure != null)
            {
                Effects.Play(FxKind.DustBig, Figure.GroundPoint, 1.2f);
                Figure.Leave();
            }
            if (Pack != null) Pack.Leave();
            if (Current == this) Current = null;
            Destroy(gameObject);
        }

        void OnMerchantDied()
        {
            // his goods spill where he fell
            var map = MapData.Instance;
            if (map != null && Figure != null)
            {
                var drops = new List<DropEntry>();
                foreach (var g in Goods) if (g.kind == GoodsKind.Item && g.Item != null && g.stock > 0) drops.Add(new DropEntry(g.Item, g.stock * g.bundle));
                ItemDropper.Drop(drops, new RectInt(MapData.WorldToCell(Figure.GroundPoint), Vector2Int.one), null, map);
            }
            if (!IsRed) Reputation.Change(-10f, "Tüccar köyde öldü");
            Figure = null;
            Leave();
        }

        bool attacked;

        void OnStruck(HitInfo hit)
        {
            if (attacked || hit.Attacker == null || hit.Attacker.Villager == null) return;
            attacked = true;
            if (IsRed) RedMerchant.Attacked(this);
            else Reputation.Change(-30f, "Tüccara saldırıldı");
        }
    }
}
