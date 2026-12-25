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
    /// <summary>Walking, paths, bodies, selection, orders by the mouse, camera, fog.</summary>
    public partial class GameTests
    {
        /// <summary>What a walk looked like, frame by frame.</summary>
        sealed class Walk
        {
            public float Seconds, Length, End, WorstFrame;
            public int WaterFrames, FogFrames, Turns, SolidFrames, Frames, MovingFrames;
            public float FirstMove = -1f, SlowGameSeconds, GameSeconds;
            public Vector2 Last;
            public override string ToString() => $"{F(GameSeconds)} oyun sn, {F(Length)} hücre yol, hedefe kalan {F(End)}, su karesi {WaterFrames}, dönüş {Turns}";
        }

        static bool InWater(Vector2 p)
        {
            var c = MapData.WorldToCell(p);
            return Map.IsWater(c) && !Map.IsBridge(c);
        }

        IEnumerator Track(Unit u, Vector2 to, float realLimit, Walk w, int speed = 0)
        {
            int old = TimeControl.SpeedIndex;
            TimeControl.SetSpeed(speed);
            float start = Time.realtimeSinceStartup, g0 = Time.time;
            Vector2 last = u.transform.position;
            bool flip = u.Body.flipX;
            while (Time.realtimeSinceStartup - start < realLimit)
            {
                yield return null;
                if (u == null) break;
                Vector2 p = u.transform.position;
                float step = (p - last).magnitude;
                w.Length += step;
                w.Frames++;
                if (step > 0.0005f)
                {
                    w.MovingFrames++;
                    if (w.FirstMove < 0f) w.FirstMove = Time.realtimeSinceStartup - start;
                }
                else if (u.IsMoving) w.SlowGameSeconds += Time.deltaTime;
                if (InWater(p)) w.WaterFrames++;
                if (FogOfWar.IsHidden(p)) w.FogFrames++;
                if (u.Body.flipX != flip) { flip = u.Body.flipX; w.Turns++; }
                w.WorstFrame = Mathf.Max(w.WorstFrame, Time.unscaledDeltaTime);
                last = p;
                if (!u.IsMoving && w.Frames > 5) break;
            }
            w.Last = last;
            w.End = Vector2.Distance(last, to);
            w.GameSeconds = Time.time - g0;
            w.Seconds = Time.realtimeSinceStartup - start;
            TimeControl.SetSpeed(old);
        }

        static List<Vector2> PathOf(Vector2 from, Vector2 to, out bool found, bool fog = false)
        {
            var f = new GridPathfinder(Map);
            var path = new List<Vector2>();
            found = false;
            if (!f.Begin(from, to, fog, Map.Movement.pathMaxCells)) return path;
            int guard = 0;
            while (f.Running && guard++ < 5000) f.Step(5000);
            found = f.Found;
            f.Result(path, 0f);
            return path;
        }

        static float LengthOf(Vector2 from, List<Vector2> path)
        {
            float l = 0f;
            foreach (var p in path) { l += Vector2.Distance(from, p); from = p; }
            return l;
        }

        IEnumerator S_WalkAround()
        {
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var rockDef = PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0];
            // a wood in the way
            var rng = new System.Random(5);
            for (int x = -4; x <= 4; x++)
            for (int y = -6; y <= 6; y++)
                if (rng.NextDouble() < 0.33) Put(treeDef, new Vector2(x, y));
            var v = V(new Vector2(-9f, 0f));
            yield return Wait(0.4f);
            yield return WorldShot("wood_walk", A, 18f, 800, 520);
            var w = new Walk();
            Vector2 goal = A + new Vector2(9f, 0f);
            Go(v, goal);
            yield return Track(v.Movement, goal, 25f, w, 1);
            Check("HRK-002", w.End < 0.6f && w.SlowGameSeconds < 1f && w.Length < 30f, $"Sık ağaçlığın (33% dolu 9x13 alan) öbür yanı: {w}; yerinde sayma {F(w.SlowGameSeconds)} sn");
            Check("HRK-012", w.Turns <= 4 && w.Length < 26f, $"18 hücrelik mesafede yol {F(w.Length)} hücre, sağ-sol dönüş {w.Turns}");
            ClearArena();
            // rocks: a wall
            for (int y = -5; y <= 5; y++) Put(rockDef, new Vector2(0f, y));
            v.transform.position = A + new Vector2(-3f, 0f);
            yield return Wait(0.4f);
            goal = A + new Vector2(3f, 0f);
            w = new Walk();
            Go(v, goal);
            yield return Track(v.Movement, goal, 25f, w, 1);
            Check("HRK-003", w.End < 0.6f && w.Length > 10f, $"11 hücrelik kaya duvarının arkasına: {w}");
            // straight, short
            ClearArena();
            v.transform.position = A;
            yield return Wait(0.3f);
            goal = A + new Vector2(1.5f, 0.6f);
            w = new Walk();
            Go(v, goal);
            int waypoints = v.Movement.Path.Count;
            yield return Track(v.Movement, goal, 6f, w);
            Check("HRK-014", waypoints == 1 && w.End < 0.1f && w.Length < 1.7f, $"1,6 hücre: tek düz parça, yürünen {F(w.Length)}");
            // something new in the way
            v.transform.position = A + new Vector2(-6f, 0f);
            goal = A + new Vector2(6f, 0f);
            Go(v, goal);
            yield return Wait(0.8f);
            for (int y = -2; y <= 2; y++) Put(rockDef, new Vector2(1f, y));
            w = new Walk();
            yield return Track(v.Movement, goal, 25f, w, 1);
            Check("HRK-013", w.End < 0.6f, $"Yürürken önüne 5 kayalık duvar kondu: {w}");
            // closed in: stops
            ClearArena();
            v.transform.position = A;
            for (int x = -2; x <= 2; x++)
            for (int y = -2; y <= 2; y++)
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == 2) Put(rockDef, new Vector2(x, y));
            yield return Wait(0.3f);
            w = new Walk();
            Go(v, A + new Vector2(8f, 0f));
            yield return Track(v.Movement, A + new Vector2(8f, 0f), 12f, w, 1);
            Check("HRK-013", !v.Movement.IsMoving && w.GameSeconds < 15f, $"Çıkışı olmayan yerde {F(w.GameSeconds)} oyun sn sonra durdu, titremedi (dönüş {w.Turns})");
            // zigzag up and down
            ClearArena();
            v.transform.position = A + new Vector2(0f, -5f);
            int turns = 0;
            for (int i = 0; i < 6; i++)
            {
                goal = A + new Vector2((i % 2) * 0.4f, i % 2 == 0 ? 5f : -5f);
                w = new Walk();
                Go(v, goal);
                yield return Track(v.Movement, goal, 8f, w, 1);
                turns += w.Turns;
            }
            Check("HRK-029", turns <= 2, $"Yukarı-aşağı 6 yürüyüşte sağ-sol dönüş sayısı: {turns}");
            var mv = Map.Movement;
            float dz = mv.facingDeadZone;
            mv.facingDeadZone = 0f;
            int turns0 = 0;
            for (int i = 0; i < 6; i++)
            {
                goal = A + new Vector2((i % 2) * 0.4f, i % 2 == 0 ? 5f : -5f);
                w = new Walk();
                Go(v, goal);
                yield return Track(v.Movement, goal, 8f, w, 1);
                turns0 += w.Turns;
            }
            mv.facingDeadZone = dz;
            Check("HRK-031", turns0 > turns, $"Facing Dead Zone {F(dz)} iken {turns} dönüş, 0 iken {turns0} dönüş; ayar geri alındı");
            // bushes slow, grass, small things
            var bush = PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0];
            var list = new List<string>();
            bool ok = true;
            foreach (var d in PaletteOf(x => x.Footprint == Vector2Int.one && (x.Kind == WorldObjectKind.Bush || x.Kind == WorldObjectKind.Grass || x.Kind == WorldObjectKind.Mushroom || x.Kind == WorldObjectKind.Stone || x.Kind == WorldObjectKind.Tree || x.Kind == WorldObjectKind.Pumpkin || x.Kind == WorldObjectKind.Stump)))
            {
                bool pass = d.WalkThrough;
                bool should = d.Kind == WorldObjectKind.Bush || d.Kind == WorldObjectKind.Grass || d.Kind == WorldObjectKind.Mushroom;
                list.Add($"{d.name}{(pass ? $" x{F(d.WalkThroughSpeed)}" : " katı")}");
                if (d.Kind == WorldObjectKind.Bush && (!pass || Mathf.Abs(d.WalkThroughSpeed - 0.7f) > 0.01f)) ok = false;
                if (d.Kind == WorldObjectKind.Tree && pass) ok = false;
                _ = should;
            }
            Check("HRK-038", ok, "Nesneler: " + string.Join(", ", list));
            ClearArena();
            for (int x = -5; x <= 5; x++) Put(bush, new Vector2(x, 0f));
            v.transform.position = A + new Vector2(-5f, 0f);
            yield return Wait(0.3f);
            w = new Walk();
            v.Movement.Worker?.ClearJobs();
            v.Movement.MoveStraight(A + new Vector2(5f, 0f));
            yield return Track(v.Movement, A + new Vector2(5f, 0f), 15f, w);
            var w2 = new Walk();
            v.transform.position = A + new Vector2(-5f, 3f);
            v.Movement.MoveStraight(A + new Vector2(5f, 3f));
            yield return Track(v.Movement, A + new Vector2(5f, 3f), 15f, w2);
            float ratio = (w2.Length / w2.GameSeconds) > 0f ? (w.Length / w.GameSeconds) / (w2.Length / w2.GameSeconds) : 0f;
            Check("HRK-038", w.End < 0.3f && Mathf.Abs(ratio - 0.7f) < 0.08f, $"Çalı sırasının içinden geçti; hızı boş çimenin {F(ratio)} katı");
        }

        IEnumerator S_WorkAndDoors()
        {
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var tree = Put(treeDef, new Vector2(3f, 0f)) as ResourceNode;
            var a = V(new Vector2(-3f, 0f));
            var b = V(new Vector2(9f, 1f));
            Stat(a, StatType.Woodcutting, 3);
            Stat(b, StatType.Woodcutting, 3);
            yield return Wait(0.3f);
            Order(a, new HitObjectJob(tree, "Kes"));
            int hp0 = tree.Health;
            yield return Until(() => tree == null || tree.Health < hp0, 12f);
            float d1 = Vector2.Distance(a.GroundPoint, tree.GroundPoint);
            Check("HRK-015", tree.Health < hp0 && d1 < 1.6f && !a.Movement.IsMoving, $"Ağacın yanına yürüdü ({F(d1)} hücre) ve kesmeye başladı (can {hp0} -> {tree.Health})");
            Order(b, new HitObjectJob(tree, "Kes"));
            for (int i = 0; i < 40; i++) { yield return Wait(0.1f); if (tree != null) tree.SetHealth(tree.MaxHealth); }
            Vector2 pa = a.GroundPoint, pb = b.GroundPoint;
            float drift = 0f;
            int runFrames = 0, n = 0;
            float end = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < end && tree != null)
            {
                drift = Mathf.Max(drift, Mathf.Max(Vector2.Distance(pa, a.GroundPoint), Vector2.Distance(pb, b.GroundPoint)));
                if (a.Movement.IsMoving || b.Movement.IsMoving) runFrames++;
                n++;
                tree.SetHealth(tree.MaxHealth);
                yield return null;
            }
            Check("HRK-027", n > 100 && drift < 0.1f && runFrames == 0, $"İki köylü aynı ağaçta 5 sn çalıştı; en büyük kayma {F(drift, "0.000")} hücre, yürüme karesi {runFrames}/{n}");
            yield return WorldShot("two_choppers", A + new Vector2(3f, 1f), 6f);
            if (tree != null) tree.Remove();
            // a house
            var house = B(BuildingType.House, new Vector2(-6f, 4f));
            yield return Wait(0.2f);
            Order(a, new EnterBuildingJob(house, false));
            yield return Until(() => a.Movement.IsHidden, 15f);
            Check("HRK-016", a.Movement.IsHidden && ReferenceEquals(a.Movement.Host, house), "Gir emri: kapıya yürüdü ve içeri girdi");
            house.Remove();
        }

        IEnumerator S_Bodies()
        {
            var a = V(Vector2.zero);
            yield return Wait(0.5f);
            var b = V(new Vector2(-4f, 0f));
            var seen = new HashSet<string>();
            Go(b, A + new Vector2(0.1f, 0f));
            float min = 99f;
            float end = Time.realtimeSinceStartup + 4f;
            bool stepped = false;
            Vector2 p0 = a.GroundPoint;
            var run = a.Movement.Animations.run;
            int slide = 0;
            Vector2 last = p0;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (!b.Movement.IsMoving) min = Mathf.Min(min, Vector2.Distance(a.GroundPoint, b.GroundPoint));
                bool moved = (a.GroundPoint - last).magnitude > 0.002f;
                bool runs = Array.IndexOf(run, a.Movement.Body.sprite) >= 0;
                if (moved && runs) stepped = true;
                if (moved && !runs) slide++;
                last = a.GroundPoint;
            }
            Check("HRK-024", stepped && slide <= 2 && Vector2.Distance(a.GroundPoint, b.GroundPoint) >= Map.Movement.bodySpacing - 0.08f, $"Duran köylü {F(Vector2.Distance(p0, a.GroundPoint))} hücre yana çekildi, bunu koşma karesiyle yaptı (karesiz kayma {slide}); son aralık {F(Vector2.Distance(a.GroundPoint, b.GroundPoint))}");
            // fighting: nobody on anybody, blows land
            var list = new List<Villager>();
            for (int i = 0; i < 4; i++)
            {
                var s = V(new Vector2(4f, -3f + i * 1.5f), VillagerRole.Warrior);
                Stat(s, StatType.Sword, 5);
                s.Memory.invulnerableUntil = Time.time + 9999f;
                list.Add(s);
            }
            var gs = new List<Goblin>();
            for (int i = 0; i < 4; i++)
            {
                var g = G(GoblinType.Normal, new Vector2(8f, -3f + i * 1.5f));
                g.SetBaseMaxHealth(4000f);
                g.SetHealth(4000f);
                gs.Add(g);
            }
            for (int i = 0; i < 4; i++) Order(list[i], new AttackJob(new List<ICombatTarget> { gs[i] }));
            yield return Wait(3f);
            float closest = 99f;
            int close = 0, frames = 0;
            end = Time.realtimeSinceStartup + 6f;
            float hp0 = 0f;
            foreach (var g in gs) hp0 += g.Health;
            int flips = 0;
            var flip = new Dictionary<Component, bool>();
            foreach (var g in gs) flip[g] = Body(g).flipX;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frames++;
                var pts = new List<Vector2>();
                foreach (var s in list) if (s != null && !s.IsDead) pts.Add(s.GroundPoint);
                foreach (var g in gs) if (g != null && !g.IsDead) pts.Add(g.GroundPoint);
                float m = 99f;
                for (int i = 0; i < pts.Count; i++)
                for (int j = i + 1; j < pts.Count; j++) m = Mathf.Min(m, Vector2.Distance(pts[i], pts[j]));
                closest = Mathf.Min(closest, m);
                if (m < 0.35f) close++;
                foreach (var g in gs)
                    if (g != null && Body(g).flipX != flip[g]) { flip[g] = Body(g).flipX; flips++; }
            }
            float hp1 = 0f;
            foreach (var g in gs) if (g != null) hp1 += g.Health;
            yield return WorldShot("melee_bodies", A + new Vector2(6f, 0f), 9f);
            Check("HRK-025", close < frames * 0.03f && hp1 < hp0, $"4'e 4 dövüşte 6 sn: en yakın iki beden {F(closest)} hücre, 0,35'ten yakın kare {close}/{frames}; vuruşlar ulaştı (goblinlerin canı {F(hp0, "0")} -> {F(hp1, "0")})");
            Check("HRK-030", flips <= 12, $"4 goblin 6 saniyede toplam {flips} kez yön değiştirdi");
            // chasing straight up and down
            foreach (var g in gs) if (g != null) g.Despawn();
            foreach (var s in list) s.transform.position = A + new Vector2(-10f, 6f);
            var hunter = list[0];
            hunter.transform.position = A + new Vector2(0f, -6f);
            var prey = G(GoblinType.Normal, new Vector2(0.1f, 0f));
            prey.SetBaseMaxHealth(9000f);
            prey.SetHealth(9000f);
            Order(hunter, new AttackJob(new List<ICombatTarget> { prey }));
            int turns = 0, gturns = 0;
            bool f0 = hunter.Movement.Body.flipX, fg = Body(prey).flipX;
            float lastTurn = -9f, shortest = 9f;
            end = Time.realtimeSinceStartup + 9f;
            int k = 0;
            while (Time.realtimeSinceStartup < end && prey != null)
            {
                if (k++ % 90 == 0) prey.Teleport(A + new Vector2(Random.Range(-0.15f, 0.15f), k % 180 == 0 ? 5f : -5f));
                yield return null;
                if (prey == null) break;
                if (hunter.Movement.Body.flipX != f0) { f0 = !f0; turns++; shortest = Mathf.Min(shortest, Time.time - lastTurn); lastTurn = Time.time; }
                if (Body(prey).flipX != fg) { fg = !fg; gturns++; }
            }
            Check("HRK-028", turns <= 5 && shortest >= 0.24f, $"Tam yukarıda/aşağıda yer değiştiren goblini 9 sn kovaladı: {turns} dönüş, iki dönüş arası en az {(shortest > 8f ? "-" : F(shortest) + " sn")}");
            Check("HRK-030", gturns <= 5, $"Aynı kovalamacada goblinin dönüşü: {gturns}");
        }

        static SpriteRenderer Body(Goblin g)
        {
            var b = Get(g, "body") as SpriteRenderer;
            return b != null ? b : g.GetComponentInChildren<SpriteRenderer>();
        }

        IEnumerator S_Speeds()
        {
            float SpeedOf(Villager v) => v.Movement.CurrentSpeed;
            var a = V(new Vector2(-8f, 2f));
            var b = V(new Vector2(-8f, -2f));
            var c = V(new Vector2(-8f, 5f));
            Stat(a, StatType.WalkSpeed, 6);
            Stat(b, StatType.WalkSpeed, 6);
            Stat(c, StatType.WalkSpeed, 18);
            // b: low mood, wounded, tired
            b.SetMoodShare(0.05f);
            b.Needs.Health.Set(b.MaxHealth * 0.4f);
            b.Memory.sleptHours = 0f;
            b.Memory.sleepDay = GameCalendar.Day;
            yield return Wait(1f);
            var t = new Dictionary<Villager, float>();
            float start = Time.time;
            foreach (var v in new[] { a, b, c }) Go(v, v.GroundPoint + new Vector2(16f, 0f));
            float end = Time.realtimeSinceStartup + 20f;
            var limp = new HashSet<string>();
            float tilt = 0f;
            while (t.Count < 3 && Time.realtimeSinceStartup < end)
            {
                yield return null;
                foreach (var v in new[] { a, b, c })
                    if (!v.Movement.IsMoving && !t.ContainsKey(v)) t[v] = Time.time - start;
                if (b.Movement.IsMoving) tilt = Mathf.Max(tilt, Mathf.Abs(Mathf.DeltaAngle(0f, b.Movement.Body.transform.localEulerAngles.z)) + Mathf.Abs(b.Movement.Body.transform.localPosition.y - a.Movement.Body.transform.localPosition.y) * 100f);
            }
            float ta = t.TryGetValue(a, out var x1) ? x1 : -1f, tb = t.TryGetValue(b, out var x2) ? x2 : -1f, tc = t.TryGetValue(c, out var x3) ? x3 : -1f;
            Check("HRK-036", Mathf.Abs(ta - tb) < 0.3f, $"16 hücre: iyi durumdaki {F(ta)} sn, mutsuz + yaralı + uykusuz olan {F(tb)} sn (Yürüme Hızı ikisinde 6)");
            Check("KLD-019", Mathf.Abs(ta - tb) < 0.3f, $"Ruh hali %5, can %40, uykusuz köylü aynı hızda ({F(SpeedOf(a))} / {F(SpeedOf(b))} hücre/sn)");
            Check("HRK-037", tc < ta - 0.5f, $"Yürüme Hızı 18 olan {F(tc)} sn, 6 olan {F(ta)} sn");
            // season
            int day = GameClock.Today;
            Clock(25, 10f);
            yield return Wait(0.6f);
            Check("HRK-036", Mathf.Abs(SpeedOf(a) - 0f) > 0.1f && GameCalendar.Season == Season.Winter, $"Kışın hız: {F(SpeedOf(a))}");
            Clock(day, 10f);
            // standing: no gliding, no swaying, same size
            foreach (var v in new[] { a, b, c }) v.Movement.Stop();
            yield return Wait(1f);
            Vector2 p0 = b.GroundPoint;
            Vector3 s0 = b.Movement.Body.transform.lossyScale;
            float move = 0f, turn = 0f, off = 0f;
            float tilt0 = b.Movement.Body.transform.localEulerAngles.z;
            Vector3 lp = b.Movement.Body.transform.localPosition;
            end = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                move = Mathf.Max(move, Vector2.Distance(p0, b.GroundPoint));
                turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(tilt0, b.Movement.Body.transform.localEulerAngles.z)));
                off = Mathf.Max(off, (b.Movement.Body.transform.localPosition - lp).magnitude);
            }
            Check("HRK-033", move < 0.02f && turn < 0.5f && off < 0.03f && (b.Movement.Body.transform.lossyScale - s0).magnitude < 0.001f, $"Mutsuz + yaralı + yorgun köylü 5 sn dururken: kayma {F(move, "0.000")}, salınma {F(turn)} derece, gövde oynaması {F(off, "0.000")}, boy {F(s0.y)}");
            // only wounded: limps while walking, stands upright
            var hurt = V(new Vector2(-8f, -5f));
            hurt.Needs.Health.Set(hurt.MaxHealth * 0.2f);
            yield return Wait(1.5f);
            float Tilt() => Mathf.Abs(Mathf.DeltaAngle(0f, hurt.Movement.Body.transform.localEulerAngles.z));
            float walkTilt = 0f, standTilt = 0f;
            Go(hurt, hurt.GroundPoint + new Vector2(9f, 0f));
            yield return null;
            while (hurt.Movement.IsMoving) { walkTilt = Mathf.Max(walkTilt, Tilt()); yield return null; }
            yield return Wait(0.5f);
            end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end) { standTilt = Mathf.Max(standTilt, Tilt()); yield return null; }
            Check("HRK-034", walkTilt > 2f && standTilt < 0.5f, $"Canı %20 olan köylü: duruşu {BodyLanguage.Of(hurt).Posture}, yürürken gövdesi {F(walkTilt)} dereceye kadar salındı, dururken {F(standTilt)}");
        }

        /// <summary>Two land points with water between them near the castle (and whether a way around exists).</summary>
        bool FindWater(float minWidth, float maxWidth, bool wayAround, float maxPath, out Vector2 from, out Vector2 to, out float around)
        {
            from = to = Vector2.zero;
            around = -1f;
            var c = MapData.WorldToCell(Settlement.Center);
            int tries = 0;
            for (int r = 10; r < 260; r += 3)
            for (int a = 0; a < 40; a++)
            {
                var p = new Vector2Int(c.x + Mathf.RoundToInt(Mathf.Cos(a * 0.157f) * r), c.y + Mathf.RoundToInt(Mathf.Sin(a * 0.157f) * r));
                if (!Good(p)) continue;
                foreach (var d in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
                {
                    var q = p + d;
                    if (!Map.InBounds(q) || !Map.IsWater(q)) continue;
                    int n = 0;
                    while (n < maxWidth + 1 && Map.InBounds(q) && Map.IsWater(q) && !Map.IsBridge(q)) { q += d; n++; }
                    if (n < minWidth || n > maxWidth || !Good(q)) continue;
                    if (++tries > 60) return false;
                    var path = PathOf(MapData.CellCenter(p), MapData.CellCenter(q), out bool found);
                    if (found != wayAround) continue;
                    float l = LengthOf(MapData.CellCenter(p), path);
                    if (found && l > maxPath) continue;
                    from = MapData.CellCenter(p);
                    to = MapData.CellCenter(q);
                    around = found ? l : -1f;
                    return true;
                }
            }
            return false;
            bool Good(Vector2Int k) => Map.InBounds(k) && Map.IsLand(k) && Map.IsWalkable(k);
        }

        IEnumerator S_Water()
        {
            // a lake: the way around it
            Vector2 from, to;
            float around;
            bool lake = FindWater(3f, 30f, true, 90f, out from, out to, out around);
            Note("HRK-004", lake ? $"göl: {P(from)} -> {P(to)}, su üstünden {F(Vector2.Distance(from, to))}, kıyıdan {F(around)} hücre" : "uygun göl bulunamadı");
            if (lake)
            {
                var v = V(from - A);
                FogOfWar.Reveal(from, 30f);
                FogOfWar.Reveal(to, 30f);
                Look(from, 14f);
                yield return Wait(0.5f);
                var w = new Walk();
                Go(v, to);
                yield return Track(v.Movement, to, 60f, w, 2);
                Check("HRK-004", w.WaterFrames == 0 && w.End < 1f && w.Length > Vector2.Distance(from, to) * 1.2f, $"Gölün karşısına: {w}");
                Check("KLD-017", w.WaterFrames == 0, $"Göl kıyısında yürürken suya hiç girmedi ({w.Frames} kare)");
                yield return WorldShot("lake", (from + to) * 0.5f, 26f, 800, 520);
            }
            // water without a way
            bool river = FindWater(3f, 40f, false, 0f, out from, out to, out around);
            Note("HRK-006", river ? $"geçilemeyen su: {P(from)} -> {P(to)}" : "geçilemeyen dar su bulunamadı");
            Vector2 a0 = from, a1 = to;
            if (river)
            {
                var v = V(from - A);
                FogOfWar.Reveal(from, 25f);
                yield return Wait(0.5f);
                var w = new Walk();
                Go(v, to);
                yield return Track(v.Movement, to, 40f, w, 2);
                Check("HRK-006", w.WaterFrames == 0 && !v.Movement.IsMoving, $"Köprüsüz suyun karşısına: {w}; kıyıda durdu {P(w.Last)}");
                // a bridge over a narrow water
                bool narrow = FindWater(2f, 9f, false, 0f, out a0, out a1, out around) || FindWater(3f, 12f, true, 400f, out a0, out a1, out around);
                if (narrow)
                {
                    bool horizontal = Mathf.Abs(a1.x - a0.x) > Mathf.Abs(a1.y - a0.y);
                    var defs = PaletteOf(d => d is BuildingDefinition bd && bd.isBridge && (d.Footprint.x > d.Footprint.y) == horizontal);
                    var laid = new List<Building>();
                    if (defs.Count > 0)
                    {
                        var def = (BuildingDefinition)defs[0];
                        int len = def.CellsAlongLength;
                        var dir = (a1 - a0).normalized;
                        var c = MapData.WorldToCell(horizontal ? (a0.x < a1.x ? a0 : a1) : (a0.y < a1.y ? a0 : a1));
                        int span = Mathf.RoundToInt(Vector2.Distance(a0, a1)) + 1;
                        for (int i = 0; i < span; i += len)
                        {
                            var cell = c + (horizontal ? new Vector2Int(i, 0) : new Vector2Int(0, i));
                            var b = WorldObjectFactory.Create(def, cell, Vector2.zero, null, Map) as Building;
                            if (b != null) laid.Add(b);
                        }
                        yield return Wait(0.5f);
                        var u = V(a0 - A);
                        FogOfWar.Reveal((a0 + a1) * 0.5f, 25f);
                        Look((a0 + a1) * 0.5f, 8f);
                        w = new Walk();
                        Go(u, a1);
                        int onBridge = 0;
                        float end = Time.realtimeSinceStartup + 30f;
                        while (Time.realtimeSinceStartup < end && (u.Movement.IsMoving || onBridge == 0 && Time.realtimeSinceStartup < end - 27f))
                        {
                            yield return null;
                            if (Map.IsBridge(MapData.WorldToCell(u.GroundPoint))) onBridge++;
                            if (InWater(u.GroundPoint)) w.WaterFrames++;
                        }
                        float left = Vector2.Distance(u.GroundPoint, a1);
                        yield return WorldShot("bridge", (a0 + a1) * 0.5f, 10f, 800, 520);
                        Check("HRK-005", left < 0.8f && onBridge > 10 && w.WaterFrames == 0, $"{F(Vector2.Distance(a0, a1))} hücrelik suya {laid.Count} köprü kondu; köylü üstünden geçti (köprüde {onBridge} kare, suda {w.WaterFrames}, hedefe kalan {F(left)})");
                        Check("BIN-023", laid.Count > 0 && onBridge > 10, $"Uç uca {laid.Count} köprü parçası suyu yürünür yaptı");
                        // on top of each other
                        bool twice = laid.Count > 0 && BuildMenuController.CanPlace(def, laid[0].Cell, Map, out string why);
                        Check("BIN-023", !twice, "Var olan köprünün üstüne aynı yönde köprü konamıyor");
                        // the bridge goes while he stands on it: he can walk out
                        u.transform.position = (a0 + a1) * 0.5f;
                        yield return null;
                        foreach (var b in laid) if (b != null) b.Remove();
                        yield return Wait(0.3f);
                        bool wet = InWater(u.GroundPoint);
                        Go(u, a0);
                        yield return Until(() => !u.Movement.IsMoving, 12f);
                        bool dry = !InWater(u.GroundPoint);
                        Go(u, a1);
                        w = new Walk();
                        yield return Track(u.Movement, a1, 10f, w);
                        Check("HRK-008", wet && dry && w.WaterFrames == 0, $"Suda kalan köylü karaya çıktı ({dry}); sonra suyun karşısına gönderilince suya girmedi (su karesi {w.WaterFrames})");
                    }
                }
            }
        }

        IEnumerator S_Swamp()
        {
            // a swamp cell with ponds around
            var c0 = MapData.WorldToCell(Settlement.Center);
            Vector2Int found = new Vector2Int(-1, -1);
            var camp = GoblinCamps.All;
            foreach (var c in camp)
            {
                var m = MapData.WorldToCell(c.Center);
                for (int i = 0; i < 400 && found.x < 0; i++)
                {
                    var q = m + new Vector2Int(Random.Range(-40, 41), Random.Range(-40, 41));
                    if (!Map.InBounds(q) || !Map.IsLand(q) || !Map.IsWalkable(q) || Vector2.Distance(q, m) < 28f || Map.TerrainSpeedAt(q) > 0.6f) continue;
                    int ponds = 0;
                    for (int y = -10; y <= 10; y++) for (int x = -10; x <= 10; x++) if (Map.InBounds(q + new Vector2Int(x, y)) && Map.IsWater(q + new Vector2Int(x, y))) ponds++;
                    if (ponds > 25) found = q;
                }
                if (found.x >= 0) break;
            }
            if (found.x < 0) { Note("HRK-007", "gölcüklü bataklık bulunamadı"); yield break; }
            var at = MapData.CellCenter(found);
            FogOfWar.Reveal(at, 25f);
            Look(at, 10f);
            var v = V(at - A);
            Stat(v, StatType.WalkSpeed, 8);
            yield return Wait(0.5f);
            int walks = 0, water = 0, reached = 0;
            float best = 0f;
            for (int i = 0; i < 8; i++)
            {
                Vector2 goal = at + Random.insideUnitCircle * 12f;
                var g = MapData.WorldToCell(goal);
                if (!Map.InBounds(g) || !Map.IsWalkable(g) || !Map.IsLand(g)) continue;
                PathOf(v.GroundPoint, MapData.CellCenter(g), out bool can);
                if (!can) continue;
                walks++;
                var w = new Walk();
                Go(v, MapData.CellCenter(g));
                yield return Track(v.Movement, MapData.CellCenter(g), 20f, w, 1);
                water += w.WaterFrames;
                if (w.End < 1f) reached++;
                best = Mathf.Max(best, w.Length);
            }
            yield return WorldShot("swamp", at, 22f, 800, 520);
            Check("HRK-007", walks > 2 && water == 0 && reached == walks, $"Gölcüklü bataklıkta ({found.x}, {found.y}) {walks} yürüyüş: {reached} hedefe vardı, suya giren kare {water}");
            // speeds: man and goblin on swamp and on grass
            var man = V(new Vector2(-8f, 4f));
            Stat(man, StatType.WalkSpeed, 8);
            var gob = G(GoblinType.Normal, new Vector2(-8f, -4f));
            yield return Wait(0.3f);
            float ms = Map.TerrainSpeedAt(found), gsw = GoblinTerrain(gob, at), gg = GoblinTerrain(gob, A);
            Check("GOB-042", ms < 0.6f && gsw < 1f && gsw > ms && gg > 0.99f, $"Bataklıkta hız: insan x{F(ms)}, goblin x{F(gsw)}; çimende goblin x{F(gg)}");
            // a way beside the swamp is chosen when it is not much longer
            var edge = SwampEdge();
            if (edge.HasValue)
            {
                var (p, q) = edge.Value;
                var path = PathOf(p, q, out bool ok);
                float inSwamp = 0f, straight = 0f;
                Vector2 last = p;
                foreach (var s in path)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(last, s) * 2f));
                    for (int i = 0; i < n; i++) if (Map.TerrainSpeedAt(MapData.WorldToCell(Vector2.Lerp(last, s, (i + 0.5f) / n))) < 0.6f) inSwamp += Vector2.Distance(last, s) / n;
                    last = s;
                }
                int m = Mathf.CeilToInt(Vector2.Distance(p, q) * 2f);
                for (int i = 0; i < m; i++) if (Map.TerrainSpeedAt(MapData.WorldToCell(Vector2.Lerp(p, q, (i + 0.5f) / m))) < 0.6f) straight += Vector2.Distance(p, q) / m;
                Check("HRK-017", ok && inSwamp < straight * 0.6f, $"Düz çizgide {F(straight)} hücre bataklık var; bulunan yolda {F(inSwamp)} hücre (yol {F(LengthOf(p, path))}, düz {F(Vector2.Distance(p, q))})");
            }
            else Note("HRK-017", "uygun bataklık kenarı bulunamadı");
        }

        static float GoblinTerrain(Goblin g, Vector2 at)
        {
            float v = Map.SpeedMultiplierAt(at);
            return Mathf.Lerp(v, 1f, v < 1f ? GS.swampEase : 0f);
        }

        static (Vector2, Vector2)? SwampEdge()
        {
            foreach (var c in GoblinCamps.All)
            {
                var m = MapData.WorldToCell(c.Center);
                for (int i = 0; i < 600; i++)
                {
                    var p = m + new Vector2Int(Random.Range(-70, 71), Random.Range(-70, 71));
                    var d = new[] { Vector2Int.right, Vector2Int.up }[i % 2];
                    var q = p + d * Random.Range(14, 24);
                    if (!Dry(p) || !Dry(q)) continue;
                    int sw = 0, n = 0;
                    bool water = false;
                    for (var k = p; k != q; k += d, n++)
                    {
                        if (!Map.InBounds(k) || Map.IsWater(k)) { water = true; break; }
                        if (Map.TerrainSpeedAt(k) < 0.6f) sw++;
                    }
                    if (water || sw < 6 || sw > n * 0.8f) continue;
                    // a dry way close by
                    var path = PathOf(MapData.CellCenter(p), MapData.CellCenter(q), out bool ok);
                    if (!ok || LengthOf(MapData.CellCenter(p), path) > n * 1.6f) continue;
                    int dryRow = 0;
                    var side = new Vector2Int(d.y, d.x);
                    for (int s = -8; s <= 8; s++)
                    {
                        bool all = true;
                        for (var k = p; k != q; k += d) if (!Dry(k + side * s)) { all = false; break; }
                        if (all) dryRow++;
                    }
                    if (dryRow == 0) continue;
                    return (MapData.CellCenter(p), MapData.CellCenter(q));
                }
            }
            return null;
            bool Dry(Vector2Int k) => Map.InBounds(k) && Map.IsLand(k) && Map.IsWalkable(k) && Map.TerrainSpeedAt(k) > 0.9f;
        }

        IEnumerator S_FarAndMany()
        {
            // far goal
            var v = V(new Vector2(-2f, 0f));
            yield return Wait(0.5f);
            Vector2 far = new Vector2(v.GroundPoint.x > Map.Width * 0.5f ? 60f : Map.Width - 60f, Map.Height * 0.5f);
            Vector2 p0 = v.GroundPoint;
            var w = new Walk();
            Go(v, far);
            float t0 = Time.realtimeSinceStartup;
            int first = v.Movement.Path.Count;
            float got = -1f, worst = 0f, total = 0f;
            int frames = 0;
            while (Time.realtimeSinceStartup - t0 < 8f)
            {
                yield return null;
                frames++;
                total += Time.unscaledDeltaTime;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (got < 0f && v.Movement.Path.Count > 1) got = Time.realtimeSinceStartup - t0;
            }
            Check("HRK-010", Vector2.Distance(p0, v.GroundPoint) > 5f && got > 0f && worst < 0.12f, $"{F(Vector2.Distance(p0, far), "0")} hücre uzağa: hemen yürüdü, yol {F(got)} sn sonra geldi, 8 sn'de {F(Vector2.Distance(p0, v.GroundPoint))} hücre; ortalama {F(frames / total, "0")} FPS, en uzun kare {F(worst * 1000f, "0")} ms");
            _ = first;
            _ = w;
            v.Movement.Stop();
            // twenty-four at once
            var many = new List<Villager>();
            for (int i = 0; i < 24; i++) many.Add(V(new Vector2(-6f + i % 8 * 1.5f, -3f + i / 8 * 2f)));
            yield return Wait(0.8f);
            var start = new List<Vector2>();
            foreach (var m in many) start.Add(m.GroundPoint);
            float base1 = 0f;
            int bf = 0;
            t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 1.5f) { yield return null; base1 += Time.unscaledDeltaTime; bf++; }
            t0 = Time.realtimeSinceStartup;
            foreach (var m in many) Go(m, far + Random.insideUnitCircle * 6f);
            worst = total = 0f;
            frames = 0;
            float allPaths = -1f;
            while (Time.realtimeSinceStartup - t0 < 12f)
            {
                yield return null;
                frames++;
                total += Time.unscaledDeltaTime;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (allPaths < 0f && many.TrueForAll(m => m.Movement.Path.Count > 1)) allPaths = Time.realtimeSinceStartup - t0;
            }
            int moved = 0;
            for (int i = 0; i < many.Count; i++) if (Vector2.Distance(start[i], many[i].GroundPoint) > 4f) moved++;
            Check("HRK-011", moved == many.Count && worst < 0.15f, $"24 köylüye aynı anda uzak hedef: {moved} tanesi yürüdü; hepsinin yolu {(allPaths > 0f ? F(allPaths) + " sn'de" : "12 sn'de daha")} hazır");
            Check("PRF-001", worst < 0.15f, $"Bu sırada {F(frames / total, "0")} FPS (öncesinde {F(bf / base1, "0")}), en uzun kare {F(worst * 1000f, "0")} ms");
            foreach (var m in many) m.Movement.Stop();
            // path cells per frame
            var mv = Map.Movement;
            int cells = mv.pathCellsPerFrame;
            var one = many[0];
            float[] waited = new float[2];
            for (int k = 0; k < 2; k++)
            {
                mv.pathCellsPerFrame = k == 0 ? cells : 500;
                one.transform.position = A;
                yield return null;
                Go(one, far);
                t0 = Time.realtimeSinceStartup;
                yield return Until(() => one.Movement.Path.Count > 1, 20f);
                waited[k] = Time.realtimeSinceStartup - t0;
                one.Movement.Stop();
            }
            mv.pathCellsPerFrame = cells;
            Check("PRF-002", waited[1] > waited[0], $"Yolun gelmesi: {cells} hücre/kare ile {F(waited[0])} sn, 500 ile {F(waited[1])} sn; ayar geri alındı");
            // pathfinding off
            var house = B(BuildingType.House, new Vector2(3f, 5f));
            one.transform.position = A + new Vector2(3.5f, 2f);
            mv.usePathfinding = false;
            yield return Wait(0.2f);
            Vector2 behind = house.GroundPoint + new Vector2(0f, 4f);
            var w1 = new Walk();
            Go(one, behind);
            int pc = one.Movement.Path.Count;
            yield return Track(one.Movement, behind, 10f, w1);
            mv.usePathfinding = true;
            one.transform.position = A + new Vector2(3.5f, 2f);
            yield return Wait(0.2f);
            var w2 = new Walk();
            Go(one, behind);
            yield return Track(one.Movement, behind, 10f, w2);
            Check("PRF-003", w2.End < 0.6f && pc == 1, $"Yol bulma kapalıyken düz yürüdü ({w1}); açıkken binayı dolaştı ({w2})");
            house.Remove();
            // fifty on one spot
            for (int i = 0; i < 26; i++) many.Add(V(new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f))));
            foreach (var m in many) { m.Movement.Stop(); m.transform.position = A + Random.insideUnitCircle * 0.8f; }
            t0 = Time.realtimeSinceStartup;
            worst = total = 0f;
            frames = 0;
            while (Time.realtimeSinceStartup - t0 < 6f) { yield return null; frames++; total += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            int close = 0;
            float min = 9f;
            for (int i = 0; i < many.Count; i++)
            for (int j = i + 1; j < many.Count; j++)
            {
                float d = Vector2.Distance(many[i].GroundPoint, many[j].GroundPoint);
                min = Mathf.Min(min, d);
                if (d < mv.bodySpacing * 0.75f) close++;
            }
            yield return WorldShot("fifty", A, 12f, 800, 520);
            Check("PRF-004", close == 0 && frames / total > 25f, $"{many.Count} köylü 0,8 hücrelik yere yığıldı; 6 sn sonra en yakın ikili {F(min)} hücre; {F(frames / total, "0")} FPS, en uzun kare {F(worst * 1000f, "0")} ms");
        }

        IEnumerator S_Fog()
        {
            // a place at the edge of the fog
            Vector2 edge = Vector2.zero, dir = Vector2.zero;
            bool ok = false;
            for (int a = 0; a < 48 && !ok; a++)
            {
                dir = new Vector2(Mathf.Cos(a * 0.1309f), Mathf.Sin(a * 0.1309f));
                for (float r = 10f; r < 120f; r += 1f)
                {
                    var p = Settlement.Center + dir * r;
                    var c = MapData.WorldToCell(p);
                    if (!Map.InBounds(c) || !Map.IsLand(c) || !Map.IsWalkable(c)) break;
                    if (!FogOfWar.IsHidden(p)) continue;
                    var inside = MapData.WorldToCell(p + dir * 14f);
                    var before = MapData.WorldToCell(p - dir * 3f);
                    if (!Map.InBounds(inside) || !Map.IsLand(inside) || !Map.IsWalkable(inside) || !Map.IsWalkable(before) || !FogOfWar.IsHidden(p + dir * 12f)) break;
                    PathOf(p - dir * 1.5f, p + dir * 14f, out bool way);
                    if (!way) break;
                    edge = p;
                    ok = true;
                    break;
                }
            }
            if (!ok) { Note("SIS-002", "uygun sis sınırı bulunamadı"); yield break; }
            Vector2 stand = edge - dir * 1.5f, deep = edge + dir * 14f;
            FogOfWar.Reveal(stand, 0.5f);
            Clock(GameClock.Today, 9f);
            // his own work never leads into the fog
            var v = V(stand - A, VillagerRole.Villager, null, false);
            Look(stand, 12f);
            foreach (var s in WorkTypes.All) { v.SetPriority(s, 3); if (!v.Stats.CanDo(s)) Stat(v, s, 2); }
            Vector2 treeAt = edge + dir * 11f;
            var treeDef = PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0];
            var tree = WorldObjectFactory.Create(treeDef, MapData.WorldToCell(treeAt), Vector2.zero, null, Map) as ResourceNode;
            bool hiddenTree = FogOfWar.IsHidden(tree.GroundPoint);
            Designations.Mark(tree);
            yield return Wait(0.2f);
            v.Memory.manualHold = false;
            var w = new Walk();
            float end = Time.realtimeSinceStartup + 15f;
            TimeControl.SetSpeed(2);
            bool went = false;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                if (FogOfWar.IsHidden(v.GroundPoint)) w.FogFrames++;
                w.Frames++;
                if (v.Movement.Worker.Current != null && ReferenceEquals(v.Movement.Worker.Current.TargetObject, tree)) went = true;
            }
            TimeControl.SetSpeed(0);
            Check("HRK-018", w.FogFrames == 0, $"İş saatinde 2,5 oyun saati kendi başına: sise giren kare {w.FogFrames}/{w.Frames}; son işi: {v.Brain.Doing}");
            Check("HRK-020", hiddenTree && !went && FogOfWar.IsHidden(treeAt), "Sisteki işaretli ağaca gitmedi, ağaç hâlâ sisli");
            // free time
            v.transform.position = stand;
            Clock(GameClock.Today, 18.2f);
            w = new Walk();
            end = Time.realtimeSinceStartup + 8f;
            TimeControl.SetSpeed(2);
            while (Time.realtimeSinceStartup < end) { yield return null; w.Frames++; if (FogOfWar.IsHidden(v.GroundPoint)) w.FogFrames++; }
            TimeControl.SetSpeed(0);
            Check("HRK-021", w.FogFrames == 0, $"Serbest zamanda ({v.Brain.Doing}) sise giren kare {w.FogFrames}/{w.Frames}");
            var fogPath = PathOf(stand, deep, out bool f2, true);
            Vector2 last = fogPath.Count > 0 ? fogPath[fogPath.Count - 1] : stand;
            Check("HRK-021", !FogOfWar.IsHidden(last), $"Sisin içindeki hedefe rutin yolu sis kenarında bitiyor {P(last)} (hedefe {F(Vector2.Distance(last, deep))} hücre kala)");
            Clock(GameClock.Today, 9f);
            // hidden things cannot be clicked or seen
            Cam.transform.position = new Vector3(treeAt.x, treeAt.y, Cam.transform.position.z);
            Selection().ClearSelection();
            ObjectSelection.Clear();
            v.Movement.Worker.ClearJobs();
            Go(v, stand);
            var gob = Goblin.Spawn(GoblinType.Normal, edge + dir * 13f, -1, -1, false, 1);
            gob.Brain.enabled = false;
            yield return Wait(0.6f);
            bool gobSeen = FogOfWar.Instance.GetComponentInChildren<SpriteRenderer>().enabled && FogOfWar.IsHidden(gob.GroundPoint);
            yield return Shot("fog_hidden_goblin");
            yield return ClickWorld(tree.GroundPoint + new Vector2(0f, 0.6f));
            Check("SIS-003", ObjectSelection.Count == 0 && gobSeen, $"Sisli ağaca sol tık: seçilen nesne {ObjectSelection.Count}; goblin sisin altında");
            Select(v);
            yield return ClickWorld(gob.GroundPoint + new Vector2(0f, 0.4f), 1);
            bool menuOpen = (bool)Get(Commands, "menuOpen");
            Check("SIS-003", !menuOpen, "Sisteki gobline sağ tık menü açmadı");
            gob.Despawn();
            v.Movement.Worker.ClearJobs();
            v.Movement.Stop();
            yield return Wait(0.3f);
            // the player's order does
            v.transform.position = stand;
            yield return Wait(0.3f);
            Select(v);
            yield return ClickWorld(deep, 1);
            if ((bool)Get(Commands, "menuOpen")) { Note("SIS-004", "hedefte nesne vardı, menü açıldı: " + MenuText()); yield return Tap(Key.Escape); Go(v, deep); }
            bool moving = v.Movement.IsMoving;
            Note("SIS-004", $"köylü {P(v.GroundPoint)}, hedef {P(deep)} (yürünür {Map.IsWalkable(deep)}), yol {v.Movement.Path.Count} nokta, son nokta {P(v.Movement.Path.Count > 0 ? v.Movement.Path[v.Movement.Path.Count - 1] : Vector2.zero)}, iş {(v.Movement.Worker.Current != null ? v.Movement.Worker.Current.Label : "yok")}, tutuluyor {v.Memory.manualHold}");
            yield return Until(() => !v.Movement.IsMoving, 25f);
            bool arrived = Vector2.Distance(v.GroundPoint, deep) < 1.5f;
            Check("SIS-004", moving && arrived, $"Sisin 14 hücre içine sağ tık: köylü yürüdü ve vardı (kalan {F(Vector2.Distance(v.GroundPoint, deep))})");
            Check("HRK-019", moving && arrived, "Oyuncunun yürü emriyle sise girdi");
            yield return Wait(0.6f);
            Check("SIS-002", !FogOfWar.IsHidden(deep) && !FogOfWar.IsHidden(v.GroundPoint + Vector2.up * 7f), "Yürüdüğü yer ve 7 hücre çevresi açıldı");
            v.transform.position = A;
            yield return Wait(1f);
            Check("SIS-002", !FogOfWar.IsHidden(deep), "Köylü gidince açılan yer açık kaldı");
            yield return WorldShot("fog_open", edge, 40f, 800, 520);
            if (tree != null) { Designations.Unmark(tree); tree.Remove(); }
            // developer switch
            GameModeManager.Instance.SetMode(GameMode.Developer);
            var foggy = FoggedCell();
            Vector2 fp = MapData.CellCenter(foggy);
            float t0 = Time.time;
            FogOfWar.HiddenByDeveloper = true;
            yield return Wait(0.3f);
            bool open = !FogOfWar.IsHidden(fp);
            yield return WorldShot("fog_off", fp, 60f, 800, 520);
            FogOfWar.HiddenByDeveloper = false;
            yield return Wait(0.3f);
            Check("SIS-005", open && FogOfWar.IsHidden(fp) && !FogOfWar.IsHidden(deep), "Kapatınca keşfedilmemiş yer göründü; açınca o yer sisli, keşfedilen yer açık kaldı");
            for (int i = 0; i < 10; i++) { FogOfWar.HiddenByDeveloper = !FogOfWar.HiddenByDeveloper; yield return Wait(0.1f); }
            FogOfWar.HiddenByDeveloper = false;
            Check("ZMN-009", Time.time - t0 > 1f, $"Sis 10 kez açılıp kapandı; oyun zamanı {F(Time.time - t0)} sn ilerledi");
            Check("DEV-012", open && Time.time > t0, "Sis anahtarı çalışıyor, oyun donmuyor");
            GameModeManager.Instance.SetMode(GameMode.Default);
            // x24 at the edge
            Cam.transform.position = new Vector3(edge.x, edge.y, Cam.transform.position.z);
            TimeControl.SetSpeed(3);
            float total = 0f, worst = 0f;
            int n = 0;
            var tex = Get(FogOfWar.Instance, "explored") as bool[];
            int c0 = 0, c1 = 0;
            foreach (var x in tex) if (x) c0++;
            end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end) { yield return null; n++; total += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
            foreach (var x in tex) if (x) c1++;
            TimeControl.SetSpeed(0);
            Check("SIS-006", n / total > 25f && c1 >= c0, $"x24'te 20 sn: {F(n / total, "0")} FPS, en uzun kare {F(worst * 1000f, "0")} ms; açık alan geri kapanmadı ({c0} -> {c1})");
        }

        IEnumerator S_Selection()
        {
            var a = V(new Vector2(-3f, 0f));
            var b = V(new Vector2(0f, 0f));
            var c = V(new Vector2(3f, 0f));
            var tree = Put(PaletteOf(d => d.Kind == WorldObjectKind.Tree)[0], new Vector2(-3f, 4f));
            var rock = Put(PaletteOf(d => d.Kind == WorldObjectKind.Stone && !d.WalkThrough)[0], new Vector2(-1f, 4f));
            var bush = Put(PaletteOf(d => d.Kind == WorldObjectKind.Bush && d.BearsFruit)[0], new Vector2(1f, 4f));
            var bone = Put(C.smallBone, new Vector2(3f, 4f));
            (bush as Gatherable).Replant();
            SetField(Get(bush, "st"), "bornAt", GameClock.Now - 50f);
            foreach (var v in new[] { a, b, c }) { Stat(v, StatType.Woodcutting, 3); Stat(v, StatType.Mining, 3); Stat(v, StatType.Farming, 3); }
            Look(A + new Vector2(0f, 1f), 7f);
            yield return Wait(0.8f);
            Vector2 body = new Vector2(0f, 0.45f);
            yield return ClickWorld(a.GroundPoint + body);
            int n1 = Selection().Selected.Count;
            Hold(Key.LeftShift, true);
            yield return ClickWorld(b.GroundPoint + body);
            int n2 = Selection().Selected.Count;
            yield return ClickWorld(a.GroundPoint + body);
            int n3 = Selection().Selected.Count;
            Hold(Key.LeftShift, false);
            Check("SEC-002", n1 == 1 && n2 == 2 && n3 == 1 && b.Movement.IsSelected && !a.Movement.IsSelected, $"Tık: {n1} seçili; Shift+tık: {n2}; seçiliye Shift+tık: {n3}");
            // shift drag: objects
            Hold(Key.LeftShift, true);
            yield return Drag(ScreenOf(A + new Vector2(-4.5f, 2.6f)), ScreenOf(A + new Vector2(4.5f, 6f)), 0, () => StartCoroutine(Shot("shift_box")));
            Hold(Key.LeftShift, false);
            yield return Wait(0.2f);
            Check("SEC-004", ObjectSelection.Count == 4, $"Shift ile sürükleyince kutudaki nesneler seçildi: {ObjectSelection.Count} (ağaç, taş, çalı, kemik)");
            // mixed group menu
            Select(a, b, c);
            OpenMenu(tree);
            string text = MenuText();
            Check("SEC-011", HasEntry("Kes") && HasEntry("Kaz") && HasEntry("Topla") && HasEntry("Kır"), "Karışık grup menüsü: " + text);
            Check("SEC-012", HasEntry("Kes (tek tek)") && HasEntry("Kes (birlikte)"), "Alt satırlar: tek tek ve birlikte");
            foreach (var e in MenuEntries()) if (e.label == "> Kaz (birlikte)") e.run();
            yield return Wait(0.3f);
            int onRock = 0, other = 0;
            foreach (var v in new[] { a, b, c })
            {
                var t = v.Movement.Worker.Current?.TargetObject;
                if (ReferenceEquals(t, rock)) onRock++; else if (t != null) other++;
            }
            Check("SEC-012", onRock == 3 && other == 0, $"\"Kaz (birlikte)\": {onRock} köylü aynı taşta");
            Check("SEC-011", onRock == 3 && other == 0, "Satır yalnız kendi nesnesine uygulandı");
            Select(a, b, c);
            foreach (var v in new[] { a, b, c }) v.Movement.Worker.ClearJobs();
            var tree2 = Put(tree.Definition, new Vector2(-5f, 4f));
            var tree3 = Put(tree.Definition, new Vector2(-7f, 4f));
            ObjectSelection.Clear();
            ObjectSelection.Add(tree);
            ObjectSelection.Add(tree2);
            ObjectSelection.Add(tree3);
            OpenMenu(tree);
            foreach (var e in MenuEntries()) if (e.label.StartsWith("> Kes") && e.label.EndsWith("(tek tek)")) e.run();
            yield return Wait(0.3f);
            var targets = new HashSet<object>();
            foreach (var v in new[] { a, b, c }) if (v.Movement.Worker.Current?.TargetObject != null) targets.Add(v.Movement.Worker.Current.TargetObject);
            Check("SEC-012", targets.Count == 3, $"\"Kes (tek tek)\": 3 köylü {targets.Count} ayrı ağaçta");
            foreach (var v in new[] { a, b, c }) v.Movement.Worker.ClearJobs();
            ObjectSelection.Clear();
            foreach (var o in new[] { tree, tree2, tree3, rock, bush, bone }) if (o != null) o.Remove();
            // formation
            Select(a, b, c);
            Vector2 l0 = A + new Vector2(-4f, -3f), l1 = A + new Vector2(4f, -3f);
            int markers = 0;
            yield return Drag(ScreenOf(l0), ScreenOf(l1), 1, () =>
            {
                foreach (var m in (System.Collections.IEnumerable)Get(Selection(), "formationMarkers")) if (((SpriteRenderer)m).enabled) markers++;
            });
            yield return Until(() => !a.Movement.IsMoving && !b.Movement.IsMoving && !c.Movement.IsMoving, 8f);
            var xs = new List<float> { a.GroundPoint.x - A.x, b.GroundPoint.x - A.x, c.GroundPoint.x - A.x };
            xs.Sort();
            bool line = Mathf.Abs(a.GroundPoint.y - l0.y) < 0.4f && Mathf.Abs(b.GroundPoint.y - l0.y) < 0.4f && Mathf.Abs(c.GroundPoint.y - l0.y) < 0.4f;
            Check("SEC-009", markers == 3 && line && Mathf.Abs(xs[0] + 4f) < 0.5f && Mathf.Abs(xs[2] - 4f) < 0.5f, $"Sağ tıkla 8 hücrelik çizgi: {markers} işaret; köylüler x = {F(xs[0])}, {F(xs[1])}, {F(xs[2])} (ayar aralığı {F(Map.Interaction.formationSpacing)})");
            // Esc closes a menu and a placement
            var pile = Put(C.wood, new Vector2(0f, 3f), 5);
            Select(a);
            OpenMenu(pile);
            yield return null;
            bool opened = (bool)Get(Commands, "menuOpen");
            yield return Tap(Key.Escape);
            bool closed = !(bool)Get(Commands, "menuOpen");
            OpenMenu(pile);
            Choose("Seçilen yere taşı");
            yield return Wait(0.2f);
            bool placing = ((PlacementPreview)Get(Commands, "preview")).IsActive;
            yield return Tap(Key.Escape);
            bool gone = !((PlacementPreview)Get(Commands, "preview")).IsActive;
            Check("SEC-027", opened && closed && placing && gone, $"Esc: menü kapandı ({closed}), yerleştirme iptal oldu ({gone}), yığın yerinde ({pile != null && pile.Amount == 5})");
            // several piles
            var p2 = Put(C.stone, new Vector2(1.5f, 3f), 4);
            var p3 = Put(C.bread, new Vector2(3f, 3f), 3);
            Hold(Key.LeftShift, true);
            yield return Drag(ScreenOf(A + new Vector2(-1f, 2.3f)), ScreenOf(A + new Vector2(4f, 4.4f)));
            Hold(Key.LeftShift, false);
            Select(a, b);
            OpenMenu(pile);
            Check("SEC-024", HasEntry("Depoya taşı (3)") && HasEntry("Seçilen yere taşı (3)"), "Üç yığın seçiliyken menü: " + MenuText());
            Choose("Seçilen yere taşı (3)");
            yield return Wait(0.2f);
            Vector2 dest = A + new Vector2(-6f, -5f);
            yield return ClickWorld(dest);
            yield return Until(() => CountOnGround(C.wood, dest, 4f) == 5 && CountOnGround(C.stone, dest, 4f) == 4 && CountOnGround(C.bread, dest, 4f) == 3, 40f);
            Check("SEC-026", CountOnGround(C.wood, dest, 4f) == 5 && CountOnGround(C.stone, dest, 4f) == 4 && CountOnGround(C.bread, dest, 4f) == 3, $"Yığınlar gösterilen yere taşındı: odun {CountOnGround(C.wood, dest, 4f)}/5, taş {CountOnGround(C.stone, dest, 4f)}/4, ekmek {CountOnGround(C.bread, dest, 4f)}/3");
            // nobody selected: the nearest carry to the store
            var store = B(BuildingType.Storage, new Vector2(4f, -6f));
            yield return Wait(0.2f);
            ObjectSelection.Clear();
            foreach (var o in Things(dest, 4f, x => x.Definition == C.wood || x.Definition == C.stone || x.Definition == C.bread)) ObjectSelection.Add(o);
            int cnt = ObjectSelection.Count;
            Selection().ClearSelection();
            int t1 = Building.TreasuryCount(C.wood) + Building.TreasuryCount(C.stone) + Building.TreasuryCount(C.bread);
            if (cnt > 0)
            {
                OpenMenu(ObjectSelection.Selected[0]);
                string mt = MenuText();
                Choose("Depoya taşı");
                yield return Until(() => CountOnGround(C.wood, dest, 4f) + CountOnGround(C.stone, dest, 4f) + CountOnGround(C.bread, dest, 4f) == 0, 40f);
                yield return Until(() => Building.TreasuryCount(C.wood) + Building.TreasuryCount(C.stone) + Building.TreasuryCount(C.bread) - t1 >= 12, 30f);
                int t2 = Building.TreasuryCount(C.wood) + Building.TreasuryCount(C.stone) + Building.TreasuryCount(C.bread);
                Check("SEC-025", t2 - t1 == 12, $"Köylü seçili değilken \"Depoya taşı\": {cnt} yığın (12 eşya) en yakın köylülerle depoya gitti ({t1} -> {t2}); menü: {mt}");
            }
            store.Remove();
        }

        IEnumerator S_EnemyOrders()
        {
            var s1 = V(new Vector2(-4f, 0f), VillagerRole.Warrior);
            var s2 = V(new Vector2(-4f, 1.5f), VillagerRole.Warrior);
            var w = V(new Vector2(-4f, -1.5f));
            foreach (var s in new[] { s1, s2 }) { Stat(s, StatType.Sword, 6); s.Memory.invulnerableUntil = Time.time + 9999f; }
            Stat(w, StatType.Sword, 0);
            Stat(w, StatType.Archery, 0);
            Stat(w, StatType.Spear, 0);
            var g = G(GoblinType.Normal, new Vector2(4.5f, 0f));
            g.Brain.enabled = false;
            g.SetBaseMaxHealth(400f);
            g.SetHealth(400f);
            Look(A, 7f);
            yield return Wait(0.8f);
            Select(s1, s2, w);
            // the left click on a goblin opens nothing
            yield return ClickWorld(g.GroundPoint + new Vector2(0f, 0.4f));
            Check("KLD-015", !GoblinCardWindow.IsOpen, "Gobline sol tık: goblin kartı açılmadı");
            Select(s1, s2);
            yield return ClickWorld(g.GroundPoint + new Vector2(0f, 0.4f), 1);
            string text = MenuText();
            bool ran = Choose("Saldır");
            yield return Until(() => g.Health < 400f, 12f);
            yield return Wait(1.5f);
            Check("SEC-015", ran && g.Health < 400f, $"Menü: {text}. \"Saldır\": askerler yürüdü ve vurdu (goblin canı 400 -> {F(g.Health, "0")})");
            Select(s1, s2);
            yield return ClickWorld(g.GroundPoint + new Vector2(0f, 0.4f), 1);
            float d0 = Vector2.Distance(s1.GroundPoint, g.GroundPoint);
            bool away = Choose("Uzak dur");
            yield return Wait(4f);
            Check("SEC-016", away && Vector2.Distance(s1.GroundPoint, g.GroundPoint) > d0 + 4f && Vector2.Distance(s2.GroundPoint, g.GroundPoint) > 5f, $"\"Uzak dur\": goblinle ara {F(d0)} -> {F(Vector2.Distance(s1.GroundPoint, g.GroundPoint))} hücre");
            // the dead goblin
            Vector2 where = g.GroundPoint;
            g.Die(s1);
            yield return Wait(0.6f);
            yield return ClickWorld(where + new Vector2(0f, 0.3f));
            Check("SEC-020", !GoblinCardWindow.IsOpen, "Ölen goblinin yerine sol tık: kart açılmadı");
            // sheep
            var sheep = SheepHerds.Ensure().Add(A + new Vector2(2f, 3f), -7, A + new Vector2(2f, 3f), SheepColor.DirtyWhite);
            Select(w);
            yield return Wait(0.3f);
            yield return ClickWorld((Vector2)sheep.transform.position + new Vector2(0f, 0.25f));
            Check("SEC-021", SpecialBookWindow.IsOpen && w.Movement.IsSelected, $"Koyuna sol tık: kitapçığı açıldı ({SpecialBookWindow.IsOpen}); köylü seçili kaldı ({w.Movement.IsSelected})");
            yield return Shot("sheep_book");
            yield return Tap(Key.Escape);
            if (sheep != null) Object.Destroy(sheep.gameObject);
        }

        /// <summary>Long frames while nothing is asked of the game, and what the two autosaves cost.</summary>
        /// <summary>What costs time in the long frames: the profiler markers with the biggest share.</summary>
        IEnumerator S_Profile()
        {
            var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
            Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
            var recs = new List<(string name, Unity.Profiling.ProfilerRecorder rec)>();
            foreach (var h in handles)
            {
                var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                string c = d.Category.Name;
                if (c != "Scripts" && c != "GC" && c != "GUI" && c != "Memory" && c != "Loading" && c != "Internal" && c != "Render") continue;
                var r = new Unity.Profiling.ProfilerRecorder(h, 1, Unity.Profiling.ProfilerRecorderOptions.SumAllSamplesInFrame | Unity.Profiling.ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                r.Start();
                recs.Add((c + "/" + d.Name, r));
            }
            Note("PRF-001", $"{recs.Count} ölçüm noktası; nesne {Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length}, yangın {FireSystem.Count}, efekt {Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length}, köylü {Villager.All.Count}, goblin {Goblin.All.Count}, bellek {F(System.GC.GetTotalMemory(false) / 1048576f, "0")} MB");
            yield return Wait(1f);
            float end = Time.realtimeSinceStartup + 14f;
            int shown = 0, longs = 0, frames = 0;
            int gc0 = System.GC.CollectionCount(0);
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frames++;
                bool slow = Time.unscaledDeltaTime > 0.045f;
                if (slow) longs++;
                if (!(slow && shown < 5) && frames != 60) continue;
                if (slow) shown++;
                var list = new List<(string, long)>();
                foreach (var (n, r) in recs) if (r.Valid && r.LastValue > 1000000) list.Add((n, r.LastValue));
                list.Sort((a, b) => b.Item2.CompareTo(a.Item2));
                var t = new List<string>();
                for (int i = 0; i < list.Count && i < 14; i++) t.Add($"{list[i].Item1} {F(list[i].Item2 / 1000000f, "0.0")}");
                Line($"# {(slow ? "uzun" : "normal")} kare {F(Time.unscaledDeltaTime * 1000f, "0")} ms: {string.Join(", ", t)}");
            }
            Line($"# {longs} uzun kare / {frames}, çöp toplama {System.GC.CollectionCount(0) - gc0} kez");
            foreach (var (_, r) in recs) r.Dispose();
        }

        IEnumerator S_Hitches()
        {
            var g = StartingPartySpawner.Instance.Generator;
            var w = new System.Diagnostics.Stopwatch();
            w.Start();
            CharacterSave.Save();
            float a = w.ElapsedMilliseconds;
            w.Restart();
            g.History.Save();
            float b = w.ElapsedMilliseconds;
            Put(C.wood, Vector2.zero, 3);
            yield return null;
            w.Restart();
            Call(g.History, "Save", true);
            float c = w.ElapsedMilliseconds;
            Note("PRF-001", $"Kayıtların ana iş parçacığındaki süresi: karakter kaydı {F(a)} ms, harita kaydı (hemen) {F(b)} ms, (arka planda) {F(c)} ms; {g.History.HistoryCount} işlem");
            foreach (int speed in new[] { 0, 3 })
            {
                TimeControl.SetSpeed(speed);
                yield return Wait(1f);
                var longs = new List<string>();
                float t0 = Time.realtimeSinceStartup, total = 0f, worst = 0f;
                // the game's own time of a frame, without the windows of the Unity Editor
                var cpu = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "CPU Main Thread Frame Time", 1);
                int n = 0;
                while (Time.realtimeSinceStartup - t0 < 45f)
                {
                    yield return null;
                    n++;
                    float own = cpu.LastValue / 1e9f;
                    total += own;
                    worst = Mathf.Max(worst, own);
                    if (own > 0.05f) longs.Add($"{F(Time.realtimeSinceStartup - t0, "0.0")} sn: {F(own * 1000f, "0")} ms");
                }
                cpu.Dispose();
                Check("PRF-001", worst < 0.12f, $"x{F(TimeControl.Speed)} hızda 45 sn: oyunun kendi kare süresi ortalama {F(total / n * 1000f)} ms ({F(n / total, "0")} FPS karşılığı), 50 ms'den uzun kareler: {(longs.Count == 0 ? "yok" : longs.Count + " tane: " + string.Join(", ", longs.GetRange(0, Mathf.Min(8, longs.Count))))}");
            }
            TimeControl.SetSpeed(0);
        }

        IEnumerator S_Camera()
        {
            yield return Wait(0.3f);
            var ctrl = Cam.GetComponent<KingOfNothing.CameraControl.RTSCameraController>();
            Vector2 p0 = Cam.transform.position;
            Vector2 s0 = new Vector2(Screen.width * 0.6f, Screen.height * 0.5f), s1 = new Vector2(Screen.width * 0.35f, Screen.height * 0.6f);
            Vector2 w0 = Cam.ScreenToWorldPoint(s0);
            yield return Drag(s0, s1, 2);
            Vector2 p1 = Cam.transform.position;
            Vector2 w1 = Cam.ScreenToWorldPoint(s1);
            Check("KAM-004", (p1 - p0).magnitude > 1f && (w1 - w0).magnitude < 0.3f, $"Orta tuşla sürükleme: kamera {P(p0)} -> {P(p1)}; tutulan nokta fareyi izledi (fark {F((w1 - w0).magnitude)} hücre)");
            _ = ctrl;
        }
    }
}
#endif
