using System;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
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

    /// <summary>The kinds of merchant who come to the kingdom.</summary>
    public enum MerchantKind
    {
        /// <summary>The wandering merchant (Gezgin Tüccar): goods, scrolls, mercenaries; buys the kingdom's goods.</summary>
        Travelling,
        /// <summary>A slave merchant (Köle Tüccarı): one of many, sells only the slaves of his convoy.</summary>
        Slaver,
        /// <summary>The Red Merchant (Kızıl Tüccar): a slave merchant too, but there is only one (a special character).</summary>
        Red,
    }

    /// <summary>
    /// A merchant in the village (Tüccarlar ve Ekonomi 3.1, 3.7). Merchants walk on foot and are drawn like villagers;
    /// there are no pack animals. The wandering merchant comes every 2d4+3 days in the morning and walks around the
    /// Castle for a day; his stock, his purse and his Patience are rolled on arrival. Slave merchants (many) and the
    /// Red Merchant (only one) come with a chained convoy of slaves. Bargaining (not with the Red Merchant): 1d20 +
    /// bonus against DC 10 / 14 / 18 for 1d6+4% / 2d6+8% / 3d6+12% off one purchase; every failure costs a point of
    /// Patience and +5% on that purchase; at 0 Patience he sulks (x1.2 for the visit, reputation -2); a natural 1 and
    /// he leaves. Prices follow the kingdom's reputation (not the Red Merchant's). Every price is in the World Rules.
    /// Gold coins are the money.
    /// </summary>
    public class Merchant : MonoBehaviour
    {
        public static Merchant Current { get; private set; }
        public static event Action<Merchant> Arrived;

        public NpcFigure Figure { get; private set; }
        public readonly List<Goods> Goods = new List<Goods>();
        public int Purse;
        public int Patience;
        public bool Sulking;
        public MerchantKind Kind;
        public bool IsRed => Kind == MerchantKind.Red;
        /// <summary>Slave merchants (the Red Merchant too) sell only slaves and buy nothing.</summary>
        public bool SellsSlaves => Kind != MerchantKind.Travelling;
        public int LeaveDay;
        public bool Tracked;
        float nextStroll;
        Vector2 home;
        bool leaving;

        /// <summary>The slaves of the convoy (bought ones are null) and their chained figures.</summary>
        public readonly List<CharacterSave.VillagerSave> Convoy = new List<CharacterSave.VillagerSave>();
        readonly List<NpcFigure> convoyFigures = new List<NpcFigure>();

        static CharacterSettings C => CharacterSettings.Current;
        static WorldRules R => WorldRules.Current;
        static SpawnableDefinition Gold => MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;

        public string Title => Kind == MerchantKind.Red ? "Kızıl Tüccar" : Kind == MerchantKind.Slaver ? "Köle Tüccarı" : "Gezgin Tüccar";

        /// <summary>A colour of the villager sprite that is not the player's (merchants are strangers).</summary>
        static PlayerColor Stranger(PlayerColor wanted, PlayerColor other) =>
            KingOfNothing.Game.GameSession.PlayerColor == wanted ? other : wanted;

        public static Merchant Spawn(MerchantKind kind)
        {
            var center = Settlement.Center;
            var castle = CastleDoor();
            bool edge = kind != MerchantKind.Red && Reputation.Value < 40f;
            var at = edge ? center + UnityEngine.Random.insideUnitCircle.normalized * 12f : castle + new Vector2(2.5f, -1.5f);
            var go = new GameObject(kind == MerchantKind.Red ? "Red Merchant" : kind == MerchantKind.Slaver ? "Slave Merchant" : "Merchant");
            var m = go.AddComponent<Merchant>();
            m.Kind = kind;
            m.home = at;
            m.Figure = NpcFigure.Create(m.Title, kind == MerchantKind.Red ? PH.RedMerchant : PH.Merchant, at, 40f);
            var gameplay = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
            var color = kind == MerchantKind.Red ? Stranger(PlayerColor.Red, PlayerColor.Black)
                      : kind == MerchantKind.Slaver ? Stranger(PlayerColor.Purple, PlayerColor.Black)
                      : Stranger(PlayerColor.Yellow, PlayerColor.Purple);
            m.Figure.UseAnimations(gameplay.AnimationsFor(VillagerRole.Villager, color));
            m.Figure.HasOwnWindow = true;
            m.Figure.Speed = 1.4f;
            m.Figure.Died += _ => m.OnMerchantDied();
            m.Figure.Struck += (f, hit, dmg) => m.OnStruck(hit);
            m.LeaveDay = GameCalendar.Day + 1;
            Effects.Play(FxKind.DustBig, at, 1.5f);
            Current = m;
            if (kind == MerchantKind.Travelling) m.RollGoods();
            else if (kind == MerchantKind.Slaver)
            {
                m.Patience = Mathf.Max(1, R.merchantPatience.Roll()) + RoadsideTrust.PatienceBonus;
                m.BringSlaves(R.slaveCount, R.slavePrice);
            }
            Arrived?.Invoke(m);
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && UnityEngine.Random.value < 0.3f) v.AddJournal(JournalLines.MerchantCame);
            return m;
        }

        /// <summary>A slave merchant (not the Red Merchant) arrives, unless another merchant is in the village.</summary>
        public static Merchant ArriveSlaver() => Current != null ? null : Spawn(MerchantKind.Slaver);

        static Vector2 CastleDoor()
        {
            foreach (var b in Building.All)
                if (b != null && b.Type == BuildingType.Castle && !b.IsDepleted) return b.DoorPoint;
            return Settlement.Center;
        }

        /// <summary>The wandering merchant's stock of this visit (the World Rules price list).</summary>
        public void RollGoods()
        {
            Goods.Clear();
            var r = R;
            Purse = Mathf.Max(0, r.merchantPurse.Roll());
            Patience = Mathf.Max(1, r.merchantPatience.Roll()) + RoadsideTrust.PatienceBonus;
            var c = C;
            void Item(SpawnableDefinition def, string label, PriceLine line)
            {
                if (def == null || line == null) return;
                string name = line.bundle > 1 ? $"{label} ({line.bundle})" : label;
                Goods.Add(new Goods { kind = GoodsKind.Item, name = name, itemId = def.name, item = def, price = line.sell, buyBack = line.buy,
                    stock = Mathf.Max(0, line.stock.Roll()), bundle = Mathf.Max(1, line.bundle) });
            }
            Item(c.bread, "Ekmek", r.bread);
            Item(c.rawMeat, "Çiğ Et", r.rawMeat);
            Item(c.rawFish, "Çiğ Balık", r.rawFish);
            Item(c.cookedMeat, "Pişmiş Et", r.cookedMeat);
            Item(c.cookedFish, "Pişmiş Balık", r.cookedFish);
            Item(c.vegetable, "Sebze", r.vegetable);
            Item(c.seed, "Tohum", r.seed);
            Item(c.torchUnlit, "Sönük Meşale", r.torch);
            Item(c.wood, "Odun", r.wood);
            Item(c.stone, "Taş", r.stone);
            Item(c.smallBone, "Küçük Kemik", r.smallBone);
            Item(c.skull, "Kafatası", r.skull);
            if (Dice.D20() >= r.sheepMin)
                Goods.Add(new Goods { kind = GoodsKind.Sheep, name = "Koyun", price = r.sheep.sell, buyBack = r.sheep.buy, stock = Mathf.Max(1, r.sheep.stock.Roll()) });
            if (Dice.D20() >= 15)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Merchant);
                if (n > 0) Goods.Add(new Goods { kind = GoodsKind.SealedScroll, name = "Mühürlü Parşömen", price = r.sealedScrollPrice.Roll(), stock = 1, scroll = n });
            }
            if (Dice.D20() >= 18)
            {
                int n = PickInscription();
                if (n > 0) Goods.Add(new Goods { kind = GoodsKind.Inscription, name = "Kadim Yazıt", price = r.inscriptionPrice.Roll(), buyBack = r.inscriptionBuy.Roll(), stock = 1, scroll = n });
            }
            else Goods.Add(new Goods { kind = GoodsKind.Inscription, name = "Kadim Yazıt", price = 0f, buyBack = r.inscriptionBuy.Roll(), stock = 0 });
            if (!Archive.HasRead(10)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Gruk Sözlüğü (No.10)", price = 15f, stock = 1, scroll = 10 });
            if (!Archive.HasRead(11) && !Archive.WasFound(11) && Dice.D20() >= 17)
                Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Goblin Hiyerarşisi (No.11)", price = r.sealedScrollPrice.Roll(), stock = 1, scroll = 11 });
            if (GameCalendar.Day >= 35)
            {
                if (!Archive.HasRead(12)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Goblinlerin Son Kralı (No.12)", price = 20f, stock = 1, scroll = 12 });
                if (!Archive.HasRead(13)) Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Dört Zincirin Yemini (No.13)", price = 20f, stock = 1, scroll = 13 });
            }
            if (Dice.D20() >= 11) Goods.Add(new Goods { kind = GoodsKind.Mercenary, name = "Paralı Asker (3 gün)", price = r.mercenaryPrice.Roll(), stock = Dice.Range(1, 3) });
        }

        // ------------------------------------------------------------------ the convoy (slave merchants, the Red Merchant)

        /// <summary>Rolls the slaves of the convoy (rolled like villagers) and chains them behind him. Returns the dearest price.</summary>
        public float BringSlaves(DiceSpec count, DiceSpec price)
        {
            Convoy.Clear();
            foreach (var f in convoyFigures) if (f != null) f.Leave();
            convoyFigures.Clear();
            var spawner = StartingPartySpawner.Instance;
            int n = Mathf.Max(1, count.Roll());
            var saves = spawner != null ? spawner.RollCandidates(n) : new List<CharacterSave.VillagerSave>();
            var gameplay = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
            float dearest = 0f;
            for (int i = 0; i < saves.Count; i++)
            {
                Convoy.Add(saves[i]);
                float p = Mathf.Max(1, price.Roll());
                dearest = Mathf.Max(dearest, p);
                Goods.Add(new Goods { kind = GoodsKind.Slave, name = saves[i].name, price = p, stock = 1, slaveIndex = i });
                var f = NpcFigure.Create(saves[i].name, PH.ConvoySlave, Figure.GroundPoint + new Vector2(-1f - i * 0.8f, -0.4f), 30f);
                f.UseAnimations(gameplay.AnimationsFor(VillagerRole.Villager, PlayerColor.Black));
                f.Speed = 1.3f;
                f.GoblinPrey = false;
                convoyFigures.Add(f);
            }
            return dearest;
        }

        /// <summary>The convoy walks behind him, heads down.</summary>
        void FollowConvoy()
        {
            if (Figure == null) return;
            var lead = Figure.GroundPoint;
            for (int i = 0; i < convoyFigures.Count; i++)
                if (convoyFigures[i] != null) convoyFigures[i].MoveTo(lead + new Vector2(-1f - i * 0.8f, -0.3f));
        }

        void BuySlave(Goods g, Vector2 at)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null || g.slaveIndex < 0 || g.slaveIndex >= Convoy.Count || Convoy[g.slaveIndex] == null) return;
            var save = Convoy[g.slaveIndex];
            Convoy[g.slaveIndex] = null;
            if (g.slaveIndex < convoyFigures.Count && convoyFigures[g.slaveIndex] != null)
            {
                at = convoyFigures[g.slaveIndex].GroundPoint;
                convoyFigures[g.slaveIndex].Leave();
                convoyFigures[g.slaveIndex] = null;
            }
            var v = spawner.SpawnFromCandidate(save, at, VillagerOrigin.Slave);
            if (v != null) v.AddJournal(JournalLines.JoinedSlave);
            Reputation.Change(-2f, "Köle satın alındı");
        }

        /// <summary>Slaves not bought (the Red Merchant feeds them to the Red Lake; other slavers take them along).</summary>
        int ReleaseConvoy()
        {
            int unsold = 0;
            foreach (var s in Convoy) if (s != null) unsold++;
            foreach (var f in convoyFigures) if (f != null) f.Leave();
            convoyFigures.Clear();
            Convoy.Clear();
            return unsold;
        }

        /// <summary>The kingdom attacked him: the convoy is free and joins the village.</summary>
        void FreeConvoy()
        {
            var spawner = StartingPartySpawner.Instance;
            for (int i = 0; i < Convoy.Count; i++)
            {
                var save = Convoy[i];
                if (save == null || spawner == null) continue;
                var at = i < convoyFigures.Count && convoyFigures[i] != null ? convoyFigures[i].GroundPoint : Figure != null ? Figure.GroundPoint : Settlement.Center;
                var v = spawner.SpawnFromCandidate(save, at, VillagerOrigin.Free);
                if (v != null) v.AddJournal(JournalLines.Freed);
                Convoy[i] = null;
            }
            ReleaseConvoy();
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
                    BuySlave(g, at);
                    break;
            }
        }

        /// <summary>The kingdom sells one unit to the merchant (from the stores; paid from his purse).</summary>
        public string Sell(Goods g, InventoryItem inscription = null, Villager holder = null)
        {
            if (SellsSlaves) return "Köle tüccarı mal almaz.";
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
            return "Tüccar küstü, sırtını döndü: bu ziyaret her şey pahalı.";
        }

        public string PatienceText => IsRed ? "Soğuk ve aceleci." : Sulking ? "Küs; yüzünü çevirmiş, yükünü topluyor." : Patience >= 4 ? "Sakin, keyfi yerinde." : Patience >= 2 ? "Sabırsızlanıyor, kollarını kavuşturdu." : "Başını çevirdi; az kaldı.";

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
            // Goblins in the village: he hides by the castle door
            bool danger = false;
            foreach (var g in KingOfNothing.Goblins.Goblin.All)
                if (g != null && !g.IsDead && (g.GroundPoint - Figure.GroundPoint).sqrMagnitude < 100f) { danger = true; break; }
            if (danger)
            {
                Figure.MoveTo(CastleDoor() + new Vector2(1.2f, -0.6f));
                FollowConvoy();
                return;
            }
            if (Time.time < nextStroll) return;
            nextStroll = Time.time + UnityEngine.Random.Range(8f, 16f);
            var center = IsRed || Reputation.Value >= 40f ? CastleDoor() : home;
            var p = center + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(3f, 6f);
            Figure.MoveTo(p);
            FollowConvoy();
        }

        public void Leave()
        {
            if (leaving) return;
            leaving = true;
            int unsold = ReleaseConvoy();
            if (IsRed) RedMerchant.OnLeaving(unsold);
            if (Figure != null)
            {
                Effects.Play(FxKind.DustBig, Figure.GroundPoint, 1.2f);
                Figure.Leave();
            }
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
            if (!SellsSlaves) Reputation.Change(-10f, "Tüccar köyde öldü");
            Figure = null;
            Leave();
        }

        bool attacked;

        void OnStruck(HitInfo hit)
        {
            if (attacked || hit.Attacker == null || hit.Attacker.Villager == null) return;
            attacked = true;
            if (IsRed) RedMerchant.Attacked();
            else Reputation.Change(Kind == MerchantKind.Slaver ? -10f : -30f, Kind == MerchantKind.Slaver ? "Köle tüccarına saldırıldı" : "Tüccara saldırıldı");
            if (SellsSlaves) FreeConvoy();
        }
    }
}
