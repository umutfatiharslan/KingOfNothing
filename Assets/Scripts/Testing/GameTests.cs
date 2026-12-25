#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Interaction;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Features;
using KingOfNothing.Utilities;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace KingOfNothing.Testing
{
    /// <summary>
    /// The in-game tests of the test list (editor only, not part of a build). Every scenario is a method S_Name: it sets a
    /// situation up with the game's own systems, plays it and notes what it measured under the ids of the test list.
    /// The notes go to TestRuns/results.txt next to the Assets folder, pictures to the same folder.
    /// Runs on the open world: start a throw-away world first.
    /// </summary>
    public partial class GameTests : MonoBehaviour
    {
        public static string Dir => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "TestRuns");
        public static bool Running { get; private set; }

        static GameTests instance;
        string scenario = "";
        int errors;
        readonly List<string> errorTexts = new List<string>();

        /// <summary>Runs the scenarios (names after S_, separated by spaces or commas; "*" = all) one after the other.</summary>
        public static void Run(string names)
        {
            if (Running) return;
            if (instance == null)
            {
                instance = new GameObject("Game Tests").AddComponent<GameTests>();
                DontDestroyOnLoad(instance.gameObject);
            }
            instance.StartCoroutine(instance.RunAll(names));
        }

        IEnumerator RunAll(string names)
        {
            Running = true;
            Application.runInBackground = true;
            Directory.CreateDirectory(Dir);
            Application.logMessageReceived += OnLog;
            var wanted = new List<string>(names.Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            var methods = new List<MethodInfo>();
            var all = typeof(GameTests).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
            if (wanted.Contains("*"))
            {
                foreach (var m in all) if (m.Name.StartsWith("S_")) methods.Add(m);
            }
            else
                foreach (var w in wanted)
                {
                    var m = Array.Find(all, x => x.Name == "S_" + w);
                    if (m != null) methods.Add(m);
                    else Line($"! {w}: no such scenario");
                }
            InputBegin();
            foreach (var m in methods)
            {
                scenario = m.Name.Substring(2);
                errors = 0;
                errorTexts.Clear();
                Line($"> {scenario}");
                yield return Prepare();
                yield return Drive((IEnumerator)m.Invoke(this, null), 240f);
                try { if (scenario != "SaveSetup" && scenario != "SaveCheck") Clean(); }
                catch (Exception e) { Line($"! {scenario}: clean-up {e.GetType().Name} {e.Message}"); }
                yield return null;
                yield return null;
                foreach (var e in errorTexts) Line($"! {scenario}: {e}");
                Line($"< {scenario} errors={errors}");
            }
            InputEnd();
            Application.logMessageReceived -= OnLog;
            Line("= done");
            Running = false;
        }

        IEnumerator Drive(IEnumerator body, float limit)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            float start = Time.realtimeSinceStartup;
            while (stack.Count > 0)
            {
                if (Time.realtimeSinceStartup - start > limit)
                {
                    Line($"! {scenario}: timeout after {limit:0} s");
                    yield break;
                }
                bool more = false;
                object current = null;
                try
                {
                    more = stack.Peek().MoveNext();
                    if (more) current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    Line($"! {scenario}: {e.GetType().Name} {e.Message} @ {FirstLine(e.StackTrace)}");
                    yield break;
                }
                if (!more)
                {
                    stack.Pop();
                    continue;
                }
                if (current is IEnumerator inner)
                {
                    stack.Push(inner);
                    continue;
                }
                yield return current as YieldInstruction;
            }
        }

        static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            foreach (var l in s.Split('\n')) if (l.Contains("KingOfNothing")) return l.Trim();
            return s.Split('\n')[0].Trim();
        }

        void OnLog(string text, string trace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            errors++;
            if (errorTexts.Count < 5) errorTexts.Add($"{type}: {text.Split('\n')[0]} @ {FirstLine(trace)}");
        }

        static void Line(string s)
        {
            try { File.AppendAllText(Path.Combine(Dir, "results.txt"), s.Replace("\n", " ") + "\n"); }
            catch (IOException) { }
        }

        // ------------------------------------------------------------------ notes

        /// <summary>One measured thing of a test: id|1 or 0|text.</summary>
        void Check(string id, bool ok, string text) => Line($"{id}|{(ok ? 1 : 0)}|{text}");
        /// <summary>Something seen that is neither right nor wrong by itself.</summary>
        void Note(string id, string text) => Line($"{id}|-|{text}");

        static string F(float v, string format = "0.##") => v.ToString(format, CultureInfo.InvariantCulture);
        static string P(Vector2 v) => $"({F(v.x, "0.0")}, {F(v.y, "0.0")})";

        /// <summary>A picture of the game view (looked at afterwards).</summary>
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Dir, name + ".jpg"), t.EncodeToJPG(82));
            Destroy(t);
        }

        /// <summary>A picture of a piece of the world (size in cells), without the windows on the screen.</summary>
        IEnumerator WorldShot(string name, Vector2 at, float height = 6f, int w = 640, int h = 400)
        {
            yield return null;
            var go = new GameObject("Test Camera");
            var c = go.AddComponent<Camera>();
            if (Cam != null) c.CopyFrom(Cam);
            c.orthographic = true;
            c.orthographicSize = height * 0.5f;
            go.transform.position = new Vector3(at.x, at.y, Cam != null ? Cam.transform.position.z : -10f);
            var rt = RenderTexture.GetTemporary(w, h, 24);
            c.targetTexture = rt;
            c.Render();
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = old;
            c.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(Path.Combine(Dir, name + ".jpg"), t.EncodeToJPG(85));
            Destroy(t);
            Destroy(go);
        }

        // ------------------------------------------------------------------ time

        /// <summary>Real seconds.</summary>
        IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>Until it is so, at most this many real seconds.</summary>
        IEnumerator Until(Func<bool> so, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!so() && Time.realtimeSinceStartup < end) yield return null;
        }

        /// <summary>Game hours at x24 (2.5 real seconds an hour), then the old speed again.</summary>
        IEnumerator Hours(float hours, float limit = 200f)
        {
            int old = TimeControl.SpeedIndex;
            TimeControl.SetSpeed(3);
            float end = GameClock.Now + hours;
            yield return Until(() => GameClock.Now >= end, limit);
            TimeControl.SetSpeed(old);
        }

        static void Clock(int day, float hour) => GameClock.Ensure().SetTime(day, hour * MapData.Instance.Gameplay.HourSeconds);
        /// <summary>The clock jumps (no hour or day events in between).</summary>
        static void Jump(float hours)
        {
            float t = GameClock.Now + hours;
            // the hours of the game are counted from the first midnight
            float now = (GameClock.Today - 1) * 24f + GameCalendar.Hour + hours;
            Clock(Mathf.FloorToInt(now / 24f) + 1, Mathf.Repeat(now, 24f));
            _ = t;
        }

        // ------------------------------------------------------------------ the stage

        static MapData Map => MapData.Instance;
        static CharacterSettings C => CharacterSettings.Current;
        static StatSettings SS => StatSettings.Current;
        static WorldRules W => WorldRules.Current;
        static GoblinSettings GS => GoblinSettings.Current;
        static Camera Cam => Camera.main;

        /// <summary>The middle of a cleared meadow near the castle (28 x 18 cells).</summary>
        Vector2 A;
        bool arenaReady;
        const int ArenaW = 28, ArenaH = 18;
        readonly List<Villager> actors = new List<Villager>();
        readonly List<Villager> residents = new List<Villager>();
        bool guardResidents = true;

        /// <summary>The kingdom's own people stay where they are (they would work on, or eat, the things of the test).</summary>
        void HoldResidents()
        {
            foreach (var r in residents)
            {
                if (r == null || r.Movement == null) continue;
                r.Movement.Worker?.ClearJobs();
                r.Movement.Stop();
                r.Memory.manualHold = true;
                r.Needs.Satiety.Set(95f);
            }
        }

        IEnumerator Prepare()
        {
            TimeControl.SetPlayerPaused(false);
            TimeControl.SetSpeed(0);
            GameModeManager.Instance?.SetMode(GameMode.Default);
            Selection()?.ClearSelection();
            ObjectSelection.Clear();
            CloseWindows();
            guardResidents = true;
            residents.Clear();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) residents.Add(v);
            if (!arenaReady) FindArena();
            // the check after loading looks at the world as it came back: nothing is cleared, the clock is not set
            if (scenario != "SaveCheck")
            {
                ClearArena();
                Clock(Mathf.Max(1, GameClock.Today), 9f);
            }
            Look(A);
            yield return null;
            yield return null;
        }

        void Clean()
        {
            foreach (var v in actors)
                if (v != null)
                {
                    if (v.Movement != null && v.Movement.Host is Building b) b.Release(v.Movement);
                    Destroy(v.gameObject);
                }
            actors.Clear();
            foreach (var g in Goblin.All.ToArray())
                if (g != null && g.Camp < 0 && g.Brain != null && g.Type != GoblinType.LastJudgement && g.Type != GoblinType.Mother && g.Type != GoblinType.ChainGuard) g.Despawn();
            ClearArena();
            CloseWindows();
            TimeControl.SetPlayerPaused(false);
            TimeControl.SetSpeed(0);
            Selection()?.ClearSelection();
            ObjectSelection.Clear();
        }

        static void CloseWindows()
        {
            var w = CharacterWindows.Instance;
            if (w != null)
            {
                if (w.BookOpen) w.CloseBook();
                if (w.ListOpen) w.ToggleList();
                if (w.ScheduleOpen) w.ToggleSchedule();
                if (w.WorkOpen) w.ToggleWork();
            }
            if (ArchiveWindow.IsOpen) ArchiveWindow.Toggle();
            if (ScrollReaderWindow.IsOpen)
            {
                SetField(ScrollReaderWindow.Ensure(), "replay", true);
                Call(ScrollReaderWindow.Ensure(), "Close");
            }
            // a decision screen a scenario left behind would stop the clock of the next ones
            var trust = Get(typeof(KingOfNothing.Economy.RoadsideTrust), "instance") as KingOfNothing.Economy.RoadsideTrust;
            if (trust != null && Get(trust, "phase").ToString() == "Reward") Call(trust, "Give", 2);
            var c = Selection() != null ? Selection().GetComponent<ObjectCommandController>() : null;
            if (c != null) SetField(c, "menuOpen", false);
            foreach (var name in new[] { "inventoryOf", "charactersOf" }) if (BuildingWindows.Instance != null) SetField(BuildingWindows.Instance, name, null);
        }

        void FindArena()
        {
            var c0 = MapData.WorldToCell(Settlement.Center);
            float best = float.MaxValue;
            for (int dy = -70; dy <= 70; dy += 3)
            for (int dx = -70; dx <= 70; dx += 3)
            {
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 27f || d >= best) continue;
                var r = new RectInt(c0.x + dx - ArenaW / 2, c0.y + dy - ArenaH / 2, ArenaW, ArenaH);
                if (!GoodGround(r) || InZone(r.center)) continue;
                best = d;
                A = r.center;
            }
            arenaReady = best < float.MaxValue;
            Line(arenaReady ? $"# arena at {P(A)}, {best:0} cells from the castle" : "! no arena found");
            if (!arenaReady) A = Settlement.Center + new Vector2(0f, -12f);
        }

        /// <summary>In or next to a place with rules of its own (the Piper's woods, the Scream, a spring...).</summary>
        static bool InZone(Vector2 at)
        {
            foreach (var p in WorldFeatures.All)
                if (p != null && p.radius > 0f && Vector2.Distance(p.Center, at) < p.radius + 18f) return true;
            return false;
        }

        static bool GoodGround(RectInt r)
        {
            var first = Map.GetBiome(new Vector2Int(r.x + r.width / 2, r.y + r.height / 2));
            for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                var c = new Vector2Int(x, y);
                if (!Map.InBounds(c) || !Map.IsLand(c) || !Map.IsTerrainWalkable(c) || Map.TerrainSpeedAt(c) < 0.99f) return false;
                if (Map.GetObjectAt(c) is Building) return false;
            }
            return first != null;
        }

        RectInt ArenaRect => new RectInt(Mathf.RoundToInt(A.x) - ArenaW / 2, Mathf.RoundToInt(A.y) - ArenaH / 2, ArenaW, ArenaH);

        void ClearArena()
        {
            ClearRect(ArenaRect);
            FogOfWar.Reveal(A, 20f);
        }

        static void ClearRect(RectInt r)
        {
            var list = new List<WorldObject>();
            Map.CollectObjects(r, list);
            foreach (var o in list)
                if (o != null)
                {
                    if (o is Building b) b.ReleaseAll();
                    o.Remove();
                }
        }

        void Look(Vector2 at, float size = 7f)
        {
            if (Cam == null) return;
            Cam.GetComponent<KingOfNothing.CameraControl.RTSCameraController>()?.FocusOn(at, true);
            Cam.orthographicSize = size;
        }

        void Update()
        {
            if (!Running || !guardResidents) return;
            // the villagers of the world stay alive and fed while the scenarios run
            foreach (var v in residents)
            {
                if (v == null || v.IsDead) continue;
                v.Needs.Health.Set(v.MaxHealth);
                if (v.Needs.Satiety.current < 60f) v.Needs.Satiety.Set(95f);
            }
        }

        // ------------------------------------------------------------------ actors and things

        /// <summary>A villager who stands where he is put (no routine) until he gets an order.</summary>
        Villager V(Vector2 offset, VillagerRole role = VillagerRole.Villager, string name = null, bool hold = true, VillagerOrigin origin = VillagerOrigin.Free)
        {
            var v = StartingPartySpawner.Instance.SpawnVillager(role, A + offset, origin, name ?? "Test " + (actors.Count + 1));
            v.Memory.manualHold = hold;
            v.Needs.Satiety.Set(95f);
            actors.Add(v);
            return v;
        }

        static void Stat(Villager v, StatType s, int level) => v.Stats.Set(s, level);

        Goblin G(GoblinType type, Vector2 offset, int level = 1) => Goblin.Spawn(type, A + offset, -1, -1, false, level);

        WorldObject Put(SpawnableDefinition def, Vector2 offset, int amount = 0)
        {
            var cell = MapData.WorldToCell(A + offset);
            var o = WorldObjectFactory.Create(def, cell, Vector2.zero, null, Map);
            if (o != null && amount > 0) o.Amount = amount;
            return o;
        }

        static SpawnableDefinition Def(string id)
        {
            var g = StartingPartySpawner.Instance.Generator;
            var d = g.FindSpawnable(id);
            if (d != null) return d;
            foreach (var x in g.FullDeveloperPalette())
                if (x != null && (x.name == id || x.DisplayName == id)) return x;
            return null;
        }

        static BuildingDefinition BDef(BuildingType t)
        {
            foreach (var d in Map.Gameplay.buildMenu) if (d != null && d.buildingType == t) return d;
            return null;
        }

        /// <summary>A finished building of the kingdom.</summary>
        Building B(BuildingType t, Vector2 offset) => Put(BDef(t), offset) as Building;

        static SelectionManager Selection() => SelectionManager.Instance;

        static void Order(Villager v, UnitJob job) => v.Movement.Worker.Assign(job);

        static void Go(Villager v, Vector2 to)
        {
            v.Movement.Worker?.ClearJobs();
            v.Brain?.OnPlayerOrder(true);
            v.Movement.MoveTo(to);
        }

        static List<WorldObject> Things(Vector2 at, float r, Predicate<WorldObject> match = null)
        {
            var list = new List<WorldObject>();
            var c = MapData.WorldToCell(at);
            int n = Mathf.CeilToInt(r);
            Map.CollectObjects(new RectInt(c.x - n, c.y - n, n * 2 + 1, n * 2 + 1), list);
            list.RemoveAll(o => o == null || (o.GroundPoint - at).sqrMagnitude > (r + 0.5f) * (r + 0.5f) || (match != null && !match(o)));
            return list;
        }

        /// <summary>What a left click at this point would meet (for a failed click).</summary>
        string Under(Vector2 at)
        {
            var book = KingOfNothing.Special.BookSubjects.At(at);
            var o = ObjectPicker.Pick(Map, at);
            return $"okuma ekranı {TimeControl.IsReading}, kitaplı {(book != null ? book.GetType().Name : "-")}, nesne {(o != null ? o.DisplayName : "-")}, sis {FogOfWar.IsHidden(at)}, arayüz {ScreenUi.IsPointerOver(ScreenOf(at))}";
        }

        static int CountOnGround(SpawnableDefinition def, Vector2 at, float r)
        {
            int n = 0;
            foreach (var o in Things(at, r)) if (o.Definition == def) n += Mathf.Max(1, o.Amount);
            return n;
        }

        // ------------------------------------------------------------------ private things of the game (reading only what a player sees)

        static object Get(object o, string name)
        {
            var t = o is Type st ? st : o.GetType();
            var target = o is Type ? null : o;
            for (; t != null; t = t.BaseType)
            {
                const BindingFlags f = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
                var fi = t.GetField(name, f);
                if (fi != null) return fi.GetValue(fi.IsStatic ? null : target);
                var pi = t.GetProperty(name, f);
                if (pi != null) return pi.GetValue(pi.GetMethod.IsStatic ? null : target);
            }
            return null;
        }

        static void SetField(object o, string name, object value)
        {
            var t = o is Type st ? st : o.GetType();
            var target = o is Type ? null : o;
            for (; t != null; t = t.BaseType)
            {
                const BindingFlags f = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
                var fi = t.GetField(name, f);
                if (fi == null) continue;
                fi.SetValue(fi.IsStatic ? null : target, value);
                return;
            }
        }

        static object Call(object o, string name, params object[] args)
        {
            var t = o is Type st ? st : o.GetType();
            var target = o is Type ? null : o;
            for (; t != null; t = t.BaseType)
                foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    if (m.Name != name || m.GetParameters().Length != args.Length) continue;
                    return m.Invoke(m.IsStatic ? null : target, args);
                }
            throw new MissingMethodException(name);
        }

        // ------------------------------------------------------------------ the right-click menu

        ObjectCommandController Commands => Selection().GetComponent<ObjectCommandController>();

        /// <summary>The entries of the open menu: label, usable, action (sub-entries with a "> " in front).</summary>
        List<(string label, bool on, Action run)> MenuEntries()
        {
            var list = new List<(string, bool, Action)>();
            var c = Commands;
            void Add(object item, string prefix)
            {
                string label = prefix + Get(item, "Label");
                var inner = item;
                list.Add((label, (bool)Get(item, "Enabled"), () => Call(c, "Run", inner)));
                foreach (var child in (IEnumerable)Get(item, "Children")) Add(child, prefix + "> ");
            }
            foreach (var i in (IEnumerable)Get(c, "menu")) Add(i, "");
            return list;
        }

        string MenuText()
        {
            var sb = new StringBuilder();
            foreach (var e in MenuEntries()) sb.Append(sb.Length > 0 ? " · " : "").Append(e.label).Append(e.on ? "" : " (kapalı)");
            return sb.ToString();
        }

        /// <summary>Chooses the first usable entry that starts with this text.</summary>
        bool Choose(string starts)
        {
            foreach (var e in MenuEntries())
                if (e.on && e.label.StartsWith(starts, StringComparison.CurrentCulture))
                {
                    e.run();
                    return true;
                }
            return false;
        }

        bool HasEntry(string part)
        {
            foreach (var e in MenuEntries()) if (e.label.IndexOf(part, StringComparison.CurrentCulture) >= 0) return true;
            return false;
        }

        void Select(params Villager[] who)
        {
            Selection().ClearSelection();
            foreach (var v in who) Call(Selection(), "Select", v.Movement);
        }

        Vector2 ScreenOf(Vector2 world) => Cam.WorldToScreenPoint(world);

        /// <summary>The menu of an object as a right click opens it.</summary>
        void OpenMenu(WorldObject o) => Commands.OpenMenu(o, ScreenOf(o.GroundPoint), Selection().Selected);

        /// <summary>A button of the book on an item.</summary>
        static bool ItemButton(Villager v, InventoryItem item, string label)
        {
            foreach (var e in BookActions.Items)
                if (e.Label == label && e.Visible(v, item))
                {
                    e.Run(v, item);
                    return true;
                }
            return false;
        }

        static bool ItemButtonShown(Villager v, InventoryItem item, string label)
        {
            foreach (var e in BookActions.Items) if (e.Label == label) return e.Visible(v, item);
            return false;
        }

        static bool BookButtonShown(Villager v, string label)
        {
            foreach (var e in BookActions.All) if (e.Label == label) return e.Visible == null || e.Visible(v);
            return false;
        }

        static bool BookButton(Villager v, string label)
        {
            foreach (var e in BookActions.All)
                if (e.Label == label && (e.Visible == null || e.Visible(v)))
                {
                    e.Run(v);
                    return true;
                }
            return false;
        }

        // ------------------------------------------------------------------ mouse and keyboard

        Mouse mouse;
        Keyboard keys;
        readonly List<InputDevice> resting = new List<InputDevice>();
        InputSettings.BackgroundBehavior oldBackground;
        InputSettings.EditorInputBehaviorInPlayMode oldEditor;
        Vector2 pointer;
        readonly HashSet<Key> held = new HashSet<Key>();
        bool leftDown, rightDown, middleDown;

        void InputBegin()
        {
            oldBackground = InputSystem.settings.backgroundBehavior;
            oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            foreach (var d in new List<InputDevice>(InputSystem.devices))
                if ((d is UnityEngine.InputSystem.Pointer || d is Keyboard) && d.enabled)
                {
                    resting.Add(d);
                    InputSystem.DisableDevice(d);
                }
            mouse = InputSystem.AddDevice<Mouse>("Test Mouse");
            keys = InputSystem.AddDevice<Keyboard>("Test Keyboard");
            mouse.MakeCurrent();
            keys.MakeCurrent();
            pointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            SendMouse();
        }

        void InputEnd()
        {
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (keys != null) InputSystem.RemoveDevice(keys);
            mouse = null;
            keys = null;
            foreach (var d in resting) InputSystem.EnableDevice(d);
            resting.Clear();
            InputSystem.settings.backgroundBehavior = oldBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
        }

        void OnDestroy()
        {
            if (mouse != null) InputEnd();
            if (instance == this) instance = null;
            Running = false;
        }

        void SendMouse(float scroll = 0f)
        {
            var s = new MouseState { position = pointer, scroll = new Vector2(0f, scroll) };
            s = s.WithButton(MouseButton.Left, leftDown).WithButton(MouseButton.Right, rightDown).WithButton(MouseButton.Middle, middleDown);
            InputSystem.QueueStateEvent(mouse, s);
        }

        void SendKeys()
        {
            var k = new Key[held.Count];
            held.CopyTo(k);
            InputSystem.QueueStateEvent(keys, new KeyboardState(k));
        }

        IEnumerator PointAt(Vector2 screen)
        {
            pointer = screen;
            SendMouse();
            yield return null;
            yield return null;
        }

        /// <summary>button: 0 left, 1 right, 2 middle.</summary>
        IEnumerator Click(Vector2 screen, int button = 0)
        {
            yield return PointAt(screen);
            Press(button, true);
            yield return null;
            yield return null;
            Press(button, false);
            yield return null;
            yield return null;
        }

        IEnumerator ClickWorld(Vector2 world, int button = 0) => Click(ScreenOf(world), button);

        IEnumerator Drag(Vector2 from, Vector2 to, int button = 0, Action halfway = null)
        {
            yield return PointAt(from);
            Press(button, true);
            yield return null;
            for (int i = 1; i <= 12; i++)
            {
                pointer = Vector2.Lerp(from, to, i / 12f);
                SendMouse();
                yield return null;
                if (i == 8) halfway?.Invoke();
            }
            yield return null;
            Press(button, false);
            yield return null;
            yield return null;
        }

        void Press(int button, bool down)
        {
            if (button == 0) leftDown = down;
            else if (button == 1) rightDown = down;
            else middleDown = down;
            SendMouse();
        }

        IEnumerator Tap(Key key)
        {
            held.Add(key);
            SendKeys();
            yield return null;
            yield return null;
            held.Remove(key);
            SendKeys();
            yield return null;
            yield return null;
        }

        void Hold(Key key, bool down)
        {
            if (down) held.Add(key);
            else held.Remove(key);
            SendKeys();
        }

        /// <summary>A real click on a button of a window (IMGUI), by its place on the screen from the top left.</summary>
        IEnumerator GuiClick(Vector2 topLeft)
        {
            var e = new Event { type = EventType.MouseDown, button = 0, clickCount = 1, mousePosition = topLeft };
            UnityEditor.EditorGUIUtility.QueueGameViewInputEvent(e);
            yield return null;
            yield return null;
            UnityEditor.EditorGUIUtility.QueueGameViewInputEvent(new Event { type = EventType.MouseUp, button = 0, clickCount = 1, mousePosition = topLeft });
            yield return null;
            yield return null;
        }

        static string NameOf(Sprite[] frames) => frames == null || frames.Length == 0 ? "-" : $"{(frames[0] != null ? frames[0].name : "?")} x{frames.Length}";

        /// <summary>The names of the body pictures seen during these real seconds.</summary>
        IEnumerator Watch(SpriteRenderer body, float seconds, HashSet<string> into)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                if (body != null && body.sprite != null) into.Add(body.sprite.name);
                yield return null;
            }
        }

        static string Names(IEnumerable<string> set)
        {
            var l = new List<string>(set);
            l.Sort(StringComparer.Ordinal);
            return string.Join(", ", l);
        }
    }
}
#endif
