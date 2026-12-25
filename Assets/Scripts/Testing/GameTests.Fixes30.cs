#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Goblins;
using KingOfNothing.Interaction;
using KingOfNothing.Special;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Testing
{
    /// <summary>The list of 25.12.2026: work beside the walls, chimney smoke, names, the menu that closes, bubbles.</summary>
    public partial class GameTests
    {
        // ------------------------------------------------------------------ beside the walls

        IEnumerator S_FixWalls()
        {
            var types = new[] { BuildingType.Furnace, BuildingType.House, BuildingType.Tower, BuildingType.School, BuildingType.ArmyHouse, BuildingType.Church, BuildingType.Storage, BuildingType.Well };
            foreach (var type in types)
            {
                ClearArena();
                yield return null;
                var b = B(type, new Vector2(-1f, 0f));
                if (b == null) { Check("DZL-1", false, $"{type} kurulamadı"); continue; }
                yield return null;
                var walls = b.WorkBox;
                b.ApplyHit(Mathf.Max(20, b.MaxHealth / 2), null);
                Look(b.GroundPoint, 5f);
                int side = 0;
                foreach (var from in new[] { new Vector2(-6f, -1f), new Vector2(5f, -4f) })
                {
                    var v = V(from, VillagerRole.Villager, "Usta " + (side + 1));
                    Stat(v, StatType.Building, 1);
                    Order(v, new BuildJob(b));
                    yield return Until(() => Hammers(v) && !v.Movement.IsMoving, 12f);
                    yield return Wait(0.5f);
                    Vector2 p = v.GroundPoint;
                    float gap = p.x < walls.center.x ? walls.xMin - p.x : p.x - walls.xMax;
                    bool looks = BodyFlip(v) == p.x > walls.center.x;
                    Check("DZL-1", v.Movement.Worker.Current is BuildJob && gap > 0.3f && gap < 0.75f && Mathf.Abs(p.y - b.GroundPoint.y) < 0.3f && looks,
                        $"{b.DisplayName}: köylü {(p.x < walls.center.x ? "solda" : "sağda")}, duvardan {F(gap)} hücre uzakta, zeminle farkı {F(p.y - b.GroundPoint.y)}, binaya bakıyor {looks}");
                    if (side++ == 0) { yield return HammerDown(v); yield return WorldShot("fix_wall_" + type, b.GroundPoint + Vector2.up * 0.8f, 4.5f, 640, 480); }
                    else { yield return HammerDown(v); yield return WorldShot("fix_wall_" + type + "_2", b.GroundPoint + Vector2.up * 0.8f, 4.5f, 640, 480); }
                    v.Movement.Worker.ClearJobs();
                }
                foreach (var v in actors) if (v != null) Destroy(v.gameObject);
                actors.Clear();
                yield return null;
            }
        }

        static bool Hammers(Villager v) => v.Movement.Body != null && v.Movement.Body.sprite != null && v.Movement.Body.sprite.name.Contains("Interact");

        static bool BodyFlip(Villager v) => v.Movement.Body != null && v.Movement.Body.flipX;

        /// <summary>Until the picture with the hammer on the ground is shown.</summary>
        IEnumerator HammerDown(Villager v)
        {
            yield return Until(() => v.Movement.Body.sprite != null && v.Movement.Body.sprite.name.EndsWith("Hammer_1"), 3f);
        }

        // ------------------------------------------------------------------ the bakery and its smoke

        IEnumerator S_FixBakery()
        {
            foreach (var from in new[] { new Vector2(-6f, -1f), new Vector2(5f, -3f) })
            {
                ClearArena();
                yield return null;
                var b = B(BuildingType.Furnace, new Vector2(-1f, 0f));
                yield return null;
                b.Stock(C.grain, 12);
                b.Stock(C.wood, 12);
                var v = V(from, VillagerRole.Villager, "Fırıncı");
                Stat(v, StatType.Baking, 3);
                Look(b.GroundPoint, 5f);
                Order(v, new FurnaceJob(b));
                var trace = new List<string>();
                for (float t = Time.realtimeSinceStartup, next = t; Time.realtimeSinceStartup < t + 12f && !b.FurnaceWorking; )
                {
                    if (Time.realtimeSinceStartup >= next)
                    {
                        next += 0.7f;
                        trace.Add($"{P(v.GroundPoint - b.GroundPoint)} {v.Movement.Worker.Current?.Label ?? "iş yok"} hareket {v.Movement.IsMoving}");
                    }
                    yield return null;
                }
                yield return Wait(1.6f);
                if (!b.FurnaceWorking) Line($"# fırın: tahıl {b.Inventory.Count(C.grain)}, odun {b.Inventory.Count(C.wood)}, şimdi {v.Movement.Worker.Current?.Label ?? "iş yok"}: {string.Join(" | ", trace)}");
                var walls = b.WorkBox;
                Vector2 p = v.GroundPoint;
                float gap = p.x < walls.center.x ? walls.xMin - p.x : p.x - walls.xMax;
                bool looks = BodyFlip(v) == p.x > walls.center.x;
                Check("DZL-1", b.FurnaceWorking && gap > 0.3f && gap < 0.75f && looks, $"Fırıncı {(p.x < walls.center.x ? "solda" : "sağda")}: duvardan {F(gap)} hücre uzakta, fırına bakıyor {looks}, fırın çalışıyor {b.FurnaceWorking}");
                // the youngest puff is the lowest one
                Vector2 low = new Vector2(0f, 999f);
                for (float t = Time.realtimeSinceStartup + 1.2f; Time.realtimeSinceStartup < t;)
                {
                    foreach (var r in b.GetComponentsInChildren<SpriteRenderer>())
                        if (r.name == "Smoke" && r.enabled && r.transform.position.y < low.y) low = r.transform.position;
                    yield return null;
                }
                var body = b.GetComponentsInChildren<SpriteRenderer>()[0];
                foreach (var r in b.GetComponentsInChildren<SpriteRenderer>()) if (r.name == "Sprite") body = r;
                // the mouth of the chimney in the picture: 32.5 px from the left, 8 px from the top
                var mouth = new Vector2(body.bounds.min.x + 32.5f / 194f * body.bounds.size.x, body.bounds.max.y - 8f / 211f * body.bounds.size.y);
                Check("DZL-2", Mathf.Abs(low.x - mouth.x) < 0.15f && low.y > mouth.y - 0.1f && low.y < mouth.y + 0.25f, $"Duman bacanın ağzından çıkıyor: en alttaki duman baca ağzından ({F(low.x - mouth.x)}, {F(low.y - mouth.y)}) hücre uzakta");
                yield return HammerDown(v);
                yield return WorldShot("fix_bakery_" + (from.x < 0f ? "left" : "right"), b.GroundPoint + Vector2.up * 1.6f, 5.5f, 720, 560);
                v.Movement.Worker.ClearJobs();
            }
        }

        // ------------------------------------------------------------------ names

        IEnumerator S_FixNames()
        {
            ClearArena();
            var v = V(Vector2.zero, VillagerRole.Villager, "Max");
            var type = TitleType.None;
            foreach (var t in Titles.All) if (t.Name == "Varyemez") type = t.Type;
            if (type == TitleType.None) foreach (var t in Titles.All) { type = t.Type; break; }
            v.Titles.Earn(type);
            v.WearTitle(type);
            v.RefreshNameTag();
            yield return null;
            string Tag() { foreach (var t in v.GetComponentsInChildren<TextMesh>()) if (t.name == "Name Tag") return t.text; return "-"; }
            Check("DZL-3", Tag() == "Max" && v.FullName == Titles.Name(type) + " Max", $"Karakterin üstünde \"{Tag()}\", kitapta \"{v.FullName}\"");
            CharacterWindows.Ensure().ShowBook(v);
            Look(A, 5f);
            yield return Wait(0.5f);
            yield return Shot("fix_names");
            CloseWindows();
            v.WearTitle(TitleType.None);
            Check("DZL-3", Tag() == "Max" && v.FullName == "Max", $"Lakap çıkarılınca üstünde \"{Tag()}\", kitapta \"{v.FullName}\"");
        }

        // ------------------------------------------------------------------ the menu closes

        bool MenuIsOpen => (bool)Get(Commands, "menuOpen");

        IEnumerator MenuCase(string what, WorldObject o, System.Action change, bool closes = true)
        {
            Commands.OpenMenu(o, ScreenOf(o.GroundPoint), Selection().Selected);
            yield return Wait(0.5f);
            bool before = MenuIsOpen;
            change();
            yield return Wait(0.35f);
            bool after = MenuIsOpen;
            Check("DZL-4", before && after != closes, $"{what}: değişmeden önce açık {before}, sonra {(after ? "açık" : "kapalı")}");
            if (after) { SetField(Commands, "menuOpen", false); yield return null; }
        }

        IEnumerator S_FixMenu()
        {
            ClearArena();
            Look(A, 6f);
            var v = V(new Vector2(-5f, 0f));
            Select(v);
            yield return Wait(0.2f);
            var bread = Put(C.bread, new Vector2(0f, 0f), 5);
            yield return MenuCase("Ekmek yığını toplandı", bread, () => bread.Remove());
            var wood = Put(C.wood, new Vector2(1f, 0f), 6);
            yield return MenuCase("Odun yığını azaldı (yerinde duruyor)", wood, () => wood.AddAmount(-2), false);
            yield return MenuCase("Odun yığını ele alındı", wood, () => v.Movement.Carrier.Hold(wood));
            v.Movement.Carrier.DropHere();
            var tree = Put(Def("Tree1"), new Vector2(3f, 1f)) as ResourceNode;
            yield return MenuCase("Ağaç kesildi", tree, () => tree.ApplyHit(tree.MaxHealth, null));
            var bush = Put(Def("Bush1"), new Vector2(-2f, 2f)) as Gatherable;
            yield return null;
            var st = Get(bush, "st");
            SetField(st, "timed", true);
            SetField(st, "bornAt", GameClock.Now - 1000f);
            SetField(st, "pickedAt", -1f);
            bool fruit = bush.HasFruit;
            yield return MenuCase($"Çalının yemişi toplandı (yemiş vardı {fruit})", bush, () => SetField(st, "pickedAt", GameClock.Now));
            var house = B(BuildingType.House, new Vector2(4f, -3f));
            yield return MenuCase("Ev hasar aldı (yıkılmadı)", house, () => house.ApplyHit(100, null), false);
            yield return MenuCase("Ev yıkıldı", house, () => house.ApplyHit(house.MaxHealth, null));
            yield return MenuCase("Yıkık ev yok edildi", house, () => house.Remove());
            // characters: the menu stays
            var other = V(new Vector2(2f, -2f));
            Commands.OpenUnitMenu(other.Movement, ScreenOf(other.GroundPoint), Selection().Selected);
            yield return Wait(0.2f);
            Go(other, A + new Vector2(5f, 3f));
            yield return Wait(1f);
            Check("DZL-4", MenuIsOpen, $"Yürüyen köylünün menüsü açık kaldı ({MenuIsOpen})");
            SetField(Commands, "menuOpen", false);
        }

        // ------------------------------------------------------------------ bubbles

        IEnumerator BubbleCase(string name, Component who, Vector2 feet, float height)
        {
            yield return Until(() => SpeechBubble.HasBubble(who.transform), 3f);
            yield return Wait(0.35f);
            var b = BubbleObject(who);
            if (b == null) { Check("DZL-5", false, name + ": balon yok"); yield break; }
            var bg = Get(b, "background") as SpriteRenderer;
            var corner = new Vector2(bg.bounds.min.x, bg.bounds.min.y) - feet;
            Check("DZL-5", corner.x > 0.15f && corner.x < 0.8f && corner.y > height * 0.55f && corner.y < height * 1.05f, $"{name}: balonun ucu ayaktan ({F(corner.x)}, {F(corner.y)}) hücre; balon bütünüyle sağ üstte");
            yield return WorldShot("fix_bubble_" + name.Replace(' ', '_'), feet + new Vector2(0.4f, height * 0.9f), height * 3.2f, 480, 400);
        }

        IEnumerator S_FixBubbles()
        {
            ClearArena();
            Look(A, 6f);
            var v = V(new Vector2(-6f, 0f), VillagerRole.Villager, "Max");
            yield return Wait(0.3f);
            v.Movement.Face(Vector2.right);
            v.Say(Feel.Happy, 1f, true);
            yield return BubbleCase("koylu sag", v, v.GroundPoint, 1f);
            yield return Wait(2.6f);
            v.Movement.Face(Vector2.left);
            v.Say(Feel.Idea, 1f, true);
            yield return BubbleCase("koylu sol", v, v.GroundPoint, 1f);
            foreach (var role in new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer, VillagerRole.Priest, VillagerRole.Bard })
            {
                var s = V(new Vector2(-3f + (int)role, 3f), role, "Asker");
                yield return Wait(0.2f);
                s.Say(Feel.Determined, 1f, true);
                yield return BubbleCase("asker " + role, s, s.GroundPoint, 1f);
                s.transform.position = A + new Vector2(0f, -30f);
                yield return Wait(2.4f);
            }
            var words = new Dictionary<GoblinType, string> { { GoblinType.Normal, "Gruk!" }, { GoblinType.Torch, "Gruk!" }, { GoblinType.TNT, "Bum!!" }, { GoblinType.Dynamite, "Gruk!" } };
            foreach (var pair in words)
            {
                ClearArena();
                var g = G(pair.Key, new Vector2(2f, 0f));
                g.Brain.enabled = false;
                yield return Wait(0.3f);
                SpeechBubble.ShowText(g.transform, 1f, pair.Value, BubbleStyle.Goblin);
                yield return BubbleCase("goblin " + pair.Key, g, g.GroundPoint, 1f);
                yield return Wait(2.4f);
                g.Despawn();
            }
            var j = G(GoblinType.LastJudgement, new Vector2(2f, 0f));
            j.Brain.enabled = false;
            yield return Wait(0.3f);
            SpeechBubble.ShowText(j.transform, 1f, "Bağışık", BubbleStyle.LastJudgement);
            yield return BubbleCase("son yargi yazi", j, j.GroundPoint, 1f);
            yield return Wait(2.6f);
            j.Despawn();
            foreach (var m in new List<MercyBeing>(MercyBeing.AllMercy)) if (m is Silence) Destroy(m.gameObject);
            yield return null;
            var being = MercyBeing.Create(MercyKind.Silence, A + new Vector2(8f, 0f));
            if (being != null)
            {
                SpeechBubble.ShowText(being.transform, 2.4f, "You!", BubbleStyle.Silence);
                yield return BubbleCase("sessizlik", being, being.GroundPoint, being.Hitbox.height);
                Destroy(being.gameObject);
            }
        }
    }
}
#endif
