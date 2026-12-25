#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
using KingOfNothing.Goblins;
using KingOfNothing.Interaction;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace KingOfNothing.Testing
{
    /// <summary>The pictures of the list "Elde olup bağlanmayanlar" (kon28): are they drawn where they were asked for?</summary>
    public partial class GameTests
    {
        IEnumerator S_LinkedHoe()
        {
            var rows = new List<string>();
            bool all = true;
            foreach (var e in Map.Gameplay.colorAnimations)
            {
                var t = e.villager != null ? e.villager.Exactly(InteractionTool.Hoe) : null;
                bool ok = t != null && t.idle.Length == 8 && t.run.Length == 6 && t.interact.Length == 9 && t.idle[0].name.EndsWith($"{e.color}_0");
                all &= ok;
                rows.Add($"{e.color}: {(t == null ? "yok" : $"{t.idle.Length}/{t.run.Length}/{t.interact.Length}")}");
            }
            Check("LNK-HOE", all, "Renklerin çapa kareleri (duran/koşan/vuran): " + string.Join(", ", rows));
            var f = B(BuildingType.Field, new Vector2(2f, -1f));
            var v = V(new Vector2(-4f, 0f));
            yield return Wait(0.3f);
            Look(f.GroundPoint + Vector2.up, 7f);
            Select(v);
            OpenMenu(f);
            Choose("Sür");
            var seen = new HashSet<string>();
            var body = BodyRenderer(v);
            var plot = BuildingFeatures.Of<FieldPlot>(f);
            bool shot = false, walk = false;
            float end = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < end && plot.Stage == FieldStage.Untilled)
            {
                string n = body.sprite != null ? body.sprite.name : "";
                seen.Add(n);
                if (!walk && n.Contains("Run_Hoe")) { walk = true; yield return WorldShot("link_hoe_walk", v.GroundPoint + Vector2.up * 0.5f, 3f, 480, 320); }
                if (!shot && n.Contains("Interact_Hoe") && n.EndsWith("_6")) { shot = true; yield return WorldShot("link_hoe_till", v.GroundPoint + Vector2.up * 0.5f, 4f, 640, 420); }
                yield return null;
            }
            bool pick = false;
            foreach (var n in seen) if (n.Contains("Pickaxe")) pick = true;
            Check("LNK-HOE", walk && shot && !pick && plot.Stage == FieldStage.Tilled, $"Tarla çapayla sürüldü ({plot.Stage}); kazma karesi: {pick}; görülen kareler: {Names(seen)}");
        }

        static SpriteRenderer BodyRenderer(Component c)
        {
            foreach (var r in c.GetComponentsInChildren<SpriteRenderer>())
                if (r.sprite != null && r.sprite.rect.width >= 128f) return r;
            return c.GetComponentInChildren<SpriteRenderer>();
        }

        IEnumerator S_LinkedMeat()
        {
            var cooked = Put(C.cookedMeat, new Vector2(-1.5f, 0f));
            var master = Put(C.masterMeat, new Vector2(0f, 0f));
            var raw = Put(C.rawMeat, new Vector2(1.5f, 0f));
            var v = V(new Vector2(3.5f, 0f));
            v.AddStack(C.cookedMeat.name, 2);
            yield return Wait(0.4f);
            string Row(WorldObject o) => $"{o.DisplayName} = {SpriteOf(o)} {ColorUtility.ToHtmlStringRGB(o.GetComponent<SpriteRenderer>().color)}";
            yield return WorldShot("link_meat", A + new Vector2(1f, 0.4f), 3f, 800, 380);
            Check("LNK-MEAT", SpriteOf(cooked) == "Steak_Cooked" && SpriteOf(master) == "Golden_Steak" && cooked.GetComponent<SpriteRenderer>().color == Color.white && master.GetComponent<SpriteRenderer>().color == Color.white,
                string.Join("; ", Row(cooked), Row(master), Row(raw)));
            Select(v);
            CharacterWindows.Ensure().ShowBook(v);
            yield return Wait(0.3f);
            yield return Shot("link_meat_book");
            CharacterWindows.Ensure().CloseBook();
        }

        IEnumerator S_LinkedBarrel()
        {
            var look = GS.looks.Find(l => l.type == GoblinType.TNT);
            Check("LNK-BARREL", look != null && look.run.Length == 3 && look.attack.Length == 3 && look.run[0].name == "Barrel_Red_4_0" && look.attack[0].name == "Barrel_Red_5_0",
                look == null ? "görünüm yok" : $"yürüme {NameOf(look.run)}, fitil {NameOf(look.attack)}");
            var v = V(new Vector2(4f, 0f));
            var g = G(GoblinType.TNT, new Vector2(-6f, 0f), 2);
            Look(A, 8f);
            yield return Wait(0.2f);
            g.Brain.Engage(v);
            var body = BodyOf(g);
            var order = new List<string>();
            bool run = false, burn = false;
            float burnAt = -1f;
            float end = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < end && g != null && !g.IsDead)
            {
                string row = body.sprite != null ? body.sprite.name.Substring(0, 12) : "";
                if (order.Count == 0 || order[order.Count - 1] != row) order.Add(row);
                if (!run && row == "Barrel_Red_4") { run = true; yield return WorldShot("link_barrel_run", g.GroundPoint + Vector2.up * 0.4f, 3f, 480, 320); }
                if (!burn && row == "Barrel_Red_5") { burn = true; burnAt = Vector2.Distance(g.GroundPoint, v.GroundPoint); yield return WorldShot("link_barrel_fuse", g.GroundPoint + Vector2.up * 0.4f, 3f, 480, 320); }
                if (burn && row == "Barrel_Red_0") break;
                yield return null;
            }
            Check("LNK-BARREL", run && burn, $"Sıra: {string.Join(" > ", order)}; fitil hedefe {F(burnAt)} hücre kala yandı");

        }

        IEnumerator S_LinkedDeath()
        {
            Check("LNK-DEATH", EffectLibrary.Current.death.Length == 14, $"Ölüm kareleri: {NameOf(EffectLibrary.Current.death)}");
            foreach (bool blocked in new[] { false, true })
            {
                ClearArena();
                yield return null;
                var v = V(new Vector2(0f, 0f), VillagerRole.Warrior, "Ölen");
                if (blocked) Put(C.wood, Vector2.zero);
                v.AddStack(C.bread.name, 3);
                yield return Wait(0.3f);
                Vector2 spot = v.GroundPoint;
                Look(spot, 5f);
                v.Memory.invulnerableUntil = 0f;
                v.Die("deneme", null);
                yield return Wait(0.12f);
                var skulls = Things(spot, 4f, o => o.Definition == C.skull);
                bool hidden = skulls.Count == 1 && (blocked || !skulls[0].GetComponent<SpriteRenderer>().enabled);
                if (!blocked) yield return WorldShot("link_death_1", spot + Vector2.up * 0.4f, 3f, 480, 320);
                yield return Wait(0.2f);
                if (!blocked) yield return WorldShot("link_death_2", spot + Vector2.up * 0.4f, 3f, 480, 320);
                yield return Wait(0.6f);
                bool shown = skulls.Count == 1 && skulls[0] != null && skulls[0].GetComponent<SpriteRenderer>().enabled;
                float off = skulls.Count == 1 ? Vector2.Distance(skulls[0].GroundPoint, spot) : -1f;
                if (!blocked) yield return WorldShot("link_death_3", spot + Vector2.up * 0.4f, 3f, 480, 320);
                int bones = CountOnGround(C.smallBone, spot, 4f), bread = CountOnGround(C.bread, spot, 4f);
                Check("LNK-DEATH", hidden && shown && bones == 2 && bread == 3 && (blocked || off < 0.6f), $"{(blocked ? "Dolu hücre" : "Boş hücre")}: kafatası önce gizli {hidden}, sonra görünür {shown}, yeri {F(off)} hücre uzakta; kemik {bones}, ekmek {bread}");
            }
            // a passer-by: nothing stays behind
            ClearArena();
            var f = NpcFigure.Create("Yolcu", PH.Traveller, A, 20f);
            yield return Wait(0.2f);
            f.Die();
            yield return Wait(0.35f);
            yield return WorldShot("link_death_figure", A + Vector2.up * 0.4f, 3f, 480, 320);
            yield return Wait(1.3f);
            Check("LNK-DEATH", Things(A, 3f, o => o.Definition == C.skull).Count == 0, "Yolcunun kafatası çıkıp yere gömüldü, eşya kalmadı");
        }

        /// <summary>The effect pictures drawn near a point: Dead.png frames and dust frames.</summary>
        static (int dead, int dust, List<string> names) FxNear(Vector2 at)
        {
            int dead = 0, dust = 0;
            var names = new List<string>();
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (r.name != "Fx" || !r.enabled || r.sprite == null || Vector2.Distance(r.transform.position, at) > 2f) continue;
                names.Add($"{r.sprite.name} {F(Vector2.Distance(r.transform.position, at))}");
                if (System.Array.IndexOf(EffectLibrary.Current.death, r.sprite) >= 0) dead++;
                else if (System.Array.IndexOf(EffectLibrary.Current.Frames(FxKind.Dust), r.sprite) >= 0) dust++;
            }
            return (dead, dust, names);
        }

        IEnumerator S_LinkedGoblinDeath()
        {
            var values = new List<string>();
            bool right = true;
            foreach (var (type, want) in new[] { (GoblinType.Normal, 0.6f), (GoblinType.Torch, 0.6f), (GoblinType.Dynamite, 0.6f), (GoblinType.TNT, 0.6f), (GoblinType.Baby, 0f), (GoblinType.HalfTransformed, 0f), (GoblinType.CampChief, 1f), (GoblinType.GreatChief, 1f) })
            {
                float is_ = GS.Stats(type).skullChance;
                values.Add($"{type} %{F(is_ * 100f)}");
                if (!Mathf.Approximately(is_, want)) right = false;
            }
            Check("LNK-GOBDEATH", right, $"Kafatası ihtimalleri: {string.Join(", ", values)}");
            int skulls = 0, wrong = 0, bones = 0;
            bool shotSkull = false, shotDust = false;
            const int n = 200;
            for (int i = 0; i < n; i++)
            {
                ClearArena();
                yield return Wait(0.02f);
                var g = G((GoblinType)new[] { (int)GoblinType.Normal, (int)GoblinType.Torch, (int)GoblinType.Dynamite, (int)GoblinType.TNT }[i % 4], new Vector2((i % 9) * 3f - 12f, (i / 9 % 3) * 3f - 3f));
                g.Brain.enabled = false;
                // no Gifts: the blast of a Last Gift comes later and leaves its own dust here
                g.Carried.Clear();
                Vector2 spot = g.GroundPoint;
                if (!shotSkull || !shotDust) Look(spot, 5f);
                g.Die(null);
                yield return null;
                int lying = Things(spot, 3f, o => o.Definition == C.skull).Count;
                var fx = FxNear(spot + Vector2.up * 0.5f);
                skulls += lying;
                bones += CountOnGround(C.smallBone, spot, 3f);
                // a skull = the falling skull and no dust; no skull = dust only
                if (lying > 1 || fx.dead != lying || (lying == 1) == (fx.dust > 0))
                {
                    wrong++;
                    Line($"# death {i}: skulls {lying}, Dead.png {fx.dead}, other {fx.dust} [{string.Join(", ", fx.names)}]");
                }
                if (lying == 1 && !shotSkull)
                {
                    shotSkull = true;
                    yield return Wait(0.25f);
                    yield return WorldShot("goblin_death_skull", spot + Vector2.up * 0.4f, 3f, 480, 320);
                    yield return Wait(0.7f);
                    yield return WorldShot("goblin_death_skull_lies", spot + Vector2.up * 0.4f, 3f, 480, 320);
                }
                else if (lying == 0 && !shotDust)
                {
                    shotDust = true;
                    yield return Wait(0.15f);
                    yield return WorldShot("goblin_death_dust", spot + Vector2.up * 0.4f, 3f, 480, 320);
                }
            }
            Check("LNK-GOBDEATH", skulls >= 95 && skulls <= 145, $"{n} goblinden {skulls} tanesi kafatası bıraktı (beklenen 120), {bones} kemik (beklenen 80)");
            Check("LNK-GOBDEATH", wrong == 0, $"Kafatası düşende animasyon, düşmeyende toz bulutu: {n} ölümün {wrong} tanesinde uymuyor");
        }

        IEnumerator S_LinkedShadows()
        {
            var list = new List<string>();
            foreach (var (role, name) in new[] { (VillagerRole.Villager, "carry"), (VillagerRole.Bard, "bard") })
            {
                ClearArena();
                yield return null;
                var v = V(Vector2.zero, role, "Gölge");
                if (role == VillagerRole.Villager) v.AddStack(C.bread.name, 1);
                var normal = V(new Vector2(1.5f, 0f), VillagerRole.Villager, "Boş el");
                var g = role == VillagerRole.Villager ? null : G(GoblinType.Normal, new Vector2(-1.5f, 0f));
                if (g != null) g.Brain.enabled = false;
                yield return Wait(0.5f);
                list.Add($"{name}: {v.GetComponentInChildren<SpriteRenderer>().sprite.name} / {normal.GetComponentInChildren<SpriteRenderer>().sprite.name}");
                yield return WorldShot("shadow_" + name, A + Vector2.up * 0.4f, 3f, 960, 640);
            }
            Check("LNK-SHADOW", true, string.Join("; ", list));
        }

        IEnumerator S_LinkedRuins()
        {
            Check("LNK-RUIN", GS.houseRuin != null && GS.towerRuin != null, $"Yıkıntı resimleri: {(GS.houseRuin != null ? GS.houseRuin.name : "-")}, {(GS.towerRuin != null ? GS.towerRuin.name : "-")}");
            var c = GoblinCamps.Create(A, 3);
            c.towers = 1;
            c.populated = true;
            Call(Camps, "Materialize", c);
            yield return Wait(0.3f);
            Look(A, 12f);
            yield return Wait(0.2f);
            yield return WorldShot("link_ruin_before", A, 14f, 900, 640);
            var houses = Structures(c, false);
            var towers = Structures(c, true);
            Vector2 house = houses[0].GroundPoint, tower = towers[0].GroundPoint;
            var houseCell = houses[0].Cell;
            houses[0].TakeDamage(99999f);
            towers[0].TakeDamage(99999f);
            yield return Wait(1.3f);
            yield return WorldShot("link_ruin_after", A, 14f, 900, 640);
            var mine = GoblinRuin.All.FindAll(r => r != null && c.ruins.Contains((RuinSave)Get(r, "save")));
            Check("LNK-RUIN", mine.Count == 2 && c.ruins.Count == 2 && !c.destroyed, $"Bir ev ve kule yıkıldı: {mine.Count} yıkıntı ({string.Join(", ", mine.ConvertAll(r => r.Picture.name))}), kayıtta {c.ruins.Count}");
            // through the save and back
            var data = new CharacterSave.Data();
            var camps = Object.FindAnyObjectByType<GoblinCamps>();
            Call(camps, "OnSaving", data);
            int before = GoblinRuin.All.Count;
            string json = data.Get("camps");
            Call(camps, "OnLoaded", data);
            yield return Wait(0.2f);
            var again = GoblinCamps.Get(c.id);
            Check("LNK-RUIN", json.Contains("\"ruins\"") && again != null && again.ruins.Count == 2 && GoblinRuin.All.Count == before, $"Kaydedip yükleyince {GoblinRuin.All.Count} yıkıntı (önce {before})");
            // walking over it, building on it
            var ruin = GoblinRuin.All.Find(r => !r.Tower && Get(r, "camp") == again);
            var b = Put(BDef(BuildingType.House), new Vector2(houseCell.x - A.x + 1f, houseCell.y - A.y + 0.5f));
            yield return Wait(1.4f);
            Check("LNK-RUIN", ruin == null && again.ruins.Count == 1, $"Üstüne ev konunca yıkıntı kalktı (kalan {again.ruins.Count})");
            _ = b; _ = house; _ = tower;
            foreach (var s in GoblinStructure.All.ToArray()) if (s != null && s.CampId == again.id) Object.Destroy(s.gameObject);
            foreach (var r in GoblinRuin.All.ToArray()) if (r != null && Get(r, "camp") == again) Object.Destroy(r.gameObject);
            ((List<CampData>)Get(typeof(GoblinCamps), "camps")).Remove(again);
        }

        IEnumerator S_LinkedCursor()
        {
            var s = Map.Interaction;
            Check("LNK-CURSOR", s.cursorArrow != null && s.cursorHand != null && s.cursorBlocked != null && s.cursorCorners.Length == 4,
                $"{(s.cursorArrow != null ? s.cursorArrow.name + " " + s.cursorArrow.format + " " + s.cursorArrow.isReadable : "-")}, {(s.cursorHand != null ? s.cursorHand.name : "-")}, {(s.cursorBlocked != null ? s.cursorBlocked.name : "-")}, köşe {s.cursorCorners.Length}");
            Look(A, 8f);
            var h = B(BuildingType.House, new Vector2(-4f, 0f));
            var v = V(new Vector2(0f, 0f));
            var g = G(GoblinType.Normal, new Vector2(4f, 0f));
            g.Brain.enabled = false;
            var item = Put(C.wood, new Vector2(1.5f, -2.5f));
            yield return Wait(0.4f);
            var rows = new List<string>();
            bool ok = true;
            var spots = new (string name, Vector2 at, CursorController.Look want, bool framed)[]
            {
                ("boş yer", A + new Vector2(-1.5f, -2.7f), CursorController.Look.Arrow, false),
                ("ev", h.GroundPoint + Vector2.up, CursorController.Look.Hand, true),
                ("köylü", v.GroundPoint + Vector2.up * 0.4f, CursorController.Look.Hand, true),
                ("goblin", g.GroundPoint + Vector2.up * 0.4f, CursorController.Look.Hand, true),
                ("odun", item.transform.position, CursorController.Look.Hand, false),
            };
            foreach (var (name, at, want, framed) in spots)
            {
                yield return PointAt(ScreenOf(at));
                yield return Wait(0.25f);
                bool good = CursorController.Current == want && CursorController.Framed.HasValue == framed;
                ok &= good;
                rows.Add($"{name}: {CursorController.Current}{(CursorController.Framed.HasValue ? " + köşeler" : "")}");
                if (framed) yield return WorldShot("link_cursor_" + (name == "ev" ? "house" : name == "goblin" ? "goblin" : "villager"), at, 5f, 480, 360);
            }
            // a place where a house cannot stand (on the other house) and one where it can
            var bm = BuildMenuController.Instance;
            Call(bm, "BeginPlacement", BDef(BuildingType.House));
            yield return PointAt(ScreenOf(h.GroundPoint + Vector2.up * 0.5f));
            yield return Wait(0.25f);
            var no = CursorController.Current;
            yield return PointAt(ScreenOf(A + new Vector2(8f, 3f)));
            yield return Wait(0.25f);
            var yes = CursorController.Current;
            Call(bm, "CancelPlacement");
            Check("LNK-CURSOR", ok && no == CursorController.Look.Blocked && yes == CursorController.Look.Arrow, $"{string.Join("; ", rows)}; ev dolu yere: {no}, boş yere: {yes}");
        }
    }
}
#endif
