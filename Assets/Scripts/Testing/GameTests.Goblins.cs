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
    /// <summary>Goblins: camps, towers, drawings, strength, Gifts, cards, raids.</summary>
    public partial class GameTests
    {
        static readonly Type Camps = typeof(GoblinCamps);

        static CampData NearestCamp(Predicate<CampData> match = null)
        {
            CampData best = null;
            foreach (var c in GoblinCamps.All)
                if (!c.destroyed && (match == null || match(c)) && (best == null || Vector2.Distance(c.Center, Settlement.Center) < Vector2.Distance(best.Center, Settlement.Center))) best = c;
            return best;
        }

        static List<GoblinStructure> Structures(CampData c, bool towers) => GoblinStructure.All.FindAll(s => s != null && s.CampId == c.id && s.Tower == towers);
        static List<Goblin> PeopleOf(CampData c) => Goblin.All.FindAll(g => g != null && !g.IsDead && g.Camp == c.id);
        static SpriteRenderer BodyOf(Goblin g) => Get(g, "body") as SpriteRenderer;

        /// <summary>A land cell near a place (for a visitor of a camp).</summary>
        static Vector2 WalkableNear(Vector2 at, float min, float max)
        {
            for (int i = 0; i < 800; i++)
            {
                var p = at + Random.insideUnitCircle.normalized * Random.Range(min, max);
                var c = MapData.WorldToCell(p);
                if (Map.InBounds(c) && Map.IsLand(c) && Map.IsWalkable(c)) return MapData.CellCenter(c);
            }
            return at;
        }

        IEnumerator S_Camps()
        {
            bool Swamp(Vector2Int c) { var b = Map.GetBiome(c); return b != null && (b.Tags & KingOfNothing.World.Generation.BiomeTags.Wet) != 0; }
            float nearest = 9999f;
            var bad = new List<string>();
            var biomes = new HashSet<string>();
            int samples = 0, wet = 0, nearRuin = 0;
            int great = 0, oba = 0;
            foreach (var c in GoblinCamps.All)
            {
                nearest = Mathf.Min(nearest, Vector2.Distance(c.Center, Settlement.Center));
                var cell = MapData.WorldToCell(c.Center);
                biomes.Add(Map.GetBiome(cell).DisplayName);
                if (!Swamp(cell)) bad.Add(c.FullName);
                if (c.IsGreat) great++; else if (c.IsOba) oba++;
                float r = (float)Call(Camps, "VillageRadius", c) + GS.campTowerExtraRadius + 1f;
                for (int y = -Mathf.CeilToInt(r); y <= r; y++)
                for (int x = -Mathf.CeilToInt(r); x <= r; x++)
                {
                    if (x * x + y * y > r * r) continue;
                    samples++;
                    if (Swamp(cell + new Vector2Int(x, y))) wet++;
                }
                foreach (var ruin in WorldFeatures.FindAll(FeatureKeys.Ruin)) if (Vector2.Distance(ruin.Center, c.Center) < 45f) nearRuin++;
            }
            int n = GoblinCamps.All.Count;
            Check("GOB-001", n > 0 && bad.Count == 0 && wet > samples * 0.93f, $"{n} yerleşkenin ({great} Büyük Oba, {oba} Oba) hepsinin merkezi bataklık; dairelerindeki {samples} hücrenin %{F(100f * wet / samples, "0.0")}'i bataklık {string.Join(", ", bad)}");
            Check("GOB-004", biomes.Count == 1, "Yerleşkelerin zemini: " + Names(biomes));
            Check("YENI-011", nearest >= 30f, $"En yakın yerleşke Kale'den {F(nearest)} hücre uzakta");
            Check("GOB-005", nearest >= 30f && bad.Count == 0, $"45 hücre içinde harabe olan {nearRuin} yerleşke var; hepsi bataklıkta ve en az 30 hücre uzakta");
            // all of them stand up once: the ground of every house and tower
            int houses = 0, towers = 0, water = 0, dry = 0, trees = 0, overlap = 0;
            float minGap = 99f, minHouse = 99f;
            var rings = new List<string>();
            var layouts = new HashSet<string>();
            var kindsIn = new List<string>();
            foreach (var c in new List<CampData>(GoblinCamps.All))
            {
                if (c.destroyed) continue;
                bool was = c.awake;
                if (!was) Call(Camps, "Materialize", c);
                var hs = Structures(c, false);
                var ts = Structures(c, true);
                houses += hs.Count;
                towers += ts.Count;
                foreach (var s in GoblinStructure.All)
                {
                    if (s == null || s.CampId != c.id) continue;
                    for (int y = 0; y < s.Footprint.y; y++)
                    for (int x = 0; x < s.Footprint.x; x++)
                    {
                        var at = s.Cell + new Vector2Int(x, y);
                        if (!Map.IsLand(at) || Map.IsWater(at)) water++; else if (Swamp(at)) dry++;
                    }
                }
                float rr = (float)Call(Camps, "VillageRadius", c);
                var inside = Things(c.Center, rr - 0.5f, o => o.Definition != null && (o.Definition.Kind == WorldObjectKind.Tree || o.Definition.Kind == WorldObjectKind.Bush || o.Definition.Kind == WorldObjectKind.Stone));
                trees += inside.Count;
                foreach (var o in inside) kindsIn.Add($"{o.DisplayName} {F(Vector2.Distance(o.GroundPoint, c.Center) - rr)}");
                var radii = new List<float>();
                string key = "";
                foreach (var t in ts)
                {
                    radii.Add(Vector2.Distance(t.GroundPoint, c.Center));
                    var rel = t.GroundPoint - c.Center;
                    key += $"{rel.x:0},{rel.y:0};";
                    foreach (var o in GoblinStructure.All)
                    {
                        if (o == null || o == t || o.CampId != c.id) continue;
                        float d = Vector2.Distance(o.GroundPoint, t.GroundPoint);
                        if (o.Tower) minGap = Mathf.Min(minGap, d); else minHouse = Mathf.Min(minHouse, d);
                        if (o.Cell == t.Cell) overlap++;
                    }
                }
                radii.Sort();
                if (radii.Count > 1) { layouts.Add(key); rings.Add($"{F(radii[0], "0.0")}-{F(radii[radii.Count - 1], "0.0")}"); }
                if (!was) Call(Camps, "Sleep", c);
                yield return null;
            }
            Check("GOB-002", water == 0, $"{houses} ev ve {towers} kulenin bastığı hücreler: {dry} bataklık kuru zemini, {water} su");
            Check("GOB-003", trees == 0, $"Yerleşke dairelerinin içinde kalan ağaç / çalı / kaya: {trees} {string.Join(", ", kindsIn.GetRange(0, Mathf.Min(8, kindsIn.Count)))}");
            Check("GOB-006", minGap >= 1.5f && minHouse >= 1.5f, $"Kuleler arası en yakın {F(minGap)}, kule-ev arası en yakın {F(minHouse)} hücre (ayar {F(GS.campTowerGap)}); kulelerin merkeze uzaklığı yerleşkeye göre {string.Join(" | ", rings.GetRange(0, Mathf.Min(6, rings.Count)))}");
            Check("GOB-007", overlap == 0 && layouts.Count == rings.Count, $"{rings.Count} çok kuleli yerleşkenin {layouts.Count} farklı düzeni var; üst üste binen kule {overlap}");
            int lj = 0, mo = 0;
            foreach (var g in Goblin.All) { if (g.Type == GoblinType.LastJudgement) lj++; if (g.Type == GoblinType.Mother) mo++; }
            Check("GOB-044", lj == 1 && mo == 1, $"Dünyada {lj} Son Yargı, {mo} Kızıl Gölün Anası");
        }

        IEnumerator S_CampLife()
        {
            var c = NearestCamp(x => x.IsOba && x.towers > 1) ?? NearestCamp(x => x.IsOba && x.towers > 0) ?? NearestCamp(x => x.towers > 0);
            var stand = WalkableNear(c.Center, 40f, 50f);
            var v = V(Vector2.zero);
            v.Memory.invulnerableUntil = Time.time + 9999f;
            v.transform.position = stand;
            yield return Until(() => c.awake, 6f);
            yield return Wait(0.5f);
            FogOfWar.Reveal(c.Center, 24f);
            Look(c.Center, 11f);
            yield return Wait(0.5f);
            yield return WorldShot("camp", c.Center, 24f, 1100, 800);
            var towers = Structures(c, true);
            var t = towers[0];
            var up = PeopleOf(c).FindAll(g => g.PerchedOn == t);
            int need = c.IsGreat ? 3 : 2;
            bool deck = up.TrueForAll(g => Mathf.Abs(g.PerchHeight - t.DeckHeight) < 0.01f && BodyOf(g).bounds.min.y > t.GroundPoint.y + 0.3f && g.Type == GoblinType.Dynamite);
            Check("GOB-010", up.Count == need && deck, $"{c.FullName}: kulede {up.Count} dinamitçi, güverte yüksekliği {F(t.DeckHeight)}");
            var tr = t.Renderers.Length > 0 ? t.Renderers[0] : null;
            bool front = up.TrueForAll(g => BodyOf(g).sortingOrder > t.FrontSortingOrder - 2);
            Check("GOB-011", front && up.Count > 0, $"Çizim sırası: kule {t.FrontSortingOrder - 2}, goblinler {string.Join(", ", up.ConvertAll(g => BodyOf(g).sortingOrder.ToString()))}");
            yield return WorldShot("tower_deck", t.GroundPoint + new Vector2(0f, 1.5f), 5f, 500, 420);
            // clicking one tower
            ObjectSelection.Clear();
            Selection().ClearSelection();
            Color Col(GoblinStructure s) => s.Renderers.Length > 0 ? s.Renderers[0].color : Color.clear;
            var before = Col(t);
            var others = towers.ConvertAll(Col);
            Look(t.GroundPoint, 6f);
            yield return Wait(0.3f);
            // the foot of the tower (the goblins stand on top)
            yield return ClickWorld(t.GroundPoint + new Vector2(0f, 0.35f));
            bool one = ObjectSelection.Count == 1 && ObjectSelection.Selected[0] == t;
            var lit = Col(t);
            bool same = true;
            for (int i = 1; i < towers.Count; i++) if (Col(towers[i]) != others[i]) same = false;
            Check("GOB-008", one && same, $"Tıklanınca seçilen: {ObjectSelection.Count} nesne ({(ObjectSelection.Count > 0 ? ObjectSelection.Selected[0].DisplayName : "-")}); diğer {towers.Count - 1} kulenin rengi aynı");
            if (!one) Line("# kule tıklaması: " + Under(t.GroundPoint + new Vector2(0f, 0.35f)));
            ObjectSelection.Clear();
            yield return null;
            Check("GOB-009", Col(t) == before, $"Seçim bırakılınca renk {ColorUtility.ToHtmlStringRGB(before)} -> seçiliyken {ColorUtility.ToHtmlStringRGB(lit)} -> {ColorUtility.ToHtmlStringRGB(Col(t))}");
            // own colours
            bool white = true;
            var tints = new HashSet<string>();
            foreach (var g in PeopleOf(c)) { var b = BodyOf(g); if (b != null) { tints.Add(ColorUtility.ToHtmlStringRGB(b.color)); if (b.color != Color.white) white = false; } }
            foreach (var s in GoblinStructure.All) if (s != null && s.CampId == c.id) foreach (var r in s.Renderers) if (r != null && r.gameObject.name == "Sprite") { tints.Add(ColorUtility.ToHtmlStringRGB(r.color)); if (r.color != Color.white) white = false; }
            Check("GOB-016", white, $"Goblin, ev ve kule çizimlerinin tonu: {Names(tints)}");
            // the goblin on the deck is a target
            var gob = up[0];
            var box = gob.Hitbox;
            var s1 = V(Vector2.zero, VillagerRole.Archer);
            s1.Memory.invulnerableUntil = Time.time + 9999f;
            s1.transform.position = WalkableNear(t.GroundPoint, 4f, 5.5f);
            Stat(s1, StatType.Archery, 12);
            Select(s1);
            Look(t.GroundPoint, 6f);
            yield return Wait(0.2f);
            yield return ClickWorld(box.center, 1);
            string m = MenuText();
            Check("GOB-013", box.yMin > t.GroundPoint.y + 0.5f && m.Contains("Saldır"), $"Tıklama alanı yerden {F(box.yMin - t.GroundPoint.y)} yukarıda; menü: {m}");
            CloseWindows();
            // a watcher throws
            GameObject stick = null;
            Vector2 hand = Vector2.zero;
            float end = Time.realtimeSinceStartup + 15f;
            float from = 99f;
            while (Time.realtimeSinceStartup < end && from > 0.1f)
            {
                foreach (var d in Object.FindObjectsByType<DynamiteStick>(FindObjectsSortMode.None))
                {
                    hand = (Vector2)Get(d, "from");
                    foreach (var g in Goblin.All)
                        if (g != null && g.PerchedOn != null)
                        {
                            float off = Vector2.Distance(hand, g.GroundPoint + new Vector2(0f, 0.6f + g.PerchHeight));
                            if (off < from) { from = off; stick = d.gameObject; }
                        }
                }
                yield return null;
            }
            bool high = from < 0.1f;
            Check("GOB-012", high, from < 99f ? $"Dinamit kuledeki goblinin elinden çıktı (sapma {F(from)} hücre, güverte {F(t.DeckHeight)} yukarıda)" : "15 sn içinde dinamit atılmadı");
            // the tower falls
            var perched = PeopleOf(c).FindAll(g => g.PerchedOn == t);
            int cnt = perched.Count;
            t.TakeDamage(99999f);
            yield return Wait(0.4f);
            perched.RemoveAll(g => g == null || g.IsDead);
            bool down = perched.TrueForAll(g => g.PerchedOn == null && !g.Watcher && g.Brain.Current != GoblinBrain.Mode.Watch);
            Check("GOB-014", down && perched.Count > 0, $"Kule yıkıldı: {cnt} gözcü yere indi ({string.Join(", ", perched.ConvertAll(g => g.Brain.Current.ToString()))})");
            // far away: it sleeps; back again: the watchers stand on their towers
            int tower2 = 0;
            foreach (var g in PeopleOf(c)) if (g.PerchedOn != null) tower2++;
            v.transform.position = A;
            s1.transform.position = A;
            var far = GoblinCamps.All;
            yield return Until(() => !c.awake, 6f);
            bool slept = !c.awake && PeopleOf(c).Count == 0 && Structures(c, true).Count == 0;
            if (!slept) { Call(Camps, "Sleep", c); yield return null; }
            Note("GOB-015", $"Uzaklaşınca uyudu: {slept} (arena kampa {F(Vector2.Distance(A, c.Center))} hücre; uyuma sınırı {F(GS.campSleepDistance)})");
            v.transform.position = stand;
            yield return Until(() => c.awake, 6f);
            yield return Wait(0.3f);
            int back = 0, ground = 0;
            foreach (var g in PeopleOf(c)) { if (g.PerchedOn != null) back++; else if (g.Watcher) ground++; }
            Check("GOB-015", back == tower2 && back > 0 && ground == 0, $"Kamp uyanınca kulelerde {back} gözcü (uyumadan önce {tower2}), yerde kalan gözcü {ground}");
            // a house falls: gold, chance of a scroll
            foreach (var g in PeopleOf(c)) if (g.Brain != null) g.Brain.enabled = false;
            var house = Structures(c, false).Find(h => h.Index != 0);
            Vector2 where = house.GroundPoint;
            house.TakeDamage(99999f);
            yield return Wait(0.4f);
            int gold = CountOnGround(Map.Gameplay.goldCoin, where, 4f);
            Check("GOB-040", gold > 0, $"Goblin evi yıkılınca {gold} Altın düştü");
            var spots = new[] { (ScrollSpot.GoblinHouse, 0.15f), (ScrollSpot.ChiefHouse, 0.5f), (ScrollSpot.TreeHollow, 0.005f), (ScrollSpot.UnderStone, 0.005f), (ScrollSpot.OreVein, 0.005f), (ScrollSpot.GiantSkull, 0.5f), (ScrollSpot.Ruin, 0.2f) };
            bool rates = true;
            foreach (var (sp, want) in spots) if (!Mathf.Approximately((float)Call(typeof(ScrollDrops), "BaseChance", sp), want)) rates = false;
            Check("GOB-040", rates, "Parşömen ihtimalleri: goblin evi %15, şefin evi %50, ağaç / taş / damar %0,5, dev kafatası %50, sağlam harabe %20");
            // the leader dies: his half-transformed come over
            var chief = PeopleOf(c).Find(g => g.Type == GoblinType.CampChief || g.Type == GoblinType.GreatChief);
            if (PeopleOf(c).FindAll(g => g.Type == GoblinType.HalfTransformed).Count == 0)
            {
                var h = Goblin.Spawn(GoblinType.HalfTransformed, WalkableNear(c.Center, 2f, 5f), -1, c.id);
                h.Brain.enabled = false;
            }
            int half = PeopleOf(c).FindAll(g => g.Type == GoblinType.HalfTransformed).Count;
            var known = new HashSet<Villager>(Villager.All);
            if (chief != null) chief.Die(null); else GoblinCamps.LeaderDied(c.id);
            yield return Wait(0.3f);
            int joined = 0;
            string wound = "";
            foreach (var x in Villager.All) if (x != null && !known.Contains(x)) { joined++; actors.Add(x); x.Memory.manualHold = true; x.Memory.invulnerableUntil = Time.time + 9999f; wound = x.HasWound ? "Dönüşüm Yarası var" : "yara yok"; }
            Check("GOB-043", joined == half && joined > 0 && wound.StartsWith("Dönüşüm"), $"Efendi ({(chief != null ? chief.GoblinName : "-")}) ölünce {half} Yarı Dönüşmüş'ün {joined} tanesi krallığa katıldı; {wound}");
            // the whole camp falls
            int raids = Goblin.All.Count;
            foreach (var s in new List<GoblinStructure>(GoblinStructure.All)) if (s != null && s.CampId == c.id) s.TakeDamage(99999f);
            yield return Wait(0.5f);
            GameObject ring = null;
            foreach (var go in (IEnumerable<GameObject>)Get(Camps, "rings")) if (go != null && Vector2.Distance(go.transform.position, c.Center) < 0.5f) ring = go;
            Check("GOB-041", c.destroyed && ring != null, $"Bütün evler yıkılınca yerleşke yok oldu ({c.destroyed}), yerinde yanık halka duruyor ({ring != null})");
            Look(c.Center, 7f);
            yield return WorldShot("burnt_ring", c.Center, 12f, 700, 480);
            _ = tr; _ = far; _ = raids;
        }

        IEnumerator S_GoblinLooks()
        {
            var kinds = new[] { GoblinType.Normal, GoblinType.Torch, GoblinType.Dynamite, GoblinType.TNT, GoblinType.Baby, GoblinType.HalfTransformed, GoblinType.CampChief, GoblinType.GreatChief };
            var list = new List<Goblin>();
            for (int i = 0; i < kinds.Length; i++)
            {
                var g = G(kinds[i], new Vector2(-7f + i * 2f, 0f), 2);
                g.Brain.enabled = false;
                list.Add(g);
            }
            var guard = G(GoblinType.ChainGuard, new Vector2(9f, 0f), 2);
            guard.Brain.enabled = false;
            list.Add(guard);
            // the bosses of the world
            foreach (var g in Goblin.All) if (g.Type == GoblinType.LastJudgement || g.Type == GoblinType.Mother) list.Add(g);
            yield return Wait(0.3f);
            yield return WorldShot("goblin_kinds", A + new Vector2(1f, 0.6f), 5f, 1500, 380);
            string Pic(Goblin g) => BodyOf(g) != null && BodyOf(g).sprite != null ? BodyOf(g).sprite.name : "yer tutucu";
            var texts = list.ConvertAll(g => $"{g.Type} {Pic(g)}");
            Goblin Of(GoblinType t) => list.Find(g => g.Type == t);
            bool Melee(GoblinType t) => Of(t) != null && Pic(Of(t)).StartsWith("Melee_Red");
            Check("GOB-024", Melee(GoblinType.CampChief) && Melee(GoblinType.GreatChief) && Melee(GoblinType.Mother) && Melee(GoblinType.LastJudgement), string.Join(", ", texts.FindAll(x => x.StartsWith("Camp") || x.StartsWith("Great") || x.StartsWith("Mother") || x.StartsWith("Last"))));
            Check("GOB-025", Melee(GoblinType.Baby) && Melee(GoblinType.HalfTransformed), $"Yavru: {Pic(Of(GoblinType.Baby))}, Yarı Dönüşmüş: {Pic(Of(GoblinType.HalfTransformed))}");
            Check("GOB-026", Pic(guard).Contains("Lancer"), $"Zincir Muhafızı: {Pic(guard)} ({(BodyOf(guard).sprite.texture != null ? BodyOf(guard).sprite.texture.name : "-")})");
            Check("GOB-027", Pic(Of(GoblinType.Torch)).Contains("Torch") && Pic(Of(GoblinType.Dynamite)).Contains("TNT") && Pic(Of(GoblinType.TNT)).Contains("Barrel"), $"Meşaleli {Pic(Of(GoblinType.Torch))}, dinamitli {Pic(Of(GoblinType.Dynamite))}, TNT {Pic(Of(GoblinType.TNT))}");
            var scales = new HashSet<string>();
            foreach (var g in list) if (g.Type != GoblinType.ChainGuard) scales.Add(F((float)Get(g, "BodyScale")));
            Check("GOB-028", GS.sameSizeForAll && scales.Count == 1, $"Gövde ölçeği hepsinde {Names(scales)} (sameSizeForAll açık)");
            // idle and run frames
            var a = Of(GoblinType.Normal);
            var idle = new HashSet<string>();
            yield return Watch(BodyOf(a), 1.2f, idle);
            a.MoveTo(A + new Vector2(-7f, -6f));
            yield return Wait(0.15f);
            var run = new HashSet<string>();
            yield return Watch(BodyOf(a), 0.9f, run);
            Check("GOB-019", idle.Count == 7 && run.Count == 6, $"Bekleme {idle.Count} kare, koşma {run.Count} kare: {Names(run)}");
            // the colour: before, targeted, after
            Color c0 = BodyOf(a).color;
            var s = V(new Vector2(-9f, -6f), VillagerRole.Warrior);
            Select(s);
            Look(A, 7f);
            yield return Wait(0.2f);
            yield return ClickWorld(a.Hitbox.center, 1);
            Color c1 = BodyOf(a).color;
            CloseWindows();
            yield return null;
            Check("GOB-017", c0 == c1 && BodyOf(a).color == c0, $"Hedef almadan önce / menü açıkken / sonra ton: {ColorUtility.ToHtmlStringRGB(c0)} / {ColorUtility.ToHtmlStringRGB(c1)} / {ColorUtility.ToHtmlStringRGB(BodyOf(a).color)}");
            // the setting
            GS.originalColors = false;
            var old = G(GoblinType.Normal, new Vector2(-3f, 4f), 2);
            // three of ten are born without a tint: take one with a tint
            while ((int)Get(old, "tintIndex") == 0)
            {
                old.Despawn();
                old = G(GoblinType.Normal, new Vector2(-3f, 4f), 2);
            }
            old.Brain.enabled = false;
            yield return null;
            Color dark = BodyOf(old).color;
            GS.originalColors = true;
            var now = G(GoblinType.Normal, new Vector2(-1f, 4f), 2);
            now.Brain.enabled = false;
            yield return null;
            Check("GOB-018", dark != Color.white && BodyOf(now).color == Color.white, $"Kapalıyken ton {ColorUtility.ToHtmlStringRGB(dark)}, açıkken {ColorUtility.ToHtmlStringRGB(BodyOf(now).color)}");
            // attack directions
            foreach (var g in list) if (g != null && g != a && g.Type != GoblinType.LastJudgement && g.Type != GoblinType.Mother) g.Despawn();
            old.Despawn();
            now.Despawn();
            s.transform.position = A + new Vector2(-12f, -8f);
            var victim = V(new Vector2(2f, 0f));
            victim.Memory.invulnerableUntil = Time.time + 9999f;
            victim.Memory.manualHold = true;
            var res = new Dictionary<string, HashSet<string>>();
            string firstFrame = "";
            bool alwaysFirst = true, mirror = false, plain = false;
            int blows = 0;
            foreach (var (name, off) in new[] { ("sağ", new Vector2(-0.9f, 0f)), ("sol", new Vector2(0.9f, 0f)), ("yukarı", new Vector2(0f, -0.95f)), ("aşağı", new Vector2(0f, 0.95f)) })
            {
                var g = G(GoblinType.Normal, new Vector2(2f, 0f) + off, 1);
                g.SetBaseMaxHealth(5000f);
                g.SetHealth(5000f);
                var set = new HashSet<string>();
                res[name] = set;
                float started = -1f;
                float end = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    victim.Movement.Worker.ClearJobs();
                    victim.Movement.Stop();
                    victim.transform.position = A + new Vector2(2f, 0f);
                    g.transform.position = A + new Vector2(2f, 0f) + off;
                    float at = (float)Get(g, "attackStart");
                    bool attacking = Time.time < (float)Get(g, "attackAnimUntil");
                    if (!attacking) continue;
                    string pic = BodyOf(g).sprite.name;
                    if (!pic.Contains("Attack")) continue;
                    set.Add(pic);
                    if (at != started)
                    {
                        started = at;
                        blows++;
                        firstFrame = pic;
                        if (!pic.EndsWith("_0") && !pic.EndsWith("_1")) alwaysFirst = false;
                    }
                    if (name == "sol" && BodyOf(g).flipX) mirror = true;
                    if (name == "sağ" && !BodyOf(g).flipX) plain = true;
                }
                g.Despawn();
            }
            bool Has(string k, string part) => res[k].Count > 0 && new List<string>(res[k]).TrueForAll(x => x.Contains(part));
            Check("GOB-020", Has("sağ", "Attack_Right") && Has("sol", "Attack_Right") && mirror && plain, $"Sağa: {Names(res["sağ"])}; sola aynısı aynalı ({mirror})");
            Check("GOB-021", Has("yukarı", "Attack_Up"), "Yukarı: " + Names(res["yukarı"]));
            Check("GOB-022", Has("aşağı", "Attack_Down"), "Aşağı: " + Names(res["aşağı"]));
            Check("GOB-023", alwaysFirst && blows > 6, $"{blows} vuruşun hepsi ilk kareden başladı (son: {firstFrame})");
            // the strength
            float s0 = GS.strength;
            var hp = new float[2];
            var dm = new float[2];
            for (int k = 0; k < 2; k++)
            {
                GS.strength = k == 0 ? 0.75f : 1f;
                for (int i = 0; i < 300; i++)
                {
                    var g = Goblin.Spawn(GoblinType.Normal, A + new Vector2(8f, 6f), -1, -1, false, 1);
                    hp[k] += g.BaseMaxHealth / 300f;
                    dm[k] += g.BaseDamage / 300f;
                    g.Despawn();
                }
                yield return null;
            }
            GS.strength = s0;
            Check("GOB-029", Mathf.Abs(hp[0] / hp[1] - 0.75f) < 0.05f && Mathf.Abs(dm[0] / dm[1] - 0.75f) < 0.07f && Mathf.Approximately(s0, 0.75f), $"300'er goblinin ortalaması: 0,75 ile can {F(hp[0])}, vuruş {F(dm[0])}; 1 ile can {F(hp[1])}, vuruş {F(dm[1])}");
            Check("GEN-011", Mathf.Abs(hp[0] / hp[1] - 0.75f) < 0.05f, $"Strength 0,75 -> 1 olunca ortalama can {F(hp[0])} -> {F(hp[1])}; değer asset'te (ScriptableObject)");
        }

        IEnumerator S_GoblinCards()
        {
            var g = Goblin.SpawnChosen(GoblinType.Torch, A + new Vector2(0f, 0f), 4, (int)Gift.LastGift);
            g.Brain.enabled = false;
            Check("GOB-033", g.Level == 4 && g.Carried.Count == 1 && g.Carried[0] == Gift.LastGift, $"Seçilen: Meşaleli, seviye 4, Son Hediye; doğan: {g.Block.typeName}, seviye {g.Level}, Gift {string.Join(", ", g.Carried)}");
            var st = Get(typeof(GoblinKnowledge), "st");
            var scrolls = (List<int>)Get(st, "grukScrolls");
            var learned = (List<int>)Get(st, "learned");
            var keepScrolls = new List<int>(scrolls);
            var keepLearned = new List<int>(learned);
            scrolls.Clear();
            learned.Clear();
            GameModeManager.Instance.SetMode(GameMode.Developer);
            string dev = GrukCipher.TypeLine(g) + " | " + string.Join(" / ", GrukCipher.Journal(g));
            GoblinCardWindow.Show(g);
            yield return Wait(0.4f);
            yield return Shot("card_dev");
            Check("GOB-034", GrukCipher.TypeLine(g) == g.Block.typeName && GoblinKnowledge.ShowsGift(Gift.LastGift) && GrukCipher.Journal(g).Contains(Gifts.Info(Gift.LastGift).Card), dev);
            GameModeManager.Instance.SetMode(GameMode.Default);
            yield return Wait(0.3f);
            yield return Shot("card_default");
            string plain = GrukCipher.TypeLine(g) + " | " + string.Join(" / ", GrukCipher.Journal(g));
            Check("GOB-035", GrukCipher.TypeLine(g) != g.Block.typeName && !GoblinKnowledge.ShowsGift(Gift.LastGift), plain);
            var layers = new List<string>();
            foreach (int n in new[] { 10, 11, 12 })
            {
                GoblinKnowledge.ReadScroll(n);
                layers.Add($"No.{n}: %{F(GoblinKnowledge.HumanShare * 100f, "0")} {GrukCipher.TypeLine(g)} / {GrukCipher.Journal(g)[0]}");
            }
            yield return Wait(0.3f);
            yield return Shot("card_decoded");
            Check("GOB-036", GoblinKnowledge.Layer == 3 && GrukCipher.TypeLine(g) == g.Block.typeName, string.Join(" · ", layers));
            Call(GoblinCardWindow.Ensure(), "Close");
            // ten carriers
            learned.Clear();
            ((List<int>)Get(st, "killGifts")).Clear();
            ((List<int>)Get(st, "killCounts")).Clear();
            int at = 0;
            for (int i = 1; i <= 10; i++)
            {
                var x = Goblin.SpawnChosen(GoblinType.Normal, A + new Vector2(6f, 4f), 1, (int)Gift.SmokeCover);
                x.Die(null);
                yield return null;
                if (at == 0 && GoblinKnowledge.Knows(Gift.SmokeCover)) at = i;
            }
            Check("GOB-037", at == 10, $"Duman Örtüsü taşıyan {at}. goblin ölünce Gift öğrenildi");
            // the Last Gift
            int e0 = errors;
            var v = V(new Vector2(0.6f, 0f));
            float h0 = v.Needs.Health.current;
            v.Movement.Stop();
            var pos = g.GroundPoint;
            g.Die(null);
            yield return Wait(1.2f);
            bool early = v.Needs.Health.current < h0;
            yield return Wait(1f);
            Check("GOB-038", !early && errors == e0 && v.Needs.Health.current < h0, $"Son Hediye: 1,2 sn'de patlama yok, 2,2 sn'de yanındaki köylünün canı {F(h0)} -> {F(v.Needs.Health.current)}; hata yok");
            // Flesh Splinter kills several
            e0 = errors;
            int dead = 0;
            var crowd = new List<Villager>();
            for (int i = 0; i < 6; i++)
            {
                var x = V(new Vector2(-6f + (i % 3) * 0.7f, 3f + (i / 3) * 0.7f));
                x.Needs.Health.Set(4f);
                crowd.Add(x);
            }
            var splinter = Goblin.SpawnChosen(GoblinType.Normal, A + new Vector2(-6.5f, 3f), 5, (int)Gift.FleshSplinter);
            splinter.SetBaseMaxHealth(3000f);
            splinter.SetHealth(3000f);
            yield return Until(() => crowd.TrueForAll(x => x == null || x.IsDead), 25f);
            foreach (var x in crowd) if (x == null || x.IsDead) dead++;
            Check("GOB-039", errors == e0 && dead >= 4, $"Et Kıymığı taşıyan goblin {dead} köylüyü öldürdü, hata çıkmadı");
            scrolls.Clear();
            scrolls.AddRange(keepScrolls);
            learned.Clear();
            learned.AddRange(keepLearned);
        }

        IEnumerator S_Raids()
        {
            var dir = Object.FindAnyObjectByType<GoblinDirector>();
            int today = GameClock.Today;
            float keepNext = (float)Get(dir, "nextWanderingDay");
            SetField(dir, "nextWanderingDay", -1f);
            // the peace days: noon after noon
            int came = 0;
            for (int d = 0; d < GS.peaceDays; d++)
            {
                Clock(d, 11.99f);
                yield return Until(() => GameCalendar.Hour >= 12.02f, 3f);
                yield return null;
                foreach (var g in GoblinDirector.Groups) if (g.kind == (int)GroupKind.Wandering || g.raiding) came++;
            }
            Check("GOB-030", came == 0, $"İlk {GS.peaceDays} günün her öğlesi oynandı: gezgin grup / baskın {came}");
            // after: every three days
            var days = new List<int>();
            var known = new HashSet<int>();
            foreach (var g in GoblinDirector.Groups) known.Add(g.id);
            float nearest = 999f, farthest = 0f;
            for (int d = GS.peaceDays; d < GS.peaceDays + 13; d++)
            {
                Clock(d, 11.99f);
                yield return Until(() => GameCalendar.Hour >= 12.02f, 3f);
                yield return null;
                foreach (var g in GoblinDirector.Groups)
                    if (known.Add(g.id) && g.kind == (int)GroupKind.Wandering)
                    {
                        days.Add(d);
                        var ms = GoblinDirector.Members(g.id);
                        foreach (var m in ms)
                        {
                            float best = 999f;
                            foreach (var v in Villager.All) if (v != null && !v.IsDead) best = Mathf.Min(best, Vector2.Distance(v.GroundPoint, m.GroundPoint));
                            foreach (var b in Building.All) if (b != null && !b.IsAbandoned) best = Mathf.Min(best, Vector2.Distance(b.GroundPoint, m.GroundPoint));
                            nearest = Mathf.Min(nearest, best);
                            farthest = Mathf.Max(farthest, best);
                        }
                    }
                // one band at a time
                foreach (var g in new List<Goblin>(Goblin.All)) if (g != null && g.Camp < 0 && g.Group >= 0 && g.Type != GoblinType.LastJudgement && g.Type != GoblinType.Mother && g.Type != GoblinType.ChainGuard && !g.MotherChild) g.Despawn();
                yield return null;
            }
            bool every = days.Count >= 3;
            for (int i = 1; i < days.Count; i++) if (days[i] - days[i - 1] != Mathf.RoundToInt(GS.groupEveryDays)) every = false;
            Check("GOB-031", every && nearest > 36f && farthest < 78f, $"Barış günlerinden sonra gezgin grup çıkan günler: {string.Join(", ", days)}; en yakın köylü ya da binaya {F(nearest)}-{F(farthest)} hücre uzakta");
            // a band that sees a building raids
            var tower = B(BuildingType.Storage, new Vector2(6f, 0f));
            var grp = GoblinDirector.SpawnWanderingGroup();
            if (grp != null)
            {
                foreach (var m in GoblinDirector.Members(grp.id)) m.Teleport(A + new Vector2(0f, 0f) + Random.insideUnitCircle);
                yield return Until(() => grp.raiding, 6f);
                Check("GOB-031", grp.raiding, $"Binayı gören {GoblinDirector.Members(grp.id).Count} kişilik grup baskına döndü");
            }
            tower.Remove();
            Clock(Mathf.Max(1, today), 9f);
            SetField(dir, "nextWanderingDay", keepNext);
        }
    }
}
#endif
