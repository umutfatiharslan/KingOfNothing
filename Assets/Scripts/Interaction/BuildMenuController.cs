using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// Build menu (B key or the "Build" button at the bottom left): choose a building, a see-through copy follows
    /// the mouse (red = cannot be built there: not land, objects in the way, castle limit, not enough materials;
    /// bridges go on land or water and may overlap other structures in developer mode), left click places a template (25% see-through). Villagers do not start on their own: select
    /// villagers, right click the template and choose Build. Shift keeps the building for another template; right
    /// click or Escape cancels. In Default mode a template needs its materials first: villagers carry them there
    /// (Supply materials: from piles on the ground or the stores) and only then can it be built; developer mode
    /// builds for free. Also draws the resource bar (top left), the game day and the game over screen.
    /// </summary>
    [DefaultExecutionOrder(-95)] // decides CapturesMouse before SelectionManager reads it
    public class BuildMenuController : MonoBehaviour
    {
        const int WindowId = 0x42554C;

        [SerializeField] MapGenerator generator;

        public static BuildMenuController Instance { get; private set; }
        /// <summary>True while a building is being placed (other systems ignore clicks then).</summary>
        public static bool CapturesMouse { get; private set; }

        bool open;
        BuildingDefinition placing;
        Vector2Int placingCell;
        bool placingValid;
        /// <summary>A building is being placed and cannot stand where the mouse is.</summary>
        public static bool PlacementBlocked => Instance != null && Instance.placing != null && !Instance.placingValid;
        string placingProblem;
        SpriteRenderer ghost;
        Rect windowRect = new Rect(10f, 0f, 320f, 10f);
        Rect buttonRect;
        Vector2 scroll;
        GUIStyle entryStyle;
        Camera cam;
        bool gameOver;
        string gameOverText;
        GUIStyle resourceStyle;

        static GameplaySettings Settings => MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;

        void Awake()
        {
            Instance = this;
            GameClock.Ensure();
            Building.AnyFell += OnBuildingFell;
        }

        void Start()
        {
            if (generator == null) generator = FindAnyObjectByType<MapGenerator>();
        }

        void OnDestroy()
        {
            Building.AnyFell -= OnBuildingFell;
            if (Instance == this) Instance = null;
            CapturesMouse = false;
            if (ghost != null) Destroy(ghost.gameObject);
        }

        void Update()
        {
            CapturesMouse = placing != null;
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard[Settings.buildMenuKey].wasPressedThisFrame)
            {
                if (placing != null) CancelPlacement();
                else open = !open;
            }
            if (placing == null) return;
            if (cam == null) cam = Camera.main;
            var map = MapData.Instance;
            if (mouse == null || cam == null || map == null || !map.IsReady) return;

            Vector2 screen = mouse.position.ReadValue();
            Vector2 world = cam.ScreenToWorldPoint(screen);
            var footprint = placing.Footprint;
            var mouseCell = MapData.WorldToCell(world);
            placingCell = new Vector2Int(mouseCell.x - footprint.x / 2, mouseCell.y - (placing.isBridge ? footprint.y / 2 : 0));
            placingValid = CanPlace(placing, placingCell, map, out placingProblem);
            UpdateGhost();

            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            if (mouse.rightButton.wasPressedThisFrame || escape)
            {
                CancelPlacement();
                return;
            }
            if (mouse.leftButton.wasPressedThisFrame && !ScreenUi.IsPointerOver(screen) && placingValid)
            {
                Place(placing, placingCell, map);
                bool shift = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
                if (!shift) CancelPlacement();
            }
        }

        // ------------------------------------------------------------------ placement

        void BeginPlacement(BuildingDefinition definition)
        {
            CancelPlacement();
            placing = definition;
            CapturesMouse = true;
            var go = new GameObject("Building Preview");
            ghost = go.AddComponent<SpriteRenderer>();
            ghost.sortingOrder = short.MaxValue - 20;
            if (definition.UsesPlaceholder && definition.FinishedSprite == null)
            {
                // A building without art yet: its coloured square
                var e = KingOfNothing.Visuals.PlaceholderCatalog.Current.Get(definition.PlaceholderId);
                ghost.sprite = KingOfNothing.Utilities.ProceduralSprites.BottomSquare;
                ghostTint = e.color;
                float size = ghost.sprite.bounds.size.x;
                go.transform.localScale = new Vector3(e.size.x / size, e.size.y / size, 1f);
                ghostPlaceholder = true;
            }
            else
            {
                ghost.sprite = definition.FinishedSprite;
                ghostTint = Color.white;
                ghostPlaceholder = false;
                go.transform.localScale = new Vector3(definition.finishedScale, definition.finishedScale, 1f);
            }
        }

        void CancelPlacement()
        {
            // CapturesMouse stays on for this frame (the click that ended the placement is not a selection click)
            placing = null;
            if (ghost != null) Destroy(ghost.gameObject);
            ghost = null;
        }

        Color ghostTint = Color.white;
        bool ghostPlaceholder;

        void UpdateGhost()
        {
            if (ghost == null || ghost.sprite == null) return;
            if (ghostPlaceholder)
            {
                var fp = placing.Footprint;
                ghost.transform.position = WorldObjectFactory.BasePoint(fp, placingCell, Vector2.zero);
            }
            else ghost.transform.position = SpritePosition(placing, ghost.sprite, placingCell);
            var t = placingValid ? Settings.placementValidTint : Settings.placementInvalidTint;
            ghost.color = new Color(t.r * ghostTint.r, t.g * ghostTint.g, t.b * ghostTint.b, t.a);
        }

        /// <summary>Where the finished sprite of a building on this cell is drawn (same rules as Building).</summary>
        public static Vector3 SpritePosition(BuildingDefinition definition, Sprite sprite, Vector2Int cell)
        {
            float scale = definition.finishedScale;
            var ground = WorldObjectFactory.BasePoint(definition.Footprint, cell, Vector2.zero);
            Vector2 position;
            if (definition.centerOnFootprint)
                position = new Vector2(cell.x + definition.Footprint.x * 0.5f, cell.y + definition.Footprint.y * 0.5f) - (Vector2)sprite.bounds.center * scale;
            else
                position = ground + new Vector2(-sprite.bounds.center.x * scale, (sprite.bounds.extents.y - sprite.bounds.center.y - definition.GroundInset) * scale);
            return new Vector3(position.x, position.y, 0f);
        }

        /// <summary>Default mode templates wait for their materials (carried by villagers); developer mode builds for free.</summary>
        public static bool NeedsMaterials(BuildingDefinition definition) =>
            !GameModeManager.IsDeveloperMode && definition.buildCost != null && definition.buildCost.Exists(c => c != null && c.item != null && c.amount > 0);

        /// <summary>Building rules: land (bridges: over water, end to end), nothing in the way, the limit, the costs.</summary>
        public static bool CanPlace(BuildingDefinition definition, Vector2Int cell, MapData map, out string problem)
        {
            problem = null;
            if (definition.maxCount >= 0 && Building.CountOf(definition) >= definition.maxCount)
            {
                problem = definition.maxCount == 1 ? $"Yalnızca bir {definition.DisplayName} olabilir" : $"En çok {definition.maxCount} tane";
                return false;
            }
            var area = new RectInt(cell, definition.Footprint);
            for (int y = area.yMin; y < area.yMax; y++)
            for (int x = area.xMin; x < area.xMax; x++)
            {
                var c = new Vector2Int(x, y);
                if (!map.InBounds(c)) { problem = "Haritanın dışında"; return false; }
                if (!definition.isBridge && !map.IsLand(c)) { problem = "Kara gerekir"; return false; }
            }
            // Bridges may overlap other structures in developer mode
            bool overlapAllowed = definition.isBridge && GameModeManager.IsDeveloperMode;
            var found = new List<WorldObject>();
            map.CollectObjects(area, found);
            foreach (var o in found)
            {
                // Bridges never lie on top of each other (they join by touching), not even in developer mode
                if (definition.isBridge && o is Building other && other.Info != null && other.Info.isBridge)
                {
                    problem = "Köprüler üst üste gelmez, uç uca eklenir";
                    return false;
                }
                if (!overlapAllowed && BlocksSite(o)) { problem = $"{o.DisplayName} yolda"; return false; }
            }
            if (definition.isBridge && !BridgeRules.CanPlace(map, area, out problem)) return false;
            return true;
        }

        /// <summary>
        /// Trees, stones, stumps, item piles and other buildings must be removed first; small things that do not
        /// block building (grass, bones, small mushrooms...) are cleared away by the template.
        /// </summary>
        static bool BlocksSite(WorldObject o) =>
            o != null && (o.BlocksBuilding || o is Building || (o.Definition != null && o.Definition.Kind == WorldObjectKind.Item));

        void Place(BuildingDefinition definition, Vector2Int cell, MapData map)
        {
            bool needs = NeedsMaterials(definition);
            var history = generator != null ? generator.History : null;
            history?.BeginAction($"Taslak: {definition.DisplayName}");
            var parent = generator != null ? generator.EditsRoot : null;
            var cleared = new List<WorldObject>();
            map.CollectObjects(new RectInt(cell, definition.Footprint), cleared);
            foreach (var o in cleared)
                if (o != null && !o.IsCarried && !BlocksSite(o)) o.Remove(); // only small things (grass, bones...)
            int start = Settings.constructionStartHealth;
            var created = WorldObjectFactory.Create(definition, cell, Vector2.zero, parent, map,
                configure: o => (o as Building)?.BeginConstruction(start, needs));
            history?.EndAction();
            if (created != null)
                Debug.Log($"[Buildings] Template of {definition.DisplayName} placed at {cell}." +
                          (needs ? $" It needs {CostText(definition)}: select villagers, right click it and choose Supply materials, then Build."
                                 : " Select villagers, right click it and choose Build."), created);
        }

        // ------------------------------------------------------------------ game over

        void OnBuildingFell(Building building)
        {
            if (building == null || building.Info == null || !building.Info.gameOverWhenDestroyed) return;
            gameOver = true;
            gameOverText = $"{building.Definition.DisplayName} düştü. Krallık kaybedildi.";
            Debug.Log("[Buildings] GAME OVER: " + gameOverText);
            if (Settings.pauseOnGameOver) TimeControl.SetGameOver(true);
        }

        // ------------------------------------------------------------------ GUI

        void OnGUI()
        {
            if (gameOver)
            {
                DrawGameOver();
                return;
            }
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;

            DrawResourceBar();

            // Bottom left: the villagers' windows and the build button (the date is on the HUD)
            buttonRect = new Rect(10f, Screen.height - 40f, 520f, 30f);
            GUILayout.BeginArea(buttonRect);
            using (new GUILayout.HorizontalScope())
            {
                // Characters, Schedule and Work (left of Build)
                var windows = CharacterWindows.Ensure();
                if (GUILayout.Toggle(windows.ListOpen, "Köylüler", GUI.skin.button, GUILayout.Width(90f)) != windows.ListOpen) windows.ToggleList();
                if (GUILayout.Toggle(windows.ScheduleOpen, "Gün Planı", GUI.skin.button, GUILayout.Width(90f)) != windows.ScheduleOpen) windows.ToggleSchedule();
                if (GUILayout.Toggle(windows.WorkOpen, "İşler", GUI.skin.button, GUILayout.Width(70f)) != windows.WorkOpen) windows.ToggleWork();
                if (GUILayout.Button(open ? $"İnşa menüsünü kapat ({Settings.buildMenuKey})" : $"İnşa ({Settings.buildMenuKey})", GUILayout.Width(170f)))
                {
                    if (placing != null) CancelPlacement();
                    open = !open;
                }
            }
            GUILayout.EndArea();
            ScreenUi.Block(buttonRect);

            if (placing != null)
            {
                var hint = new Rect(Screen.width * 0.5f - 260f, 50f, 520f, 26f);
                GUI.Box(hint, placingValid
                    ? $"{placing.DisplayName}: yerleştirmek için sol tık (Shift: devam), sağ tık / Esc: vazgeç" +
                      (NeedsMaterials(placing) ? $"  - gerekir: {CostText(placing)}" : "")
                    : $"{placing.DisplayName}: {placingProblem}");
            }

            if (!open) return;
            windowRect.x = 250f;
            windowRect.y = Screen.height - 50f - windowRect.height;
            windowRect = GUILayout.Window(WindowId, windowRect, DrawWindow, "İnşa", UiStyle.Window, GUILayout.Width(340f));
            ScreenUi.Block(windowRect);
        }

        /// <summary>Right edge of the resource bar (the clock box keeps clear of it on narrow screens).</summary>
        public static float ResourceBarRight { get; private set; }

        /// <summary>Top left: what the stores (castle and houses) hold.</summary>
        void DrawResourceBar()
        {
            if (resourceStyle == null)
                resourceStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, fontSize = 14 };
                KingOfNothing.Utilities.UiText.Fix(resourceStyle);
            var contents = Building.TreasuryContents();
            var items = new List<SpawnableDefinition>();
            foreach (var item in Settings.resourceBarItems)
                if (item != null && !items.Contains(item)) items.Add(item);
            foreach (var item in contents.Keys)
                if (!items.Contains(item)) items.Add(item);

            const float cell = 82f, height = 32f;
            var bar = new Rect(10f, 10f, Mathf.Max(1, items.Count) * cell + 10f, height);
            GUI.Box(bar, GUIContent.none, UiStyle.Window);
            ResourceBarRight = bar.xMax;
            if (items.Count == 0) GUI.Label(new Rect(bar.x + 8f, bar.y, 200f, height), "Henüz depo yok", resourceStyle);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                contents.TryGetValue(item, out int count);
                var slot = new Rect(bar.x + 6f + i * cell, bar.y + 3f, cell, height - 6f);
                DrawItem(new Rect(slot.x, slot.y, 26f, 26f), item);
                // developer mode: endless (the real amount comes back when the mode is off)
                string shown = Building.DevInfinite ? "∞" : count.ToString();
                GUI.Label(new Rect(slot.x + 30f, slot.y, cell - 30f, 26f), new GUIContent(shown, item.DisplayName), resourceStyle);
            }
            ScreenUi.Block(bar);
        }

        void DrawWindow(int id)
        {
            var menu = Settings.buildMenu;
            bool developer = GameModeManager.IsDeveloperMode;
            GUILayout.Label(developer ? "Geliştirici modu: inşa bedava, bütün kaynaklar sonsuz." : "Köylüler malzemeyi taslağa taşır (Malzeme taşı).");
            if (menu == null || menu.Count == 0)
            {
                GUILayout.Label("İnşa menüsünde bina yok.\nKing of Nothing > Setup > Create Default Map Assets komutunu çalıştır.");
            }
            else
            {
                scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(440f, menu.Count * 46f + 10f)));
                foreach (var definition in menu)
                {
                    if (definition == null) continue;
                    bool limitReached = definition.maxCount >= 0 && Building.CountOf(definition) >= definition.maxCount;
                    bool pay = NeedsMaterials(definition);
                    GUI.enabled = !limitReached;
                    using (new GUILayout.HorizontalScope())
                    {
                        var icon = definition.MenuIcon;
                        var iconRect = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f));
                        if (icon != null) DrawSprite(iconRect, icon);
                        else if (definition.UsesPlaceholder) CharacterWindows.DrawPlaceholder(iconRect, definition.PlaceholderId);
                        string cost = pay ? "Gerekir: " + CostText(definition) : "Bedava";
                        string label = $"{definition.DisplayName}  ({definition.MaxHealth} can)\n{cost}" + (limitReached ? " - sınıra ulaşıldı" : "");
                        // a long price goes to a second line instead of running out of the list
                        entryStyle ??= new GUIStyle(GUI.skin.button) { wordWrap = true };
                        if (GUILayout.Button(label, entryStyle, GUILayout.MinHeight(38f)))
                        {
                            open = false;
                            BeginPlacement(definition);
                        }
                    }
                    GUI.enabled = true;
                }
                GUILayout.EndScrollView();
            }
            if (GUILayout.Button("Kapat")) open = false;
        }

        public static string CostText(BuildingDefinition definition)
        {
            if (definition.buildCost == null || definition.buildCost.Count == 0) return "Bedava";
            var parts = new List<string>();
            foreach (var c in definition.buildCost)
                if (c != null && c.item != null && c.amount > 0) parts.Add($"{c.amount} {c.item.DisplayName}");
            return parts.Count == 0 ? "Bedava" : string.Join(", ", parts);
        }

        /// <summary>Draws an item's sprite with its tint (cooked meat...).</summary>
        public static void DrawItem(Rect area, SpawnableDefinition item)
        {
            if (item == null) return;
            // Items without art yet: their coloured square with the name
            if (item.UsesPlaceholder && item.PreviewSprite == null)
            {
                CharacterWindows.DrawPlaceholder(area, item.PlaceholderId);
                return;
            }
            var old = GUI.color;
            GUI.color = item.Tint;
            DrawSprite(area, item.PreviewSprite);
            GUI.color = old;
        }

        /// <summary>Draws a sprite of a sliced texture into a GUI rect (keeps the aspect).</summary>
        public static void DrawSprite(Rect area, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return;
            var tex = sprite.texture;
            var r = sprite.textureRect;
            var uv = new Rect(r.x / tex.width, r.y / tex.height, r.width / tex.width, r.height / tex.height);
            float aspect = r.width / Mathf.Max(1f, r.height);
            var fit = area;
            if (aspect > 1f) fit.height = area.width / aspect;
            else fit.width = area.height * aspect;
            fit.center = area.center;
            GUI.DrawTextureWithTexCoords(fit, tex, uv);
        }

        void DrawGameOver()
        {
            var rect = new Rect(Screen.width * 0.5f - 200f, Screen.height * 0.5f - 70f, 400f, 140f);
            GUILayout.BeginArea(rect, UiStyle.Window);
            GUILayout.Label("OYUN BİTTİ");
            GUILayout.Label(gameOverText);
            if (GUILayout.Button("Yine de devam et"))
            {
                gameOver = false;
                TimeControl.SetGameOver(false);
            }
            GUILayout.EndArea();
            ScreenUi.Block(rect);
        }
    }
}
