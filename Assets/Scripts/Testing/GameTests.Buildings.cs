#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Economy;
using KingOfNothing.Game;
using KingOfNothing.Goblins;
using KingOfNothing.Interaction;
using KingOfNothing.Lore;
using KingOfNothing.Special;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Features;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Navigation;
using KingOfNothing.World.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace KingOfNothing.Testing
{
    /// <summary>Buildings, fire, wells, fields, the furnace, school, barracks, church.</summary>
    public partial class GameTests
    {
        static void Stock(Building store, SpawnableDefinition d, int n) => store.Stock(d, n);

        IEnumerator S_Templates()
        {
            var bm = BuildMenuController.Instance;
            var house = BDef(BuildingType.House);
            Look(A, 9f);
            yield return Wait(0.3f);
            // Shift: more of the same; right click / Esc ends
            Call(bm, "BeginPlacement", house);
            yield return PointAt(ScreenOf(A + new Vector2(-8f, 2f)));
            Hold(Key.LeftShift, true);
            yield return ClickWorld(A + new Vector2(-8f, 2f));
            bool still = Get(bm, "placing") != null;
            yield return ClickWorld(A + new Vector2(-3f, 2f));
            Hold(Key.LeftShift, false);
            yield return null;
            int two = Things(A, 14f, o => o is Building x && x.IsTemplate).Count;
            bool more = Get(bm, "placing") != null;
            yield return ClickWorld(A + new Vector2(2f, 2f));
            yield return null;
            bool ended = Get(bm, "placing") == null;
            int three = Things(A, 14f, o => o is Building x && x.IsTemplate).Count;
            Call(bm, "BeginPlacement", house);
            yield return PointAt(ScreenOf(A + new Vector2(7f, 2f)));
            yield return Click(ScreenOf(A + new Vector2(7f, 2f)), 1);
            bool right = Get(bm, "placing") == null;
            Call(bm, "BeginPlacement", house);
            yield return Wait(0.1f);
            yield return Tap(Key.Escape);
            bool esc = Get(bm, "placing") == null;
            Check("BIN-003", still && more && two == 2 && three == 3 && ended && right && esc, $"Shift ile iki taslak ({two}), yerleştirme açık kaldı; Shift'siz üçüncü ({three}) ile bitti; sağ tık ({right}) ve Esc ({esc}) iptal etti");
            var list = Things(A, 14f, o => o is Building x && x.IsTemplate);
            // giving up a template returns its materials
            var t = list[0] as Building;
            var cost = house.buildCost;
            var v = V(new Vector2(0f, -4f));
            Stat(v, StatType.Efficiency, 3);
            float xp0 = v.Stats.Xp(StatType.Efficiency);
            int put = t.Stock(cost[0].item, 7, v);
            Select(v);
            OpenMenu(t);
            string text = MenuText();
            Choose("Taslaktan vazgeç");
            yield return Wait(0.3f);
            Check("BIN-006", t == null && CountOnGround(cost[0].item, A, 14f) == put, $"Menü: {text}. Taslak kalktı; getirilen {put} {cost[0].item.DisplayName} yere bırakıldı ({CountOnGround(cost[0].item, A, 14f)})");
            foreach (var o in Things(A, 14f, x => !(x is Building))) o.Remove();
            // a finished template teaches its suppliers
            var t2 = list[1] as Building;
            foreach (var c in cost) t2.Stock(c.item, c.amount, v);
            bool ready = t2.MaterialsComplete;
            Stat(v, StatType.Building, 4);
            Order(v, new BuildJob(t2));
            yield return Until(() => t2.Health > 5, 20f);
            bool started = !t2.IsTemplate && !t2.IsComplete;
            // tear down the started site
            Select(v);
            OpenMenu(t2);
            string site = MenuText();
            var salvage = Choose("Yık");
            t2.SetHealth(Mathf.Min(t2.Health, 12));
            yield return Until(() => t2 == null, 25f);
            var got = new List<string>();
            bool half = true;
            foreach (var c in cost)
            {
                int n = CountOnGround(c.item, A, 14f);
                got.Add($"{c.item.DisplayName} {n}/{c.amount}");
                if (n != Mathf.FloorToInt(c.amount * 0.5f)) half = false;
            }
            Check("BIN-007", ready && started && salvage && t2 == null && half, $"Başlamış şantiye menüsü: {site}. Yıkılınca kalan: {string.Join(", ", got)}");
            foreach (var o in Things(A, 14f, x => !(x is Building))) o.Remove();
            var t3 = list[2] as Building;
            float before = v.Stats.Xp(StatType.Efficiency);
            int lvl = v.Stats.Base(StatType.Efficiency);
            int brought = 0;
            foreach (var c in cost) brought += t3.Stock(c.item, c.amount, v);
            float mid = v.Stats.Xp(StatType.Efficiency);
            t3.Build(t3.MaxHealth, v);
            yield return null;
            float after = v.Stats.Xp(StatType.Efficiency);
            Check("BIN-041", t3.IsComplete && after - mid > brought && mid == before && v.Stats.Base(StatType.Efficiency) == lvl, $"{brought} malzeme taşıyan köylü, bina bitince {F(after - mid)} Verimlilik deneyimi aldı (malzeme başına x{F((after - mid) / brought)})");
            _ = xp0;
        }

        IEnumerator S_BuildMenuList()
        {
            var g = Map.Gameplay;
            var lines = new List<string>();
            var wanted = new List<BuildingType> { BuildingType.House, BuildingType.Storage, BuildingType.Well, BuildingType.Field, BuildingType.Furnace, BuildingType.School, BuildingType.ArmyHouse, BuildingType.Church, BuildingType.Tower, BuildingType.Campfire, BuildingType.TorchPole, BuildingType.Fence, BuildingType.Gate, BuildingType.Bridge, BuildingType.GoldMine, BuildingType.Scarecrow };
            foreach (var d in g.buildMenu)
            {
                if (d == null) continue;
                wanted.Remove(d.buildingType);
                lines.Add($"{d.DisplayName} [{d.MaxHealth}/{d.destroyedHealth}]: {BuildMenuController.CostText(d)}");
            }
            Check("BIN-013", wanted.Count == 0, $"{lines.Count} satır; eksik tür: {(wanted.Count == 0 ? "yok" : string.Join(", ", wanted))}");
            Note("BIN-013", string.Join(" | ", lines));
            SetField(BuildMenuController.Instance, "open", true);
            yield return Wait(0.4f);
            yield return Shot("build_menu");
            SetField(BuildMenuController.Instance, "open", false);
            // the resource bar
            var store = B(BuildingType.Storage, new Vector2(3f, 1f));
            foreach (var d in new[] { C.wood, C.stone, C.goldOre, C.goldCoin }) store.Stock(d, 13);
            yield return Wait(0.4f);
            yield return Shot("resource_bar");
            var all = Building.TreasuryContents();
            Check("BIN-008", all.ContainsKey(C.wood) && all[C.wood] >= 13 && all[C.goldCoin] >= 13, $"Depolarda: odun {all[C.wood]}, taş {all[C.stone]}, altın cevheri {all[C.goldOre]}, Altın {all[C.goldCoin]} (çubuk resource_bar resminde)");
            store.Remove();
            // hearth stories are gone
            var texts = new HashSet<string>();
            var house = B(BuildingType.House, new Vector2(-3f, 1f));
            var v = V(Vector2.zero);
            yield return Wait(0.2f);
            Select(v);
            OpenMenu(house);
            string m = MenuText();
            Check("BIN-025", m.IndexOf("ocak", StringComparison.OrdinalIgnoreCase) < 0 && m.IndexOf("odun", StringComparison.OrdinalIgnoreCase) < 0 && m.IndexOf("Ateş Taşı", StringComparison.OrdinalIgnoreCase) < 0, "Ev menüsü: " + m);
            Check("KLD-018", m.IndexOf("ocak", StringComparison.OrdinalIgnoreCase) < 0, "Evde ocak / Ateş Taşı / odun koyma satırı yok: " + m);
            _ = texts;
            house.Remove();
        }

        IEnumerator S_Collapse()
        {
            var b = B(BuildingType.House, new Vector2(3f, 1f));
            var inside = V(new Vector2(0f, 0f));
            yield return Wait(0.2f);
            b.Enter(inside.Movement);
            float hp0 = inside.Needs.Health.current;
            string look0 = SpriteOf(b);
            int full = b.MaxHealth;
            b.ApplyHit(b.Health - 1, null);
            yield return Wait(0.2f);
            bool stands = b.Phase == BuildingPhase.Complete;
            b.ApplyHit(5, null);
            yield return Wait(0.3f);
            string look1 = SpriteOf(b);
            Check("BIN-009", stands && b.Phase == BuildingPhase.Destroyed && b.Health == b.Info.destroyedHealth && !inside.Movement.IsHidden && inside.Needs.Health.current < Mathf.Min(hp0, 26f), $"Can {full} bitince yıkık hal ({b.Health} can), resim {look0} -> {look1}; içerideki köylü çıktı, canı {F(hp0, "0")} -> {F(inside.Needs.Health.current, "0")}");
            yield return WorldShot("ruin_house", b.GroundPoint + Vector2.up, 6f);
            // repair
            inside.Needs.Health.Set(inside.MaxHealth);
            Stat(inside, StatType.Building, 20);
            Select(inside);
            OpenMenu(b);
            string m = MenuText();
            Choose("Onar");
            b.SetHealth(b.MaxHealth - 60);
            yield return Until(() => b.Phase == BuildingPhase.Complete, 25f);
            bool up = b.Phase == BuildingPhase.Complete;
            b.SetHealth(Mathf.Max(b.Health, b.MaxHealth - 40));
            yield return Until(() => b.Health >= b.MaxHealth, 25f);
            Check("BIN-010", up && b.Health == b.MaxHealth && SpriteOf(b) == look0, $"Menü: {m}. Yıkık canı dolunca ayağa kalktı, sonra tam cana onarıldı ({b.Health}/{b.MaxHealth}); resim yine {SpriteOf(b)}");
            // gone for good
            b.ApplyHit(b.Health, null);
            yield return null;
            b.ApplyHit(b.Health, null);
            yield return null;
            yield return null;
            Check("BIN-009", b == null, "Yıkık hal canı da bitince bina kayboldu");
            // no wear with time (days pass while the clock runs)
            var h2 = B(BuildingType.House, new Vector2(-4f, 1f));
            var tower = B(BuildingType.Tower, new Vector2(-8f, 1f));
            yield return Wait(0.2f);
            int a0 = h2.Health, t0 = tower.Health;
            for (int d = 0; d < 6; d++)
            {
                Clock(GameClock.Today, 23.9f);
                yield return Until(() => GameCalendar.Hour < 1f, 8f);
                yield return Hours(0.5f);
            }
            Check("BIN-026", h2.Health == a0 && tower.Health == t0, $"6 gece geçti: evin canı {a0} -> {h2.Health}, kulenin {t0} -> {tower.Health}");
        }

        static string SpriteOf(WorldObject o)
        {
            foreach (var r in o.Renderers) if (r != null && r.enabled && r.sprite != null) return r.sprite.name;
            return "-";
        }

        IEnumerator S_RepairAlone()
        {
            // in the settlement, below 85%: repaired without an order
            Clock(GameClock.Today, 8f);
            Vector2 c = Settlement.Center;
            Building b = null;
            var def = BDef(BuildingType.House);
            for (int r = 6; r < 20 && b == null; r += 2)
            for (int a = 0; a < 16 && b == null; a++)
            {
                var cell = MapData.WorldToCell(c + new Vector2(Mathf.Cos(a * 0.39f), Mathf.Sin(a * 0.39f)) * r);
                if (BuildMenuController.CanPlace(def, cell, Map, out _)) b = WorldObjectFactory.Create(def, cell, Vector2.zero, null, Map) as Building;
            }
            if (b == null) { Note("BIN-011", "yer bulunamadı"); yield break; }
            var v = V(b.DoorPoint + new Vector2(2f, -2f) - A, VillagerRole.Villager, null, false);
            foreach (var s in WorkTypes.All) v.SetPriority(s, s == StatType.Building ? 1 : 0);
            Stat(v, StatType.Building, 10);
            FogOfWar.Reveal(b.GroundPoint, 10f);
            yield return Wait(0.3f);
            b.SetHealth(Mathf.RoundToInt(b.MaxHealth * 0.9f));
            int h90 = b.Health;
            TimeControl.SetSpeed(1);
            yield return Wait(6f);
            bool left = b.Health == h90;
            b.SetHealth(Mathf.RoundToInt(b.MaxHealth * 0.84f));
            int h84 = b.Health;
            yield return Until(() => b.Health >= b.MaxHealth, 60f);
            TimeControl.SetSpeed(0);
            Check("BIN-011", left && b.Health > h84, $"%90'da kimse dokunmadı; %84'e düşünce köylü kendiliğinden onardı ({h84} -> {b.Health}/{b.MaxHealth})");
            b.Remove();
        }

        IEnumerator S_Furnace()
        {
            HoldResidents();
            var f = B(BuildingType.Furnace, new Vector2(2f, 1f));
            var store = B(BuildingType.Storage, new Vector2(7f, 1f));
            var lo = V(new Vector2(0f, -2f));
            var hi = V(new Vector2(1f, -3f));
            Stat(lo, StatType.Baking, 1);
            Stat(hi, StatType.Baking, 18);
            yield return Wait(0.3f);
            var names = new List<string>();
            foreach (var r in f.Info.Recipes)
            {
                var ins = new List<string>();
                foreach (var i in r.inputs) ins.Add($"{i.amount} {i.item.DisplayName}");
                names.Add($"{string.Join(" + ", ins)} = {r.outputAmount} {r.output.DisplayName}");
            }
            Note("BIN-017", "Tarifler: " + string.Join("; ", names));
            // nobody at it: nothing happens
            var recipes = f.Info.Recipes;
            int bread = recipes.FindIndex(r => r.output == C.bread);
            f.Stock(C.grain, 6);
            f.Stock(C.wood, 6);
            yield return Wait(3f);
            Check("BIN-016", !f.FurnaceWorking && f.Inventory.Count(C.bread) == 0, "Fırıncı yokken fırın çalışmadı");
            // one cycle of each recipe by hand, measuring the seconds
            var made = new List<string>();
            bool ok = true;
            float Cycle(Villager who, int recipe)
            {
                float t = 0f;
                for (int i = 0; i < 100000; i++)
                {
                    t += 0.05f;
                    if (f.OperateFurnace(recipe, who, 0.05f)) return t;
                    if (!f.CanRun(recipes[recipe], who)) return -1f;
                }
                return -1f;
            }
            float slow = Cycle(lo, bread), fast = Cycle(hi, bread);
            Check("BIN-016", f.Inventory.Count(C.bread) >= 6 && fast < slow, $"3 Tahıl + 3 Odun = 3 Ekmek (iki pişirmede {f.Inventory.Count(C.bread)}); süre Fırıncılık 1 ile {F(slow)} sn, 18 ile {F(fast)} sn");
            f.Inventory.Clear();
            foreach (var (item, outItem, n, need) in new[] { (C.rawMeat, C.cookedMeat, 3, 3), (C.rawFish, C.cookedFish, 3, 3), (C.goldOre, C.goldCoin, 1, 1) })
            {
                int r = recipes.FindIndex(x => x.output == outItem);
                if (r < 0) { ok = false; made.Add($"{outItem.DisplayName}: tarif yok"); continue; }
                f.Stock(item, need);
                f.Stock(C.wood, 3);
                Cycle(lo, r);
                int got = f.Inventory.Count(outItem);
                if (got != n || f.Inventory.Count(item) != 0) ok = false;
                made.Add($"{need} {item.DisplayName} + 3 Odun = {got} {outItem.DisplayName}");
                f.Inventory.Clear();
            }
            Check("BIN-017", ok, string.Join("; ", made));
            Check("KOY-010", fast < slow, $"Fırın süresi: stat 1 {F(slow)} sn, stat 18 {F(fast)} sn");
            // the whole job from the store
            // only what bread needs: with raw fish in the Castle he would cook that first
            foreach (var b in Building.All)
                if (b != null && b.IsPublicStore)
                    foreach (var raw in new[] { C.rawFish, C.rawMeat, C.goldOre }) b.Inventory.Take(raw, b.Inventory.Count(raw));
            int bread0 = Building.TreasuryCount(C.bread);
            int Baked() => f.Inventory.Count(C.bread) + Building.TreasuryCount(C.bread) - bread0 + (lo.Movement.Carrier.IsHolding && lo.Movement.Carrier.Held.Definition == C.bread ? lo.Movement.Carrier.Held.Amount : 0);
            lo.Needs.Satiety.Set(95f);
            store.Stock(C.grain, 3);
            store.Stock(C.wood, 3);
            Select(lo);
            OpenMenu(f);
            string m = MenuText();
            bool order = Choose("Fırında çalış");
            float fEnd = Time.realtimeSinceStartup + 25f, fNext = 0f;
            var fTrace = new List<string>();
            while (Time.realtimeSinceStartup < fEnd && !f.FurnaceWorking)
            {
                yield return null;
                if (Time.realtimeSinceStartup < fNext) continue;
                fNext = Time.realtimeSinceStartup + 1.5f;
                var j = lo.Movement.Worker.Current;
                fTrace.Add($"{P(lo.GroundPoint)} {(j != null ? j.Label : "iş yok")} yürüyor {lo.Movement.IsMoving}, elinde {(lo.Movement.Carrier.IsHolding ? lo.Movement.Carrier.Held.DisplayName : "-")}");
            }
            bool working = f.FurnaceWorking;
            if (!working) Line($"# fırın {P(f.GroundPoint)}, depo kapısı {P(store.DoorPoint)} (tahıl {store.Inventory.Count(C.grain)}, odun {store.Inventory.Count(C.wood)}), fırında tahıl {f.Inventory.Count(C.grain)}, odun {f.Inventory.Count(C.wood)}: {string.Join(" | ", fTrace)}");
            yield return WorldShot("furnace_work", f.GroundPoint + Vector2.up, 7f);
            int most = 0;
            yield return Until(() => { most = Mathf.Max(most, Baked()); return most >= 3; }, 40f);
            Check("BIN-016", order && working && most >= 3, $"Menü: {m}. Fırıncı malzemeyi depodan taşıdı, pişirdi: {most} Ekmek");
            // spoiled food in a furnace? the mine
            var mine = B(BuildingType.GoldMine, new Vector2(-8f, 1f));
            yield return Wait(0.2f);
            if (mine != null)
            {
                var m1 = V(new Vector2(-6f, -3f));
                var m2 = V(new Vector2(-7f, -3f));
                var m3 = V(new Vector2(-8f, -3f));
                Stat(m1, StatType.Mining, 2);
                Stat(m2, StatType.Mining, 18);
                Stat(m3, StatType.Mining, 2);
                int reserve = mine.MineReserve;
                Select(m1, m2);
                OpenMenu(mine);
                string mm = MenuText();
                Choose("Kaz (");
                yield return Until(() => mine.OccupantCount == 2, 20f);
                bool two = mine.OccupantCount == 2;
                // no Mine Chief (Mining 10) among them
                Stat(m2, StatType.Mining, 9);
                bool third = mine.Accepts(m3.Movement, out string why);
                yield return Wait(0.2f);
                Stat(m3, StatType.Mining, 10);
                bool chief = mine.Accepts(m3.Movement, out _);
                Stat(m2, StatType.Mining, 18);
                Check("BIN-022", two && !third && chief && mm.Contains("cevher kaldı"), $"Menü: {mm}. İçeride 2 köylü; üçüncü: {why}; Maden Şefi (Madencilik 10) ile üçüncü girebilir: {chief}");
                float a1 = StatEffects.MineSeconds(m1), a2 = StatEffects.MineSeconds(m2);
                Check("KOY-010", a2 < a1, $"Altın cevheri süresi: Madencilik 2 {F(a1)} sn, 18 {F(a2)} sn");
                TimeControl.SetSpeed(3);
                yield return Until(() => CountOnGround(C.goldOre, mine.DoorPoint, 3f) >= 3, 30f);
                TimeControl.SetSpeed(0);
                int ore = CountOnGround(C.goldOre, mine.DoorPoint, 3f);
                Check("BIN-022", ore >= 3 && mine.MineReserve < reserve, $"Kapının önünde {ore} altın cevheri yığıldı; kalan cevher {reserve} -> {mine.MineReserve}");
                yield return WorldShot("mine_ore", mine.DoorPoint, 7f);
                mine.ReleaseAll();
                mine.Remove();
            }
        }

        IEnumerator S_Fire()
        {
            var well = B(BuildingType.Well, new Vector2(-9f, 0f));
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var bushDef = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0];
            var v = V(new Vector2(-7f, -2f));
            yield return Wait(0.2f);
            var res = new List<string>();
            bool ok = true;
            foreach (var (what, need) in new[] { ("bush", 1), ("tree", 2), ("house", 3) })
            {
                WorldObject o = what == "bush" ? Put(bushDef, new Vector2(-3f, 0f)) : what == "tree" ? Put(treeDef, new Vector2(-3f, 0f)) : B(BuildingType.House, new Vector2(-4f, 0f));
                yield return Wait(0.2f);
                FireSystem.Ignite(o, false);
                int buckets = FireSystem.FireOf(o).BucketsLeft;
                Select(v);
                if (o is Building) Commands.OpenMenu(o, ScreenOf(o.GroundPoint), Selection().Selected); else OpenMenu(o);
                bool chosen = Choose("Söndür");
                bool carried = false;
                float end = Time.realtimeSinceStartup + 40f;
                TimeControl.SetSpeed(1);
                float freeze = WorldRules.Current.buildingBurnHours;
                while (FireSystem.IsOnFire(o) && Time.realtimeSinceStartup < end)
                {
                    if (v.Memory.carryingWater) carried = true;
                    var bf = FireSystem.FireOf(o);
                    if (bf != null) SetField(bf, "nextTick", Time.time + 60f);
                    if (bf != null) SetField(bf, "<FlameLeftHours>k__BackingField", freeze);
                    yield return null;
                }
                TimeControl.SetSpeed(0);
                bool good = chosen && carried && buckets == need && o != null && !FireSystem.IsOnFire(o) && FireSystem.IsWet(o);
                ok &= good;
                res.Add($"{o.DisplayName}: {buckets} kova{(good ? "" : " (!)")}");
                bool again = FireSystem.Ignite(o, false);
                if (again) ok = false;
                if (o != null) o.Remove();
                yield return null;
            }
            Check("BIN-018", ok, "Kuyudan kovayla söndürüldü: " + string.Join(", ", res) + "; ıslanan nesne o gün yeniden tutuşmadı");
            // burns out by itself (nobody near with a bucket)
            v.Movement.Worker.ClearJobs();
            v.Memory.carryingWater = false;
            v.transform.position = A + new Vector2(-13f, -8f);
            foreach (var o in Things(A, 16f, x => x is Building)) o.Remove();
            foreach (var r in residents) if (r != null) r.Memory.manualHold = true;
            var h = B(BuildingType.House, new Vector2(4f, 0f));
            yield return Wait(0.2f);
            FireSystem.Ignite(h, false);
            float t0 = GameClock.Now;
            yield return WorldShot("house_fire", h.GroundPoint + Vector2.up, 7f);
            TimeControl.SetSpeed(1);
            yield return Until(() => !FireSystem.IsOnFire(h), 60f);
            TimeControl.SetSpeed(0);
            Check("BIN-027", h != null && Mathf.Abs(GameClock.Now - t0 - W.buildingBurnHours) < 0.08f, $"Yanan ev {F(GameClock.Now - t0)} oyun saatinde kendiliğinden söndü (ayar {F(W.buildingBurnHours)}; suyla söndürüldü: {FireSystem.IsWet(h)}); canı {h.Health}/{h.MaxHealth}");
            foreach (var r in residents) if (r != null) r.Memory.manualHold = false;
            h.Remove();
            // smouldering, then flames, then the neighbours
            var trees = new List<WorldObject>();
            for (int x = 0; x < 5; x++) for (int y = 0; y < 4; y++) trees.Add(Put(treeDef, new Vector2(2f + x, -6f + y)));
            var bushes = new List<WorldObject>();
            for (int x = 0; x < 5; x++) bushes.Add(Put(bushDef, new Vector2(2f + x, -2f)));
            yield return Wait(0.2f);
            var src = trees[7];
            FireSystem.Ignite(src, true);
            bool smoke = FireSystem.FireOf(src).Stage == FireStage.Smoldering;
            float s0 = GameClock.Now;
            TimeControl.SetSpeed(2);
            yield return Until(() => FireSystem.FireOf(src) != null && FireSystem.FireOf(src).Stage == FireStage.Burning, 20f);
            float took = GameClock.Now - s0;
            int most = 0;
            float end2 = Time.realtimeSinceStartup + 25f;
            bool bushToo = false;
            while (Time.realtimeSinceStartup < end2)
            {
                int n = 0;
                foreach (var o in trees) if (o != null && FireSystem.IsOnFire(o)) n++;
                foreach (var o in bushes) if (o != null && FireSystem.IsOnFire(o)) { n++; bushToo = true; }
                most = Mathf.Max(most, n);
                if (most > 5 && bushToo) break;
                yield return null;
            }
            TimeControl.SetSpeed(0);
            yield return WorldShot("forest_fire", A + new Vector2(4f, -3f), 10f);
            Check("BIN-028", smoke && Mathf.Abs(took - W.smolderHours) < 0.15f && most > 1, $"Tüten ağaç {F(took)} oyun saati sonra alev aldı; aynı anda en çok {most} nesne yandı");
            Check("TRM-013", most > 1 && bushToo, $"Ateş komşu ağaçlara ve çalılara yayıldı (aynı anda {most})");
            foreach (var o in trees) if (o != null) { FireSystem.Extinguish(o, false); }
            foreach (var o in bushes) if (o != null) { FireSystem.Extinguish(o, false); }
            // what can burn
            var types = new List<string>();
            foreach (var b in new[] { BuildingType.House, BuildingType.Storage, BuildingType.Fence, BuildingType.Gate, BuildingType.TorchPole, BuildingType.School, BuildingType.ArmyHouse, BuildingType.Scarecrow, BuildingType.Church, BuildingType.Tower, BuildingType.Well, BuildingType.Campfire })
            {
                if (BDef(b) == null) continue;
                ClearArena();
                var x = B(b, Vector2.zero);
                yield return null;
                types.Add($"{x.DisplayName} {(FireSystem.IsFlammable(x) ? "yanar" : "yanmaz")}");
            }
            var grass = Put(PaletteOf(d => d.Kind == WorldObjectKind.Grass)[0], new Vector2(5f, 5f));
            types.Add($"{grass.DisplayName} {(FireSystem.IsFlammable(grass) ? "yanar" : "yanmaz")}");
            var field = B(BuildingType.Field, new Vector2(5f, -5f));
            var plot = BuildingFeatures.Of<FieldPlot>(field);
            bool f0 = FireSystem.IsFlammable(field);
            var fs = Get(plot, "st");
            SetField(fs, "stage", (int)FieldStage.Ripe);
            types.Add($"olgun Tarla {(FireSystem.IsFlammable(field) ? "yanar" : "yanmaz")}, boş Tarla {(f0 ? "yanar" : "yanmaz")}");
            Check("TRM-013", FireSystem.IsFlammable(grass) && FireSystem.IsFlammable(field), string.Join(", ", types));
            // campfire and torch pole: only pictures
            ClearArena();
            var camp = B(BuildingType.Campfire, new Vector2(-2f, 0f));
            var pole = B(BuildingType.TorchPole, new Vector2(2f, 0f));
            var guest = V(new Vector2(0f, -1f));
            yield return Wait(0.4f);
            float hp = guest.Needs.Health.current;
            Select(guest);
            OpenMenu(camp);
            string cm = MenuText();
            yield return WorldShot("campfire_pole", A, 6f);
            yield return Hours(3f);
            Check("BIN-024", Mathf.Approximately(guest.Needs.Health.current, hp) && camp.GetComponentInChildren<TorchLight>() == null && pole.GetComponentInChildren<TorchLight>() == null && cm.IndexOf("odun", StringComparison.OrdinalIgnoreCase) < 0, $"Kamp ateşi menüsü: {cm}; ışık halesi yok, yanındaki köylünün canı değişmedi");
            if (well != null) well.Remove();
        }

        IEnumerator S_TorchGoblinDummy()
        {
            // a torch goblin sets every flammable building alight before it falls (the Kukla too)
            var res = new List<string>();
            bool all = true;
            foreach (var t in new[] { BuildingType.Scarecrow, BuildingType.Scarecrow, BuildingType.Fence, BuildingType.House, BuildingType.Storage })
            {
                ClearArena();
                var b = B(t, new Vector2(2f, 0f));
                yield return Wait(0.2f);
                var g = G(GoblinType.Torch, new Vector2(0.5f, -0.3f), 5);
                g.Brain.enabled = false;
                bool burned = false;
                int blows = 0;
                int max = b.MaxHealth;
                while (b != null && b.Phase == BuildingPhase.Complete && !b.IsDepleted && blows < 400)
                {
                    Call(g.Brain, "Strike", b, g.BaseDamage);
                    blows++;
                    if (FireSystem.IsOnFire(b)) { burned = true; break; }
                }
                float left = b != null ? b.Health / (float)max : 0f;
                all &= burned;
                res.Add($"{(b != null ? b.DisplayName : t.ToString())}: {blows} vuruşta tutuştu={burned} (canı %{F(left * 100f, "0")})");
                if (t == BuildingType.Scarecrow && burned)
                {
                    yield return WorldShot("dummy_fire", b.GroundPoint + Vector2.up * 0.5f, 4f);
                    TimeControl.SetSpeed(1);
                    float h0 = b.Health;
                    yield return Until(() => b == null || !FireSystem.IsOnFire(b), 60f);
                    TimeControl.SetSpeed(0);
                    Check("BIN-034", b == null || b.Health < h0 || b.Phase == BuildingPhase.Destroyed, $"Yanan Kukla'nın canı {F(h0, "0")} -> {(b == null ? "yok oldu" : b.Health + " (" + b.Phase + ")")}");
                }
                g.Despawn();
                if (b != null) b.Remove();
            }
            Check("BIN-034", all, "Meşaleli goblin yanabilen her binayı yıkılmadan önce tutuşturdu: " + string.Join("; ", res));
        }

        IEnumerator S_Dummy()
        {
            var d = B(BuildingType.Scarecrow, new Vector2(2f, 1f));
            var s = V(new Vector2(0f, 0f), VillagerRole.Warrior);
            Stat(s, StatType.Sword, 3);
            Stat(s, StatType.Archery, 3);
            yield return Wait(0.2f);
            GameModeManager.Instance.SetMode(GameMode.Developer);
            int hp = d.Health;
            float x0 = s.Stats.Xp(StatType.Sword);
            Select(s);
            OpenMenu(d);
            string m = MenuText();
            Choose("Burada çalış");
            yield return Until(() => s.Stats.Xp(StatType.Sword) > x0, 15f);
            float x1 = s.Stats.Xp(StatType.Sword);
            yield return Until(() => s.Stats.Xp(StatType.Sword) > x1, 5f);
            float x2 = s.Stats.Xp(StatType.Sword);
            float mult = s.XpMultiplier(StatType.Sword);
            Check("BIN-031", Mathf.Abs(x2 - x1 - SS.dummyHitXp * mult) < 0.2f && d.Health == hp, $"Menü: {m}. Talim vuruşu başına {F(x2 - x1)} XP (3 x çarpan {F(mult)}); Kukla'nın canı değişmedi ({d.Health}/{d.MaxHealth})");
            yield return Hours(6f);
            Check("KLD-021", d.Health == hp && d.Phase == BuildingPhase.Complete, $"6 oyun saati talimden sonra Kukla'nın canı {d.Health}/{d.MaxHealth}, ayakta");
            GameModeManager.Instance.SetMode(GameMode.Default);
            s.Movement.Worker.ClearJobs();
            var a = V(new Vector2(-3f, 0f), VillagerRole.Archer);
            Stat(a, StatType.Archery, 4);
            float y0 = a.Stats.Xp(StatType.Archery);
            Order(a, new AttackJob(new List<ICombatTarget> { d }, true));
            yield return Until(() => a.Stats.Xp(StatType.Archery) > y0, 20f);
            Check("BIN-032", a.Stats.Xp(StatType.Archery) > y0 && d.Health == hp, $"Okçunun oku kuklaya değdi: Okçuluk deneyimi +{F(a.Stats.Xp(StatType.Archery) - y0)}, kuklanın canı {d.Health}");
            yield return WorldShot("dummy_archer", A, 7f);
            // five soldiers, one dummy, free time
            a.Movement.Worker.ClearJobs();
            var many = new List<Villager> { s, a };
            for (int i = 0; i < 3; i++) many.Add(V(new Vector2(-2f + i, -3f), i == 0 ? VillagerRole.Lancer : VillagerRole.Warrior));
            foreach (var v in many) { v.Memory.manualHold = false; v.Movement.Worker.ClearJobs(); Stat(v, StatType.Sword, 3); Stat(v, StatType.Spear, 3); }
            // the only dummy near them: the others of the world do not count here
            Clock(GameClock.Today, 18.3f);
            int most = 0;
            var others = new HashSet<string>();
            float end = Time.realtimeSinceStartup + 14f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                int n = JobTargets.Count(d, null);
                most = Mathf.Max(most, n);
                foreach (var v in many) if (!(v.Movement.Worker.Current is AttackJob)) others.Add(v.Brain.Doing);
            }
            yield return WorldShot("dummy_five", A, 9f);
            Check("BIN-033", most == SS.dummyMaxSoldiers && others.Count > 0, $"5 askerin serbest zamanında kuklada en çok {most} asker; ötekiler: {Names(others)}");
            // attack order: like any building
            Clock(GameClock.Today, 9f);
            foreach (var v in many) { v.Memory.manualHold = true; v.Movement.Worker.ClearJobs(); }
            Select(s);
            OpenMenu(d);
            string m2 = MenuText();
            bool attack = Choose("Saldır") || Choose("Yık");
            yield return Until(() => d.Health < hp, 15f);
            int after = d.Health;
            d.SetHealth(Mathf.Min(d.Health, 8));
            yield return Until(() => d == null || d.Phase == BuildingPhase.Destroyed, 15f);
            bool fell = d != null && d.Phase == BuildingPhase.Destroyed;
            string look = d != null ? SpriteOf(d) : "-";
            // the order goes on until the ruin is gone, too: the same on a house
            float t9 = Time.realtimeSinceStartup;
            yield return Until(() => d == null, 60f);
            float d1 = Time.realtimeSinceStartup - t9;
            var h2 = B(BuildingType.House, new Vector2(5f, 3f));
            yield return Wait(0.2f);
            Select(s);
            OpenMenu(h2);
            bool attack2 = Choose("Saldır") || Choose("Yık");
            yield return Until(() => h2.Health < h2.MaxHealth, 20f);
            h2.SetHealth(8);
            yield return Until(() => h2 == null || h2.Phase == BuildingPhase.Destroyed, 20f);
            bool fell2 = h2 != null && h2.Phase == BuildingPhase.Destroyed;
            if (h2 != null) h2.SetHealth(8);
            yield return Until(() => h2 == null, 30f);
            Check("BIN-034", attack && after < hp && fell && d == null && attack2 && fell2 && h2 == null, $"Menü: {m2}. Saldır emri: can {hp} -> {after}; canı bitince yıkık hâle düştü ({fell}, {look}), emir sürünce {F(d1)} sn sonra kalıntısı da yok oldu. Ev'de aynı emir aynı sırayla işledi (yıkık: {fell2}, sonra yok: {h2 == null})");
        }

        IEnumerator S_FenceAndTower()
        {
            // a pen of fences with a gate
            var fence = BDef(BuildingType.Fence);
            var gate = BDef(BuildingType.Gate);
            var c = MapData.WorldToCell(A + new Vector2(-6f, -2f));
            Building door = null;
            for (int x = 0; x <= 5; x++)
            for (int y = 0; y <= 5; y++)
            {
                if (x > 0 && x < 5 && y > 0 && y < 5) continue;
                bool isGate = y == 0 && x == 2;
                var b = WorldObjectFactory.Create(isGate ? gate : fence, c + new Vector2Int(x, y), Vector2.zero, null, Map) as Building;
                if (isGate) door = b;
            }
            Vector2 mid = MapData.CellCenter(c + new Vector2Int(2, 2)) + new Vector2(0.5f, 0.5f);
            var sheep = SheepHerds.Ensure().Add(mid, -8, mid, SheepColor.DirtyWhite);
            var v = V(new Vector2(-4f, -7f));
            yield return Wait(0.3f);
            var w = new Walk();
            Go(v, mid);
            yield return Track(v.Movement, mid, 15f, w);
            bool through = w.End < 0.6f;
            Go(v, A + new Vector2(2f, 0f));
            yield return Until(() => !v.Movement.IsMoving, 10f);
            bool outAgain = Vector2.Distance(v.GroundPoint, A + new Vector2(2f, 0f)) < 0.6f;
            // the sheep tries for a long time (frightened and sent out)
            float end = Time.realtimeSinceStartup + 10f;
            bool escaped = false;
            TimeControl.SetSpeed(1);
            while (Time.realtimeSinceStartup < end && sheep != null)
            {
                sheep.WalkTowards(MapData.CellCenter(c + new Vector2Int(2, -4)), 2.4f);
                yield return null;
                Vector2 p = sheep.transform.position;
                if (p.x < c.x - 0.2f || p.x > c.x + 6.2f || p.y < c.y - 0.2f || p.y > c.y + 6.2f) escaped = true;
            }
            TimeControl.SetSpeed(0);
            yield return WorldShot("pen", MapData.CellCenter(c + new Vector2Int(3, 3)), 9f);
            Check("BIN-020", through && outAgain && !escaped, $"Köylü kapıdan girdi ve çıktı ({through}/{outAgain}); koyun 10 sn kapıya sürüldü, dışarı çıkamadı ({!escaped})");
            door.Remove();
            WorldObjectFactory.Create(fence, c + new Vector2Int(2, 0), Vector2.zero, null, Map);
            yield return Wait(0.2f);
            w = new Walk();
            Go(v, mid);
            yield return Track(v.Movement, mid, 12f, w);
            Check("BIN-020", w.End > 1f, $"Kapısız ağıla köylü giremedi (hedefe {F(w.End)} hücre kala durdu)");
            if (sheep != null) Object.Destroy(sheep.gameObject);
            ClearArena();
            // the archers' tower
            var t = B(BuildingType.Tower, new Vector2(3f, 0f));
            var a = V(new Vector2(0f, -2f), VillagerRole.Archer);
            Stat(a, StatType.Archery, 5);
            yield return Wait(0.2f);
            int hp0 = t.MaxHealth;
            Select(a);
            OpenMenu(t);
            string m = MenuText();
            Choose("Kuleye çık");
            yield return Until(() => a.Movement.IsPerched, 15f);
            bool up = a.Movement.IsPerched;
            float mult = t.RangeMultiplierFor(a.Movement);
            int hp1 = t.MaxHealth;
            yield return WorldShot("tower_archer", t.GroundPoint + Vector2.up * 1.5f, 7f);
            Commands.OpenUnitMenu(a.Movement, ScreenOf(a.GroundPoint), Selection().Selected);
            string um = MenuText();
            yield return Wait(0.3f);
            Choose("Sola dön");
            bool left = a.Movement.Body.flipX;
            yield return Wait(0.3f);
            Commands.OpenUnitMenu(a.Movement, ScreenOf(a.GroundPoint), Selection().Selected);
            Choose("Sağa dön");
            bool right = !a.Movement.Body.flipX;
            var g = G(GoblinType.Normal, new Vector2(-6f, 0f));
            g.Brain.enabled = false;
            float gh = g.Health;
            Order(a, new AttackJob(new List<ICombatTarget> { g }));
            yield return Until(() => g == null || g.Health < gh, 15f);
            bool shot = (g == null || g.Health < gh) && a.Movement.IsPerched;
            Commands.OpenUnitMenu(a.Movement, ScreenOf(a.GroundPoint), Selection().Selected);
            Choose("Kuleden in");
            yield return Wait(0.3f);
            Check("BIN-021", up && Mathf.Approximately(mult, 2f) && hp1 - hp0 == t.Info.mannedHealthBonus && left && right && shot && !a.Movement.IsPerched && t.MaxHealth == hp0, $"Menü: {m}; kulede: {um}. Menzil x{F(mult)}, kule canı {hp0} -> {hp1} (+{hp1 - hp0}); sola {left}, sağa {right}; kuleden 9 hücredeki goblini vurdu {shot}; indi {!a.Movement.IsPerched}");
        }

        IEnumerator S_BuildingWindows()
        {
            HoldResidents();
            var house = B(BuildingType.House, new Vector2(3f, 1f));
            var v = V(new Vector2(0f, -1f));
            var s = V(new Vector2(1f, -1f), VillagerRole.Warrior);
            yield return Wait(0.2f);
            Select(v, s);
            OpenMenu(house);
            string m = MenuText();
            bool go = Choose("Gir");
            yield return Until(() => v.Movement.IsHidden && s.Movement.IsHidden, 12f);
            int inside = house.OccupantCount;
            BuildingWindows.Instance.ShowCharacters(house);
            yield return Wait(0.3f);
            yield return Shot("house_people");
            // capacity
            var extra = new List<Villager>();
            string why = "";
            int cap = house.Capacity;
            for (int i = 0; i < cap + 2; i++)
            {
                var x = V(new Vector2(-3f + i, -3f));
                extra.Add(x);
                yield return null;
                if (!house.Enter(x.Movement)) { house.Accepts(x.Movement, out why); break; }
            }
            Check("BIN-035", go && inside == 2 && HasEntryIn(m, "Köylü listesi") && HasEntryIn(m, "Envanter") && HasEntryIn(m, "Ganimeti depola") && house.OccupantCount == cap && why.StartsWith(Building.FullReason), $"Menü: {m}. Gir: {inside} kişi girdi; kapasite {cap} dolunca: \"{why}\"");
            var church = B(BuildingType.Church, new Vector2(-6f, 2f));
            var barracks = B(BuildingType.ArmyHouse, new Vector2(8f, 3f));
            yield return Wait(0.2f);
            house.ReleaseAll();
            house.Accepts(v.Movement, out _);
            var rules = new List<string>();
            foreach (var b in new[] { house, church, barracks })
                foreach (var u in new[] { v, s })
                {
                    bool can = b.Accepts(u.Movement, out string r);
                    rules.Add($"{b.DisplayName}/{VillagerRoles.Name(u.Role)}: {(can ? "girer" : r)}");
                }
            Note("BIN-035", string.Join("; ", rules));
            Check("BIN-035", rules.Count == 6, "Kim nereye girebilir denetlendi");
            // Kışla
            Stat(v, StatType.Archery, 3);
            Stat(v, StatType.Sword, 0);
            var idle = v.Movement.Animations;
            Select(v);
            OpenMenu(barracks);
            string bm = MenuText();
            Choose("Kuşan: Okçu");
            yield return Until(() => ReferenceEquals(v.Movement.Host, barracks), 20f);
            Note("BIN-038", $"kışlada: {ReferenceEquals(v.Movement.Host, barracks)}, iş {(v.Movement.Worker.Current != null ? v.Movement.Worker.Current.Label : "yok")}, yapan {v.Brain.Doing}, {P(v.GroundPoint)} -> kapı {P(barracks.DoorPoint)}");
            float t0 = Time.time;
            yield return Until(() => v.Role == VillagerRole.Archer, 12f);
            float took = Time.time - t0;
            yield return Wait(0.3f);
            Check("BIN-038", v.Role == VillagerRole.Archer && Mathf.Abs(took - C.equipSeconds) < 0.6f && v.Movement.Animations != idle, $"Menü: {bm}. Kuşan: Okçu {F(took)} sn sürdü; sınıf {VillagerRoles.Name(v.Role)}");
            var weak = V(new Vector2(5f, -2f));
            Stat(weak, StatType.Sword, 0);
            barracks.Enter(weak.Movement);
            BuildingWindows.Instance.ShowCharacters(barracks);
            yield return Wait(0.3f);
            yield return Shot("barracks_gear");
            barracks.Release(weak.Movement);
            Select(weak);
            OpenMenu(barracks);
            bool offered = false;
            foreach (var e in MenuEntries()) if (e.on && e.label.StartsWith("Kuşan: Kılıç")) offered = true;
            string wm = MenuText();
            CloseWindows();
            Order(weak, new EquipJob(barracks, VillagerRole.Warrior));
            yield return Wait(18f);
            Check("BIN-038", !offered && weak.Role == VillagerRole.Villager, $"Kılıcı 0 olan köylü kılıç kuşanamadı (menü: {wm}; sonuç: {VillagerRoles.Name(weak.Role)})");
            Select(v);
            OpenMenu(barracks);
            Choose("Teçhizatı çıkar");
            yield return Until(() => v.Role == VillagerRole.Villager, 25f);
            Check("BIN-038", v.Role == VillagerRole.Villager, "Teçhizatı çıkar: yeniden köylü oldu");
            // Kilise
            weak.Movement.Worker.ClearJobs();
            church.Enter(weak.Movement);
            Stat(weak, StatType.Health, 1);
            Stat(weak, StatType.Hunger, 1);
            weak.Needs.Health.Set(10f);
            float h0 = weak.Needs.Health.current;
            float g0 = GameClock.Now;
            yield return Hours(4f);
            float gain = (weak.Needs.Health.current - h0) / (GameClock.Now - g0);
            Check("BIN-040", Mathf.Abs(gain - 3f) < 0.35f, $"Kilisede saatte +{F(gain)} can (yerin etkisi {F(((VillagerEffects)Get(weak, "effects")).HealthPerHour)})");
            BuildingWindows.Instance.ShowCharacters(church);
            yield return Wait(0.3f);
            yield return Shot("church_step1");
            SetField(BuildingWindows.Instance, "priestPending", weak);
            yield return Wait(0.2f);
            yield return Shot("church_step2");
            Stat(weak, StatType.Mining, 5);
            Stat(weak, StatType.Defense, 4);
            weak.SetRole(VillagerRole.Priest);
            bool zero = true;
            foreach (var st in StatInfo.Work) if (weak.Stats.Base(st) != 0) zero = false;
            foreach (var st in StatInfo.War) if (weak.Stats.Base(st) != 0) zero = false;
            church.Release(weak.Movement);
            Select(weak);
            OpenMenu(barracks);
            bool back = HasEntry("Kuşan") || HasEntry("Teçhizatı çıkar");
            Check("BIN-039", zero && weak.Stats.Base(StatType.Healing) == 1 && weak.Stats.Base(StatType.Defense) == 4 && !back, $"İki adımlı onay church_step1/2 resimlerinde. Rahip: iş ve silah statları 0 ({zero}), Şifa {weak.Stats.Base(StatType.Healing)}, Savunma aynı; Kışla'da geri dönüş satırı {(back ? "var" : "yok")}");
            // Okul
            church.Remove();
            barracks.Remove();
            house.Remove();
            var school = B(BuildingType.School, new Vector2(3f, 1f));
            var store = B(BuildingType.Storage, new Vector2(-4f, 1f));
            var pupil = V(new Vector2(0f, -3f), VillagerRole.Villager, null, false);
            Stat(pupil, StatType.Woodcutting, 3);
            yield return Wait(0.2f);
            var cost = TrainingService.Cost(pupil, StatType.Woodcutting);
            foreach (var c in cost) store.Stock(c.item, c.amount + 5);
            bool early = TrainingService.CanStart(pupil, school, StatType.Woodcutting, out string reason);
            CharacterWindows.Ensure().ShowTraining(pupil, school);
            yield return Wait(0.3f);
            yield return Shot("school_window");
            bool ask = TrainingService.CanRequest(pupil, school, StatType.Woodcutting);
            TrainingService.RequestCost(pupil, school, StatType.Woodcutting);
            // a hauler brings it
            var hauler = V(new Vector2(-2f, -3f), VillagerRole.Villager, null, false);
            Stat(hauler, StatType.Efficiency, 5);
            foreach (var st in WorkTypes.All) { hauler.SetPriority(st, st == StatType.Efficiency ? 1 : 0); pupil.SetPriority(st, 0); }
            Clock(GameClock.Today, 8f);
            TimeControl.SetSpeed(2);
            yield return Until(() => TrainingService.CanStart(pupil, school, StatType.Woodcutting, out _), 45f);
            TimeControl.SetSpeed(0);
            var inSchool = new List<string>();
            foreach (var c in cost) inSchool.Add($"{c.item.DisplayName} {school.Inventory.Count(c.item)}/{c.amount}");
            int treasury0 = 0;
            foreach (var c in cost) treasury0 += Building.TreasuryCount(c.item);
            bool start = TrainingService.Start(pupil, school, StatType.Woodcutting);
            int left = 0, treasury1 = 0;
            foreach (var c in cost) { left += school.Inventory.Count(c.item); treasury1 += Building.TreasuryCount(c.item); }
            Check("BIN-036", !early && ask && start && left == 0 && treasury0 == treasury1, $"Okulun deposu boşken: \"{reason}\"; \"Depolardan iste\" ile taşıyıcı getirdi ({string.Join(", ", inSchool)}); bedel okulun deposundan ödendi, krallığın deposu değişmedi");
            CharacterWindows.Ensure().ShowTraining(null, null);
            Clock(GameClock.Today, 8f);
            pupil.Needs.Satiety.Set(100f);
            pupil.SetMoodShare(0.8f);
            string wasDoing = pupil.Brain.Doing;
            // he may have walked far in the meantime (fishing): he starts next to the school
            if (pupil.Movement.Carrier != null && pupil.Movement.Carrier.IsHolding) pupil.Movement.Carrier.DropHere();
            pupil.Movement.Worker.ClearJobs();
            pupil.transform.position = A + new Vector2(0f, -3f);
            float wait = Time.realtimeSinceStartup + 25f, next = 0f;
            var steps = new List<string>();
            while (Time.realtimeSinceStartup < wait && !ReferenceEquals(pupil.Movement.Host, school))
            {
                yield return null;
                if (Time.realtimeSinceStartup < next) continue;
                next = Time.realtimeSinceStartup + 2f;
                var j = pupil.Movement.Worker.Current;
                steps.Add($"{P(pupil.GroundPoint)} {(j != null ? j.GetType().Name : "-")} yürüyor {pupil.Movement.IsMoving} başarısız {JobTargets.RecentlyFailed(school)} {pupil.Brain.Doing}");
            }
            if (!ReferenceEquals(pupil.Movement.Host, school)) Line($"# okul kapısı {P(school.DoorPoint)}: {string.Join(" | ", steps)}");
            pupil.Needs.Satiety.Set(100f);
            bool went = ReferenceEquals(pupil.Movement.Host, school);
            yield return Hours(5f);
            string doing = pupil.Brain.Doing;
            var p = pupil.Stats.Progress(StatType.Woodcutting);
            float hours = p.trainingHours;
            bool learning = pupil.Brain.Activity == Activity.Training;
            TrainingService.Stop(pupil);
            yield return Hours(1f);
            bool kept = Mathf.Abs(p.trainingHours - hours) < 0.1f && p.trainingPaid;
            Check("BIN-036", learning && hours > 3f && kept, $"Köylü okulda eğitildi (önce: {wasDoing}, okula girdi: {went}, sonra: {doing}); {F(hours)} saat birikti; durdurulunca ilerleme korundu ({F(p.trainingHours)}), yeniden bedel istenmiyor ({p.trainingPaid})");
            // experience of a finished training
            int lvl = p.level;
            float need = SS.XpToNext(lvl);
            float before = p.xp;
            TrainingService.Start(pupil, school, StatType.Woodcutting);
            p.trainingHours = TrainingService.HoursFor(pupil, StatType.Woodcutting) - 0.01f;
            TrainingService.Tick(pupil, 0.02f);
            Check("BIN-037", Mathf.Abs(p.xp - before - need * 0.2f) < 2f && p.trainings == 1, $"Biten eğitim {F(p.xp - before)} deneyim verdi = sonraki seviyenin ({F(need)}) %{F((p.xp - before) / need * 100f)}'i; eğitim kademesi {p.trainings}");
        }

        static bool HasEntryIn(string menuText, string part) => menuText.IndexOf(part, StringComparison.CurrentCulture) >= 0;

        IEnumerator S_Field()
        {
            HoldResidents();
            var fDef = BDef(BuildingType.Field);
            var f = B(BuildingType.Field, new Vector2(2f, -1f));
            var well = B(BuildingType.Well, new Vector2(-5f, 2f));
            var store = B(BuildingType.Storage, new Vector2(-5f, -3f));
            var v = V(new Vector2(-1f, 0f));
            Stat(v, StatType.Farming, 4);
            store.Stock(C.seed, 40);
            yield return Wait(0.3f);
            var plot = BuildingFeatures.Of<FieldPlot>(f);
            var stages = new List<string> { plot.Stage.ToString() };
            Select(v);
            OpenMenu(f);
            string m0 = MenuText();
            Choose("Ekin: Sebze");
            OpenMenu(f);
            Choose("Ekin: Tahıl");
            OpenMenu(f);
            Choose("Sür");
            yield return Until(() => plot.Stage == FieldStage.Tilled, 60f);
            stages.Add(plot.Stage.ToString());
            OpenMenu(f);
            string m1 = MenuText();
            bool sow = Choose("Tohum ek");
            yield return Wait(0.5f);
            Note("BIN-019", $"tohum: {sow}, iş {(v.Movement.Worker.Current != null ? v.Movement.Worker.Current.Label : "yok")}, yapan {v.Brain.Doing}, depoda tohum {store.Inventory.Count(C.seed)}");
            var trace = new List<string>();
            float tEnd = Time.realtimeSinceStartup + 60f;
            while (plot.Stage != FieldStage.Growing && Time.realtimeSinceStartup < tEnd)
            {
                var j = v.Movement.Worker.Current;
                trace.Add($"{P(v.GroundPoint)} {(j != null ? j.Label + " leg " + Get(j, "leg") : "iş yok")} {v.Brain.Doing}");
                yield return Wait(1.5f);
            }
            if (plot.Stage != FieldStage.Growing) Note("BIN-019", $"tarla {f.WorkBox}, depo kapısı {P(store.DoorPoint)}: " + string.Join(" | ", trace.GetRange(0, Mathf.Min(14, trace.Count))));
            Select(v);
            stages.Add(plot.Stage.ToString());
            float need = (float)Get(Get(plot, "st"), "needHours");
            float mult = StatEffects.GrowthMultiplier(4);
            // two days in steps, so the farmer does not starve in between
            for (int i = 0; i < 4; i++)
            {
                Jump(11.75f);
                v.Needs.Satiety.Set(95f);
                yield return null;
                v.Needs.Satiety.Set(95f);
                v.Needs.Health.Set(v.MaxHealth);
            }
            bool thirsty47 = plot.Thirsty;
            Jump(2f);
            v.Needs.Satiety.Set(95f);
            bool thirsty49 = plot.Thirsty;
            // (a night went by: the kingdom's people woke up and would water the field)
            HoldResidents();
            // the hours jumped over are grown in the next frames (up to the moment it got thirsty)
            for (int i = 0; i < 5; i++) yield return null;
            yield return Wait(0.5f);
            float g0 = (float)Get(Get(plot, "st"), "growth");
            yield return Hours(1f);
            float g1 = (float)Get(Get(plot, "st"), "growth");
            OpenMenu(f);
            string m2 = MenuText();
            bool water = Choose("Sula");
            yield return Until(() => !plot.Thirsty, 40f);
            float g2 = (float)Get(Get(plot, "st"), "growth");
            yield return Hours(2f);
            float g3 = (float)Get(Get(plot, "st"), "growth");
            Check("TRM-002", !thirsty47 && thirsty49 && g1 - g0 < 0.05f && water && Mathf.Abs(g3 - g2 - 2f) < 0.3f && Mathf.Abs(need - 48f / mult) < 0.5f, $"48 saat sonra susadı; susuzken 1 saatte {F(g1 - g0)}, sulanınca 2 saatte {F(g3 - g2)} saat büyüdü; olgunlaşma {F(need)} saat = 48 / {F(mult)}");
            SetField(Get(plot, "st"), "growth", need - 0.3f);
            yield return Hours(0.6f);
            stages.Add(plot.Stage.ToString());
            yield return WorldShot("field_ripe", f.GroundPoint + Vector2.up, 7f);
            // the hours went by quickly: he may be asleep at home by now
            if (v.Movement.Host is Building bed) bed.Release(v.Movement);
            v.transform.position = f.GroundPoint + new Vector2(-3f, 0f);
            Clock(GameClock.Today, 9f);
            yield return Wait(0.2f);
            Select(v);
            OpenMenu(f);
            string m3 = MenuText();
            Choose("Hasat et");
            yield return Until(() => plot.Stage == FieldStage.Tilled, 60f);
            stages.Add(plot.Stage.ToString());
            int got = CountOnGround(C.grain, f.GroundPoint, 5f);
            Check("BIN-019", string.Join(",", stages) == "Untilled,Tilled,Growing,Ripe,Tilled" && got >= 8 && got <= 14, $"Evreler: {string.Join(" > ", stages)}; hasat {got} Tahıl. Menüler: {m0} | {m1} | {m2} | {m3}");
            Check("TRM-002", got >= 8 && got <= 14, $"Hasatta {got} ürün");
            // walk over it
            var w = new Walk();
            v.Movement.Worker.ClearJobs();
            v.transform.position = f.GroundPoint + new Vector2(-3f, 1.2f);
            Vector2 goal = f.GroundPoint + new Vector2(3f, 1.2f);
            Go(v, goal);
            yield return Track(v.Movement, goal, 8f, w);
            Check("BIN-019", w.End < 0.3f && w.Length < 6.6f, $"Tarlanın üstünden dümdüz yürüdü ({F(w.Length)} hücre)");
            // Harvest Calendar: a seed comes back in one of ten
            Stat(v, StatType.Farming, 5);
            int back = 0, twice = 0;
            for (int i = 0; i < 400; i++)
            {
                SetField(Get(plot, "st"), "stage", (int)FieldStage.Ripe);
                SetField(Get(plot, "st"), "points", 0f);
                plot.Harvest(1000, v);
                foreach (var o in Things(f.GroundPoint, 6f, x => x.Definition.Kind == WorldObjectKind.Item))
                {
                    if (o.Definition == C.seed) back += Mathf.Max(1, o.Amount);
                    o.Remove();
                }
                if (i % 40 == 0) yield return null;
            }
            _ = twice;
            Check("TRM-003", back >= 22 && back <= 60, $"Çiftçilik 5 ile 400 hasatta {back} tohum geri geldi (%{F(back / 4f)}; beklenen %10)");
            var low = V(new Vector2(-2f, 2f));
            Stat(low, StatType.Farming, 4);
            int back4 = 0;
            for (int i = 0; i < 100; i++)
            {
                SetField(Get(plot, "st"), "stage", (int)FieldStage.Ripe);
                Stat(low, StatType.Farming, 4);
                plot.Harvest(1000, low);
                foreach (var o in Things(f.GroundPoint, 6f, x => x.Definition.Kind == WorldObjectKind.Item)) { if (o.Definition == C.seed) back4++; o.Remove(); }
                if (i % 40 == 0) yield return null;
            }
            Check("TRM-003", back4 == 0, $"Çiftçilik 4 ile 100 hasatta geri gelen tohum: {back4}");
            // the four seasons
            var grow = new List<string>();
            var rot = new List<string>();
            float first = -1f, firstRot = -1f;
            bool same = true;
            foreach (int day in new[] { 5, 25, 45, 65 })
            {
                Clock(day, 9f);
                SetField(Get(plot, "st"), "stage", (int)FieldStage.Tilled);
                plot.Plant(low);
                float a0 = (float)Get(Get(plot, "st"), "growth");
                float n0 = GameClock.Now;
                yield return Hours(1.5f);
                float rate = ((float)Get(Get(plot, "st"), "growth") - a0) / (GameClock.Now - n0);
                store.Inventory.Clear();
                store.Stock(C.rawMeat, 2);
                float d0 = store.Inventory.Slot(C.rawMeat).SoonestDays;
                Clock(day, 23.95f);
                yield return Until(() => GameCalendar.Hour < 1f, 8f);
                yield return null;
                float lost = d0 - store.Inventory.Slot(C.rawMeat).SoonestDays;
                grow.Add($"{Tr.Season(GameCalendar.SeasonOfDay(day))} x{F(rate)}");
                rot.Add($"{F(lost)}");
                if (first < 0f) { first = rate; firstRot = lost; }
                if (Mathf.Abs(rate - first) > 0.05f || !Mathf.Approximately(lost, firstRot)) same = false;
            }
            Check("TRM-004", same, $"Büyüme hızı: {string.Join(", ", grow)}; bir gecede kaybolan tazelik: {string.Join(" / ", rot)} gün");
            well.Remove();
            store.Remove();
            _ = fDef;
        }
    }
}
#endif
