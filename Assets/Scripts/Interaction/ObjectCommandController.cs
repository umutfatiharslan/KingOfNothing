using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Persistence;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// Actions menu of map objects (opened by SelectionManager with a right click on an object) and choosing where
    /// objects are moved to. Works in Default and developer mode.
    ///  - Every kind of work in the clicked group gets its own entry (trees: Chop, gold / stones: Mine...), each
    ///    working only on its objects. Hovering an entry shows "... individually" (one character per object, each
    ///    takes the nearest one) and "... together" (all selected characters on the same object until the group is done).
    ///  - Collect: objects with health -1 (works once the inventory exists).
    ///  - Move: characters carry the objects (Default mode rules: no overlapping, red preview = not allowed).
    ///  - Developer mode adds "Destroy (Developer Mode)" and "Move (Developer Mode)" (instant, overlapping allowed).
    /// The menu of a thing that stands still (item, plant, building, goblin house) closes by itself when that thing is
    /// gone, picked up, moved or takes another shape; the menus of characters and animals stay open.
    /// Escape or right click cancels the menu / the placement.
    /// </summary>
    [DefaultExecutionOrder(-90)] // decides CapturesMouse before SelectionManager reads it
    public class ObjectCommandController : MonoBehaviour
    {
        sealed class MenuItem
        {
            public string Label;
            public bool Enabled = true;
            public System.Action Run;
            public readonly List<MenuItem> Children = new List<MenuItem>();
        }

        enum PlacementMode
        {
            None,
            Carry,
            Developer,
        }

        /// <summary>How the thing looked and where it was when its menu opened.</summary>
        struct Subject
        {
            readonly WorldObject thing;
            readonly SpawnableDefinition definition;
            readonly Vector2 ground;
            readonly int look;

            public Subject(WorldObject o)
            {
                thing = o;
                definition = o.Definition;
                ground = o.GroundPoint;
                look = o.LookState;
            }

            public bool Same => thing != null && !thing.IsCarried && thing.Definition == definition && thing.LookState == look &&
                                (thing.GroundPoint - ground).sqrMagnitude < 0.0001f;
        }

        const int MenuWindowId = 0x4B4F4F;

        [SerializeField] MapGenerator generator;
        [SerializeField] bool logActions = true;

        /// <summary>True while the menu or a placement uses the mouse (other systems ignore clicks then).</summary>
        public static bool CapturesMouse { get; private set; }
        /// <summary>A load is being placed and cannot stand where the mouse is.</summary>
        public static bool PlacementBlocked { get; private set; }

        readonly List<MenuItem> menu = new List<MenuItem>();
        readonly PlacementPreview preview = new PlacementPreview();
        readonly List<Unit> menuUnits = new List<Unit>();
        PlacementMode placement;
        bool menuOpen;
        string menuTitle;
        Subject? menuSubject;
        Rect menuRect;
        int expanded = -1, nextExpanded = -1;
        Camera cam;

        static InteractionSettings Settings => MapData.Instance != null ? MapData.Instance.Interaction : InteractionSettings.Fallback;

        void Start()
        {
            if (generator == null) generator = FindAnyObjectByType<MapGenerator>();
        }

        void OnDisable()
        {
            CapturesMouse = false;
            preview.End();
        }

        void Update()
        {
            CapturesMouse = menuOpen || preview.IsActive;
            PlacementBlocked = preview.IsActive && placement != PlacementMode.Developer && preview.AnyBlocked;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            var map = MapData.Instance;
            if (mouse == null || map == null || !map.IsReady) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;

            if (preview.IsActive)
            {
                // Leaving developer mode cancels a developer move
                if (placement == PlacementMode.Developer && !GameModeManager.IsDeveloperMode)
                {
                    EndPlacement();
                    return;
                }
                Vector2 world = cam.ScreenToWorldPoint(mouse.position.ReadValue());
                bool allowOverlap = placement == PlacementMode.Developer;
                preview.Update(MapData.WorldToCell(world), map, Settings, allowOverlap);
                if (mouse.rightButton.wasPressedThisFrame || escape) EndPlacement();
                else if (mouse.leftButton.wasPressedThisFrame && !ScreenUi.IsPointerOver(mouse.position.ReadValue()))
                {
                    if (placement == PlacementMode.Developer) ConfirmDeveloperMove();
                    else if (!preview.AnyBlocked) ConfirmCarry();
                }
                return;
            }

            if (menuOpen && (escape || KingOfNothing.Special.Silence.OrdersSilenced)) menuOpen = false;
            if (menuOpen && menuSubject.HasValue && !menuSubject.Value.Same) menuOpen = false;
            if (herding) UpdateHerding(mouse, escape);
        }

        void UpdateHerding(Mouse mouse, bool escape)
        {
            CapturesMouse = true;
            if (escape || mouse.rightButton.wasPressedThisFrame || herdSheep == null || herdShepherd == null)
            {
                herding = false;
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame || ScreenUi.IsPointerOver(mouse.position.ReadValue())) return;
            Vector2 world = cam.ScreenToWorldPoint(mouse.position.ReadValue());
            herdShepherd.Worker.Assign(new HerdJob(herdSheep, world));
            herding = false;
        }

        void EndPlacement()
        {
            preview.End();
            placement = PlacementMode.None;
        }

        // ------------------------------------------------------------------ menu

        static bool IsWorker(Unit u) => u.Villager == null || VillagerRoles.IsWorker(u.Villager.Role);
        static bool IsSoldier(Unit u) => u.Villager != null && VillagerRoles.IsSoldier(u.Villager.Role);

        /// <param name="thing">What the menu belongs to when it cannot walk: the menu closes when it changes (null for characters and animals).</param>
        void BeginMenu(string title, Vector2 screen, WorldObject thing = null)
        {
            menuTitle = title;
            menuSubject = thing != null ? new Subject(thing) : (Subject?)null;
            menuRect = new Rect(screen.x, Screen.height - screen.y, 220f, 10f);
            expanded = nextExpanded = -1;
            menuOpen = true;
            CapturesMouse = true;
        }

        /// <summary>Opens the actions menu for the object (and the selected objects if it is one of them).</summary>
        public void OpenMenu(WorldObject target, Vector2 screen, IReadOnlyList<Unit> units)
        {
            if (target == null) return;
            menu.Clear();
            menuUnits.Clear();
            foreach (var u in units) if (u != null && !u.IsHidden) menuUnits.Add(u);
            if (target is Building building)
            {
                OpenBuildingMenu(building, screen);
                return;
            }

            var group = new List<WorldObject>();
            if (ObjectSelection.Contains(target)) group.AddRange(ObjectSelection.Selected);
            else group.Add(target);
            group.RemoveAll(o => o == null || o is Building);
            if (group.Count == 0) group.Add(target);
            bool hasUnits = menuUnits.Count > 0;
            bool developer = GameModeManager.IsDeveloperMode;
            var workersAll = menuUnits.FindAll(IsWorker);
            var soldiersAll = menuUnits.FindAll(IsSoldier);

            if (!hasUnits) menu.Add(new MenuItem { Label = "Emir vermek için köylü seç", Enabled = false });

            // One entry per kind of work, each only for its own objects (villagers only)
            var byVerb = new Dictionary<string, List<ResourceNode>>();
            var verbs = new List<string>();
            var hittable = new List<ResourceNode>();
            foreach (var o in group)
            {
                if (!(o is ResourceNode node) || !node.CanBeHit) continue;
                hittable.Add(node);
                string verb = VerbFor(node);
                if (!byVerb.TryGetValue(verb, out var list))
                {
                    byVerb[verb] = list = new List<ResourceNode>();
                    verbs.Add(verb);
                }
                list.Add(node);
            }
            // Villagers do every kind of work; soldiers only cut bushes (they do not chop, mine or break anything)
            foreach (var verb in verbs)
            {
                var targets = byVerb[verb];
                // Only characters who can do this job at all (the stat is not 0)
                var workers = workersAll.FindAll(u => HitObjectJob.CanWork(u, targets[0]));
                var bushes = targets.FindAll(t => t.Definition != null && t.Definition.Kind == WorldObjectKind.Bush);
                bool soldiersHelp = soldiersAll.Count > 0 && bushes.Count > 0 && bushes.Count == targets.Count;
                if (soldiersHelp) workers.AddRange(soldiersAll);
                if (workers.Count == 0 && soldiersAll.Count > 0)
                {
                    if (bushes.Count == 0 || verb != "Topla") continue; // nothing soldiers may do here
                    workers.AddRange(soldiersAll);
                    targets = bushes;
                }
                bool canWork = workers.Count > 0;
                string why = !canWork && workersAll.Count > 0 ? $" - yapabilen yok ({StatInfo.Name(HitObjectJob.StatFor(workersAll[0], targets[0]))} 0)" : "";
                var item = new MenuItem
                {
                    Label = (targets.Count == 1 ? verb : $"{verb} ({targets.Count})") + why,
                    Enabled = canWork,
                    Run = () => AssignWork(workers, targets, verb, false),
                };
                // Individually / together only matter with several characters
                if (workers.Count > 1)
                {
                    item.Children.Add(new MenuItem { Label = $"{verb} (tek tek)", Run = () => AssignWork(workers, targets, verb, false) });
                    item.Children.Add(new MenuItem { Label = $"{verb} (birlikte)", Run = () => AssignWork(workers, targets, verb, true) });
                }
                menu.Add(item);
            }
            if (soldiersAll.Count > 0 && workersAll.Count == 0 && hittable.Count > 0 && menu.TrueForAll(m => !m.Enabled))
                menu.Add(new MenuItem { Label = "Askerler yalnızca çalı toplar ve binalara saldırır", Enabled = false });

            AddDesignationEntries(group);
            AddWorldEntries(group);

            // Sacrifice (Healing 10): the stumps a priest touches always sprout
            var stumps = group.FindAll(o => o is StumpObject st && !st.IsRegrowing);
            if (stumps.Count > 0)
            {
                var priests = menuUnits.FindAll(u => u.Villager != null && u.Villager.Role == VillagerRole.Priest && u.Villager.Stats.Has(StatType.Healing, 10));
                if (priests.Count > 0)
                    menu.Add(new MenuItem
                    {
                        Label = stumps.Count == 1 ? "Yeniden büyüt (rahip)" : $"Yeniden büyüt ({stumps.Count})",
                        Run = () =>
                        {
                            for (int i = 0; i < stumps.Count; i++)
                                priests[i % priests.Count].Worker.Assign(new RegrowStumpJob((StumpObject)stumps[i]), i >= priests.Count);
                        },
                    });
            }

            // Loot (piles of items): carried in the hands until stocked in a building
            var loot = group.FindAll(IsLoot);
            if (loot.Count > 0)
            {
                // Shift + click / Shift + drag selects many piles: they all go to the stores (or to a chosen place below)
                var haulers = menuUnits.FindAll(u => u.Villager == null || (!u.Villager.IsCaptive && !u.Villager.IsBard));
                bool auto = haulers.Count == 0;
                if (auto) haulers = NearestFreeVillagers(loot[0].GroundPoint, Mathf.Min(3, loot.Count));
                menu.Add(new MenuItem
                {
                    Label = (loot.Count == 1 ? "Depoya taşı" : $"Depoya taşı ({loot.Count})") + (auto && haulers.Count > 0 ? " (en yakın köylüler)" : haulers.Count == 0 ? " (köylü yok)" : ""),
                    Enabled = haulers.Count > 0,
                    Run = () => AssignHaul(haulers, loot),
                });
                var carriers = new List<Unit>(menuUnits);
                menu.Add(new MenuItem
                {
                    Label = loot.Count == 1 ? "Ganimeti eline al" : $"Ganimeti eline al ({loot.Count})",
                    Enabled = hasUnits,
                    Run = () => AssignCarryLoot(carriers, loot),
                });
            }
            int collectable = group.FindAll(o => o is ResourceNode node && node.IsCollectable && !IsLoot(o)).Count;
            if (collectable > 0)
                menu.Add(new MenuItem { Label = collectable == 1 ? "Topla (envanter gerekir)" : $"Topla ({collectable}) (envanter gerekir)", Enabled = false });

            var movable = group.FindAll(o => o.MovableByCharacters);
            if (movable.Count > 0)
            {
                var anchor = movable.Contains(target) ? target : movable[0];
                bool piles = movable.TrueForAll(IsLoot);
                menu.Add(new MenuItem
                {
                    Label = piles ? (movable.Count == 1 ? "Seçilen yere taşı" : $"Seçilen yere taşı ({movable.Count})") + (hasUnits ? "" : " (köylü seç)")
                                  : movable.Count == 1 ? "Taşı" : $"Taşı ({movable.Count})",
                    Enabled = hasUnits,
                    Run = () => BeginPlacement(movable, anchor, PlacementMode.Carry),
                });
            }
            else if (!developer) menu.Add(new MenuItem { Label = "Köylüler bunu taşıyamaz", Enabled = false });

            AddDeveloperEntries(group, target);
            menu.Add(new MenuItem { Label = "Vazgeç" });
            BeginMenu(group.Count == 1 ? target.DisplayName : $"{group.Count} nesne", screen, target);
        }

        /// <summary>Piles of items that characters can take in their hands (wood, gold, coins, stones, bones...).</summary>
        static bool IsLoot(WorldObject o) =>
            o is ResourceNode node && node.IsCollectable && o.MovableByCharacters && !o.IsCarried;

        void AddDeveloperEntries(List<WorldObject> group, WorldObject target)
        {
            if (!GameModeManager.IsDeveloperMode) return;
            var all = new List<WorldObject>(group);
            menu.Add(new MenuItem { Label = all.Count == 1 ? "Yok et (Geliştirici)" : $"Yok et (Geliştirici) ({all.Count})", Run = () => DeveloperDestroy(all) });
            menu.Add(new MenuItem { Label = all.Count == 1 ? "Taşı (Geliştirici)" : $"Taşı (Geliştirici) ({all.Count})", Run = () => BeginPlacement(all, target, PlacementMode.Developer) });
        }

        // ------------------------------------------------------------------ world actions (Zaman, Harita ve Dünya)

        List<Unit> FreeVillagers() => menuUnits.FindAll(u => u.Villager != null && !u.Villager.IsCaptive && !u.Villager.IsBard);

        void AddWorldEntries(List<WorldObject> group)
        {
            var villagers = FreeVillagers();
            // A scroll on the ground: a villager picks it up
            var scroll = group.Find(o => o is KingOfNothing.Lore.ScrollObject) as KingOfNothing.Lore.ScrollObject;
            if (scroll != null)
            {
                menu.Add(new MenuItem
                {
                    Label = villagers.Count > 0 ? "Al (parşömen)" : "Al (köylü seç)",
                    Enabled = villagers.Count > 0,
                    Run = () => PickWorker(villagers, scroll.GroundPoint).Worker.Assign(new ReachJob(scroll.GroundPoint, "Parşömeni alıyor", v => scroll.PickUp(v))),
                });
            }
            // Any small pile: into the slots of the selected villagers (two slots, ten of a kind in each)
            var piles = group.FindAll(Pockets.CanTake);
            if (piles.Count > 0)
            {
                menu.Add(new MenuItem
                {
                    Label = villagers.Count == 0 ? "Envantere al (köylü seç)" : piles.Count == 1 ? "Envantere al" : $"Envantere al ({piles.Count})",
                    Enabled = villagers.Count > 0,
                    Run = () =>
                    {
                        var given = new HashSet<Unit>();
                        for (int i = 0; i < piles.Count; i++)
                        {
                            var u = PickWorker(villagers, piles[i].GroundPoint);
                            u.Worker.Assign(Pockets.TakeJob(piles[i]), !given.Add(u));
                        }
                    },
                });
            }
            // Night Lantern: only its essence is picked (Soil Feeder, never 06:00-12:00)
            var flower = group.Find(o => o is LanternFlower) as LanternFlower;
            if (flower != null)
            {
                string why = !flower.EssenceReady ? " (öz henüz büyümedi)" : !LanternFlower.CanPickNow ? " (sabah toplanmaz)" : villagers.Count == 0 ? " (köylü seç)" : "";
                menu.Add(new MenuItem
                {
                    Label = "Çiçek Topla" + why,
                    Enabled = why.Length == 0,
                    Run = () => PickWorker(villagers, flower.GroundPoint).Worker.Assign(new PickEssenceJob(flower)),
                });
            }
            // Fire: buckets from the well
            var burning = group.FindAll(o => FireSystem.IsOnFire(o));
            if (burning.Count > 0) AddPourEntry(burning, villagers);
        }

        void AddPourEntry(List<WorldObject> burning, List<Unit> villagers)
        {
            bool well = TwoLegJob.NearestWell(burning[0].GroundPoint) != null;
            menu.Add(new MenuItem
            {
                Label = !well ? "Söndür (kuyu gerekir)" : villagers.Count == 0 ? "Söndür (köylü seç)" : $"Söndür ({villagers.Count})",
                Enabled = well && villagers.Count > 0,
                Run = () =>
                {
                    for (int i = 0; i < villagers.Count; i++) villagers[i].Worker.Assign(new WaterJob(burning[i % burning.Count]));
                },
            });
        }

        void AddBuildingWorldEntries(Building b, List<Unit> workers)
        {
            var villagers = FreeVillagers();
            if (FireSystem.IsOnFire(b)) AddPourEntry(new List<WorldObject> { b }, villagers);
            if (!b.IsUsable) return;
            // Field: the crop is chosen per field; the steps can be ordered by hand
            var field = BuildingFeatures.Of<FieldPlot>(b);
            if (field != null)
            {
                foreach (var crop in new[] { CropKind.Grain, CropKind.Vegetable })
                {
                    var kind = crop;
                    bool current = field.Crop == crop;
                    menu.Add(new MenuItem
                    {
                        Label = (current ? "✓ " : "") + "Ekin: " + (crop == CropKind.Grain ? "Tahıl" : "Sebze"),
                        Enabled = !current && field.Stage != FieldStage.Growing && field.Stage != FieldStage.Ripe,
                        Run = () => field.SetCrop(kind),
                    });
                }
                var farmers = workers.FindAll(u => u.Villager != null && u.Villager.Stats.CanDo(StatType.Farming));
                bool any = farmers.Count > 0;
                if (field.NeedsTilling) menu.Add(new MenuItem { Label = any ? "Sür" : "Sür (çiftçi seç)", Enabled = any, Run = () => PickWorker(farmers, b.GroundPoint).Worker.Assign(new FieldWorkJob(b, FieldWorkJob.Mode.Till)) });
                if (field.CanPlantNow) menu.Add(new MenuItem { Label = any ? "Tohum ek" : "Tohum ek (çiftçi seç)", Enabled = any, Run = () => PickWorker(farmers, b.GroundPoint).Worker.Assign(new SowJob(b)) });
                if (field.Thirsty) menu.Add(new MenuItem { Label = villagers.Count > 0 ? "Sula" : "Sula (köylü seç)", Enabled = villagers.Count > 0, Run = () => PickWorker(villagers, b.GroundPoint).Worker.Assign(new WaterJob(b)) });
                if (field.IsRipe) menu.Add(new MenuItem { Label = any ? "Hasat et" : "Hasat et (çiftçi seç)", Enabled = any, Run = () => { foreach (var f in farmers) f.Worker.Assign(new FieldWorkJob(b, FieldWorkJob.Mode.Harvest)); } });
            }
            // Kışla (Archery.png): put on or take off a soldier's gear
            if (b.Type == BuildingType.ArmyHouse && villagers.Count > 0)
            {
                foreach (var role in new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer, VillagerRole.Villager })
                {
                    var r = role;
                    var who = villagers.FindAll(u => u.Villager.Role != r && u.Villager.Role != VillagerRole.Priest);
                    if (who.Count == 0) continue;
                    // only those who can use the weapon (its stat is not 0)
                    var weapon = VillagerRoles.WeaponStat(r);
                    if (weapon.HasValue) who.RemoveAll(u => !u.Villager.Stats.CanDo(weapon.Value));
                    if (who.Count == 0)
                    {
                        menu.Add(new MenuItem { Label = $"Kuşan: {VillagerRoles.Name(r)} ({StatInfo.Name(weapon.Value)} 0)", Enabled = false });
                        continue;
                    }
                    menu.Add(new MenuItem
                    {
                        Label = r == VillagerRole.Villager ? $"Teçhizatı çıkar ({who.Count})" : $"Kuşan: {VillagerRoles.Name(r)} ({who.Count})",
                        Run = () => { foreach (var u in who) u.Worker.Assign(new EquipJob(b, r)); },
                    });
                }
            }
        }

        // ------------------------------------------------------------------ building menu

        void OpenBuildingMenu(Building b, Vector2 screen)
        {
            var info = b.Info;
            bool hasUnits = menuUnits.Count > 0;
            // The state of its features first (a field's crop, the fuel of a hearth or a campfire...)
            var lines = new List<string>();
            foreach (var f in b.GetComponents<BuildingFeature>()) f.Describe(lines);
            if (b.IsAbandoned) lines.Insert(0, Building.AbandonedReason);
            foreach (var l in lines) menu.Add(new MenuItem { Label = l, Enabled = false });
            var workers = menuUnits.FindAll(IsWorker);
            var soldiers = menuUnits.FindAll(IsSoldier);

            // Templates in Default mode first need their materials, carried by villagers
            if (b.RequiresMaterials)
            {
                bool ready = b.MaterialsComplete;
                menu.Add(new MenuItem { Label = (ready ? "Malzeme hazır: " : "Malzeme: ") + b.MaterialsText(), Enabled = false });
                if (!ready)
                {
                    var suppliers = new List<Unit>(workers);
                    menu.Add(new MenuItem
                    {
                        Label = suppliers.Count == 0 && hasUnits ? "Malzeme taşı - yalnızca köylüler" : "Malzeme taşı",
                        Enabled = suppliers.Count > 0,
                        Run = () => AssignSupply(suppliers, b),
                    });
                    var carriers = menuUnits.FindAll(u => u.Carrier != null && u.Carrier.IsHolding &&
                                                          b.Missing(StockLootJob.StoredItemOf(u.Carrier.Held.Definition)) > 0);
                    if (carriers.Count > 0)
                        menu.Add(new MenuItem { Label = $"Taşınan ganimeti teslim et ({carriers.Count})", Run = () => AssignStock(carriers, b) });
                }
            }

            if (b.NeedsWork)
            {
                string verb = b.IsComplete ? "Onar" : "İnşa et";
                var builders = new List<Unit>(workers);
                string label = b.LooksDestroyed ? $"Onar (yıkık {b.Health}/{b.MaxHealth})"
                             : b.IsComplete ? $"Onar ({b.Health}/{b.MaxHealth})"
                             : b.IsTemplate ? "İnşa et (inşaata başla)"
                             : $"İnşa et ({b.Health}/{b.MaxHealth})";
                bool materialsReady = b.MaterialsComplete;
                if (!materialsReady) label = "İnşa et (malzemesini bekliyor)";
                menu.Add(new MenuItem
                {
                    Label = builders.Count == 0 && hasUnits && materialsReady ? label + " - yalnızca köylüler" : label,
                    Enabled = builders.Count > 0 && materialsReady,
                    Run = () => AssignBuild(builders, b, verb),
                });
            }
            // A template can be given up at once (first entry); a started site has to be torn down by the
            // characters (Destroy) and leaves part of its materials on the ground
            if (b.IsTemplate)
                menu.Insert(0, new MenuItem
                {
                    Label = b.AnySupplied ? "Taslaktan vazgeç (getirilen malzeme yere bırakılır)" : "Taslaktan vazgeç",
                    Run = () => b.CancelConstruction(),
                });
            bool site = !b.IsComplete && !b.IsTemplate;
            if (site)
            {
                var wreckers = workers.FindAll(u => u.Villager == null || u.Villager.Stats.CanDo(StatType.Building) || StatEffects.CanFight(u));
                wreckers.AddRange(soldiers.FindAll(AttackJob.CanAttack));
                int share = Mathf.RoundToInt(MapData.Instance != null ? MapData.Instance.Gameplay.constructionSalvageShare * 100f : 50f);
                menu.Add(new MenuItem
                {
                    Label = $"Yık (malzemenin %{share}'i ganimet olarak kalır)",
                    Enabled = wreckers.Count > 0 && b.CanBeHit,
                    Run = () => AssignAttack(wreckers, new List<ResourceNode> { b }),
                });
            }

            AddBuildingWorldEntries(b, workers);

            // Gold mine: villagers go inside and bring gold out; villagers and soldiers can attack it
            if (info != null && b.Type == BuildingType.GoldMine)
            {
                var miners = new List<Unit>();
                string reason = null;
                foreach (var u in workers)
                    if (b.Accepts(u, out reason)) miners.Add(u);
                string mineLabel = b.MineReserve >= 0 ? $"Kaz ({b.MineReserve} cevher kaldı)" : "Kaz";
                if (miners.Count == 0 && reason != null) mineLabel += $" ({reason})";
                else if (miners.Count == 0 && hasUnits) mineLabel += " - yalnızca köylüler";
                menu.Add(new MenuItem { Label = mineLabel, Enabled = miners.Count > 0, Run = () => AssignEnter(miners, b) });
            }

            // Ruin Digger (Mining 5): dig the ruin away (25% of its cost as loot)
            if (b.CanBeDug)
            {
                var diggers = workers.FindAll(u => u.Villager != null && u.Villager.Stats.Has(StatType.Mining, 5));
                if (diggers.Count > 0)
                    menu.Add(new MenuItem
                    {
                        Label = $"Enkazı hurdaya çevir (bedelin %{Mathf.RoundToInt(StatSettings.Current.scrapShare * 100f)}'i taş ve altın olarak)",
                        Run = () => { foreach (var u in diggers) u.Worker.Assign(new DigRuinsJob(b)); },
                    });
            }

            // Scarecrow: soldiers train on it
            if (info != null && b.Type == BuildingType.Scarecrow)
            {
                var trainees = soldiers.FindAll(AttackJob.CanAttack);
                menu.Add(new MenuItem
                {
                    Label = !b.IsUsable ? "Burada çalış (önce bitir)" : trainees.Count > 0 ? "Burada çalış" : "Burada çalış - yalnızca askerler",
                    Enabled = b.IsUsable && trainees.Count > 0,
                    Run = () => { foreach (var u in trainees) u.Worker.Assign(new AttackJob(new List<ICombatTarget> { b }, true)); },
                });
            }

            // Furnace: a baker works it (it only runs with a baker)
            if (info != null && info.IsFurnace)
            {
                var bakers = workers.FindAll(u => u.Villager == null || u.Villager.Stats.CanDo(StatType.Baking));
                menu.Add(new MenuItem
                {
                    Label = !b.IsUsable ? "Fırında çalış (kullanılamaz)" : bakers.Count > 0 ? "Fırında çalış" : hasUnits ? "Fırında çalış - yalnızca fırıncılar" : "Fırında çalış (bir fırıncı seç)",
                    Enabled = b.IsUsable && bakers.Count > 0,
                    Run = () => PickWorker(bakers, b.GroundPoint).Worker.Assign(new FurnaceJob(b)),
                });
            }

            if (info != null && b.Type == BuildingType.Tower)
            {
                var climber = menuUnits.Count > 0 ? menuUnits[0] : null;
                string reason = null;
                bool canClimb = climber != null && b.CanClimb(climber, out reason);
                menu.Add(new MenuItem
                {
                    Label = canClimb || climber == null ? "Kuleye çık" : $"Kuleye çık ({reason})",
                    Enabled = canClimb,
                    Run = () => climber.Worker.Assign(new EnterBuildingJob(b, true)),
                });
                if (b.Percher != null)
                    menu.Add(new MenuItem { Label = "Kuleden in", Run = () => b.ComeDown() });
            }
            else if (info != null && b.Capacity != 0 && b.Type != BuildingType.Bridge && b.Type != BuildingType.Furnace && b.Type != BuildingType.GoldMine)
            {
                var entering = new List<Unit>();
                string reason = null;
                foreach (var u in menuUnits)
                    if (b.Accepts(u, out reason)) entering.Add(u);
                string label = entering.Count > 1 ? $"Gir ({entering.Count})" : "Gir";
                if (entering.Count == 0 && hasUnits && reason != null) label = $"Gir ({reason})";
                menu.Add(new MenuItem
                {
                    Label = label,
                    Enabled = entering.Count > 0,
                    Run = () => AssignEnter(entering, b),
                });
            }

            if (info != null && (b.Capacity != 0 || b.Type == BuildingType.Tower) && b.Type != BuildingType.Bridge && b.Type != BuildingType.Furnace)
                menu.Add(new MenuItem { Label = $"Köylü listesi ({b.OccupantCount}{(b.Capacity > 0 ? "/" + b.Capacity : "")})", Run = () => Windows.ShowCharacters(b) });

            if (info != null && info.HasInventory)
            {
                menu.Add(new MenuItem { Label = "Envanter", Run = () => Windows.ShowInventory(b) });
                var holders = menuUnits.FindAll(u => u.Carrier != null && u.Carrier.IsHolding);
                string stockLabel = holders.Count > 1 ? $"Ganimeti depola ({holders.Count})" : "Ganimeti depola";
                if (!b.IsUsable) stockLabel += b.IsComplete ? " (yıkık)" : " (bitmedi)";
                else if (holders.Count == 0) stockLabel += " (ganimet taşıyan yok)";
                menu.Add(new MenuItem
                {
                    Label = stockLabel,
                    Enabled = b.IsUsable && holders.Count > 0,
                    Run = () => AssignStock(holders, b),
                });
                if (info.IsFurnace)
                {
                    var outputs = new List<SpawnableDefinition>();
                    var c = CharacterSettings.Current;
                    foreach (var r in info.Recipes)
                        foreach (var o in new[] { r.output, r.cooking ? c.masterMeat : null })
                            if (o != null && !outputs.Contains(o)) outputs.Add(o);
                    foreach (var output in outputs)
                    {
                        int count = b.Inventory.Count(output);
                        if (count <= 0 && output != info.furnaceOutput) continue;
                        var item = output;
                        menu.Add(new MenuItem
                        {
                            Label = $"{output.DisplayName} al ({count})",
                            Enabled = hasUnits && count > 0 && b.IsUsable,
                            Run = () => AssignWithdraw(new List<Unit>(menuUnits), b, item),
                        });
                    }
                }
            }

            // Soldiers attack buildings; villagers use the same attack on gold mines
            var attackers = soldiers.FindAll(AttackJob.CanAttack);
            // Villagers with a tool fight milestone (War Hammer, Forest Keeper, Pickaxe Blow, Knife Master) fight too
            attackers.AddRange(workers.FindAll(StatEffects.CanFight));
            // ... and on bridges (bridges can be torn down by everybody)
            bool bridge = info != null && b.Type == BuildingType.Bridge;
            if (info != null && (b.Type == BuildingType.GoldMine || bridge))
                foreach (var w in workers) if (!attackers.Contains(w)) attackers.Add(w);
            if (bridge && !site && b.CanBeHit)
            {
                var breakers = new List<Unit>(attackers);
                menu.Add(new MenuItem
                {
                    Label = breakers.Count > 0 ? "Yık (köprüyü kır)" : "Yık (köylü seç)",
                    Enabled = breakers.Count > 0,
                    Run = () => AssignAttack(breakers, new List<ResourceNode> { b }),
                });
            }
            else if (attackers.Count > 0 && b.CanBeHit && !site)
            {
                menu.Add(new MenuItem { Label = "Saldır", Run = () => AssignAttack(attackers, new List<ResourceNode> { b }) });
            }
            if (!hasUnits) menu.Add(new MenuItem { Label = "Emir vermek için köylü seç", Enabled = false });

            AddDeveloperEntries(new List<WorldObject> { b }, b);
            menu.Add(new MenuItem { Label = "Vazgeç" });
            BeginMenu($"{b.DisplayName}  {b.Health}/{b.MaxHealth} can", screen, b);
        }

        BuildingWindows Windows
        {
            get
            {
                var w = BuildingWindows.Instance;
                if (w == null) w = gameObject.AddComponent<BuildingWindows>();
                return w;
            }
        }

        // ------------------------------------------------------------------ unit menu

        /// <summary>Right click on a character: bio, routine, tower and loot actions. False if there is nothing to offer.</summary>
        public bool OpenUnitMenu(Unit unit, Vector2 screen, IReadOnlyList<Unit> selected = null)
        {
            if (unit == null) return false;
            menu.Clear();
            menuUnits.Clear();
            var villager = unit.Villager;
            if (villager != null)
            {
                menu.Add(new MenuItem { Label = "Kitabı aç", Run = () => CharacterWindows.Ensure().ShowBook(villager) });
                if (villager.Memory.manualHold || (villager.Brain != null && villager.Brain.Activity == Activity.PlayerOrder))
                    menu.Add(new MenuItem { Label = "Rutine dön", Run = () => { unit.Worker.ClearJobs(); villager.Brain?.ResumeRoutine(); } });
                if (selected != null)
                {
                    var others = new List<Unit>();
                    foreach (var u in selected) if (u != null && u != unit && !u.IsHidden) others.Add(u);
                    // Priests heal the character
                    var priests = others.FindAll(u => u.Villager != null && u.Villager.Role == VillagerRole.Priest && u.Villager.Stats.CanDo(StatType.Healing));
                    if (priests.Count > 0 && villager.Needs.Health.current < villager.Needs.Health.max)
                        menu.Add(new MenuItem { Label = "İyileştir (rahip)", Run = () => { foreach (var p in priests) p.Worker.Assign(new PriestHealJob(villager)); } });
                    // Developer mode: fights between characters, to try the combat stats
                    var fighters = others.FindAll(AttackJob.CanAttack);
                    if (GameModeManager.IsDeveloperMode && fighters.Count > 0)
                        menu.Add(new MenuItem
                        {
                            Label = "Saldır (Geliştirici)",
                            Run = () => { foreach (var f in fighters) f.Worker.Assign(new AttackJob(new List<ICombatTarget> { villager })); },
                        });
                }
            }
            if (unit.IsPerched && unit.Host is Building tower)
            {
                menu.Add(new MenuItem { Label = "Kuleden in", Run = () => tower.ComeDown() });
                menu.Add(new MenuItem { Label = "Sola dön", Run = () => unit.Face(Vector2.left) });
                menu.Add(new MenuItem { Label = "Sağa dön", Run = () => unit.Face(Vector2.right) });
            }
            if (unit.Carrier != null && unit.Carrier.IsHolding)
                menu.Add(new MenuItem { Label = $"Ganimeti bırak ({unit.Carrier.Held.DisplayName})", Run = () => unit.Carrier.DropHere() });
            if (menu.Count == 0) return false;
            menu.Add(new MenuItem { Label = "Vazgeç" });
            BeginMenu(unit.Villager != null ? unit.Villager.DisplayName : unit.name, screen);
            return true;
        }

        // ------------------------------------------------------------------ enemy menu

        /// <summary>Right click on a goblin, a goblin house or tower, or a special being: attack and the other orders.</summary>
        public void OpenEnemyMenu(ICombatTarget enemy, Vector2 screen, IReadOnlyList<Unit> units)
        {
            if (enemy == null) return;
            menu.Clear();
            menuUnits.Clear();
            foreach (var u in units) if (u != null && !u.IsHidden) menuUnits.Add(u);
            var fighters = menuUnits.FindAll(AttackJob.CanAttack);
            var soldiers = fighters.FindAll(IsSoldier);
            bool structure = enemy is KingOfNothing.Goblins.GoblinStructure;
            string verb = structure ? "Yık" : "Saldır";
            if (menuUnits.Count == 0)
                menu.Add(new MenuItem { Label = $"{verb} (savaşabilen köylü seç)", Enabled = false });
            else
            {
                var item = new MenuItem
                {
                    Label = fighters.Count > 0 ? $"{verb} ({fighters.Count})" : $"{verb} - seçilenlerden savaşabilen yok",
                    Enabled = fighters.Count > 0,
                    Run = () => AttackWith(fighters, enemy),
                };
                if (soldiers.Count > 0 && soldiers.Count < fighters.Count)
                {
                    item.Children.Add(new MenuItem { Label = $"{verb} (yalnızca askerler)", Run = () => AttackWith(soldiers, enemy) });
                    item.Children.Add(new MenuItem { Label = $"{verb} (hepsi)", Run = () => AttackWith(fighters, enemy) });
                }
                menu.Add(item);
            }
            // The card of a living goblin
            if (enemy is KingOfNothing.Goblins.Goblin goblin)
                menu.Add(new MenuItem { Label = "Goblin kartını aç", Run = () => GoblinCardWindow.Show(goblin) });
            if (menuUnits.Count > 0)
                menu.Add(new MenuItem
                {
                    Label = "Uzak dur (geri çekil)",
                    Run = () =>
                    {
                        foreach (var u in menuUnits)
                        {
                            if (!UnitWorker.Hears(u)) continue;
                            u.Worker?.ClearJobs();
                            u.ClearWorkAnimation();
                            u.MoveTo(RetreatPoint(u, enemy));
                            u.Villager?.Brain?.OnPlayerOrder(true);
                        }
                    },
                });
            menu.Add(new MenuItem { Label = "Vazgeç" });
            BeginMenu(enemy.DisplayName, screen, enemy as WorldObject);
        }

        /// <summary>Where a unit goes to get away from an enemy: home, unless the enemy stands on that side; then straight away from it.</summary>
        static Vector2 RetreatPoint(Unit u, ICombatTarget enemy)
        {
            Vector2 p = u.transform.position, home = Settlement.Center;
            if ((enemy as Object) == null) return home + Random.insideUnitCircle;
            Vector2 away = p - enemy.GroundPoint;
            if (away.sqrMagnitude < 0.01f) away = Vector2.down;
            if (Vector2.Dot(away, home - p) > 0f) return home + Random.insideUnitCircle;
            var map = MapData.Instance;
            for (int i = 0; i < 9; i++)
            {
                // straight away first, then more and more to the sides
                float angle = (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * 20f;
                Vector2 to = p + (Vector2)(Quaternion.Euler(0f, 0f, angle) * away.normalized) * 12f;
                var c = MapData.WorldToCell(to);
                if (map == null || (map.InBounds(c) && map.IsLand(c) && map.IsWalkable(c))) return to;
            }
            return home + Random.insideUnitCircle;
        }

        static void AttackWith(List<Unit> fighters, ICombatTarget enemy)
        {
            var targets = new List<ICombatTarget> { enemy };
            foreach (var u in fighters)
            {
                if (u == null) continue;
                if (!UnitWorker.Hears(u))
                {
                    u.Villager?.Say(KingOfNothing.Visuals.PH.SymQuestion, 1f, true);
                    continue;
                }
                u.Worker?.Assign(new AttackJob(targets));
            }
        }

        // ------------------------------------------------------------------ sheep menu

        /// <summary>Right click on a sheep: hunt, attack, mark for hunting, herd.</summary>
        public void OpenSheepMenu(Sheep sheep, Vector2 screen, IReadOnlyList<Unit> units)
        {
            if (sheep == null) return;
            menu.Clear();
            menuUnits.Clear();
            foreach (var u in units) if (u != null && !u.IsHidden) menuUnits.Add(u);
            var hunters = menuUnits.FindAll(u => IsWorker(u) && u.Villager != null && u.Villager.Stats.CanDo(StatType.Hunting));
            var fighters = menuUnits.FindAll(u => IsSoldier(u) && AttackJob.CanAttack(u));
            string why = menuUnits.Count > 0 && hunters.Count == 0 ? " - yalnızca avcılar (Avcılık 0)" : menuUnits.Count == 0 ? " (köylü seç)" : "";
            menu.Add(new MenuItem
            {
                Label = "Avla" + why,
                Enabled = hunters.Count > 0,
                Run = () => { foreach (var h in hunters) h.Worker.Assign(new AttackJob(new List<ICombatTarget> { sheep })); },
            });
            if (fighters.Count > 0)
                menu.Add(new MenuItem { Label = "Saldır", Run = () => { foreach (var f in fighters) f.Worker.Assign(new AttackJob(new List<ICombatTarget> { sheep })); } });
            menu.Add(new MenuItem
            {
                Label = sheep.MarkedForHunt ? "İşareti kaldır (avlanmasın)" : "Av için işaretle (avcılar kendileri gider)",
                Run = () => sheep.SetMarked(!sheep.MarkedForHunt),
            });
            var shepherds = hunters.FindAll(u => u.Villager.Stats.Has(StatType.Hunting, 10));
            if (shepherds.Count > 0)
                menu.Add(new MenuItem
                {
                    Label = "Şuraya sür... (yeri tıkla)",
                    Run = () =>
                    {
                        herdSheep = sheep;
                        herdShepherd = PickWorker(shepherds, sheep.transform.position);
                        herding = true;
                    },
                });
            else if (hunters.Count > 0)
                menu.Add(new MenuItem { Label = "Sür (Çoban gerekir, Avcılık 10)", Enabled = false });
            menu.Add(new MenuItem { Label = "Vazgeç" });
            BeginMenu(sheep.DisplayName, screen);
        }

        bool herding;
        Sheep herdSheep;
        Unit herdShepherd;

        // ------------------------------------------------------------------ designations

        /// <summary>Mark / unmark the objects for chopping, mining, harvesting (works without selected characters).</summary>
        void AddDesignationEntries(List<WorldObject> group)
        {
            var marked = new List<WorldObject>();
            var unmarked = new List<WorldObject>();
            DesignationType kind = DesignationType.None;
            foreach (var o in group)
            {
                var type = Designations.For(o);
                if (type == DesignationType.None) continue;
                if (kind == DesignationType.None) kind = type;
                if (Designations.IsMarked(o)) marked.Add(o);
                else unmarked.Add(o);
            }
            if (unmarked.Count > 0)
                menu.Add(new MenuItem
                {
                    Label = unmarked.Count == 1 ? $"{Tr.Capitalize(Designations.Verb(Designations.For(unmarked[0])))} için işaretle" : $"İş için işaretle ({unmarked.Count})",
                    Run = () => { foreach (var o in unmarked) Designations.Mark(o); },
                });
            if (marked.Count > 0)
                menu.Add(new MenuItem
                {
                    Label = marked.Count == 1 ? "İşareti kaldır" : $"İşareti kaldır ({marked.Count})",
                    Run = () => { foreach (var o in marked) Designations.Unmark(o); },
                });
        }

        static string VerbFor(ResourceNode node)
        {
            // a bush with its berries: they are picked (the bush stays)
            if (node is KingOfNothing.World.Nature.Gatherable g && g.HasFruit) return "Yemiş topla";
            var kind = node.Definition != null ? node.Definition.Kind : WorldObjectKind.Decoration;
            switch (kind)
            {
                case WorldObjectKind.Tree:
                case WorldObjectKind.Stump:
                    return "Kes";
                case WorldObjectKind.Stone:
                case WorldObjectKind.GoldStone:
                case WorldObjectKind.GoldMine:
                case WorldObjectKind.WaterRock:
                    return "Kaz";
                case WorldObjectKind.Bush:
                case WorldObjectKind.Grass:
                case WorldObjectKind.Mushroom:
                case WorldObjectKind.Pumpkin:
                    return "Topla";
                case WorldObjectKind.Bone:
                case WorldObjectKind.Skull:
                    return "Kır";
                default:
                    return "Saldır";
            }
        }

        void OnGUI()
        {
            if (herding)
            {
                var hint = new Rect(Screen.width * 0.5f - 200f, 50f, 400f, 26f);
                GUI.Box(hint, "Koyunun gideceği yeri tıkla (sağ tık / Esc: vazgeç)");
            }
            if (!menuOpen) return;
            var e = Event.current;
            if (e.type == EventType.MouseDown && !menuRect.Contains(e.mousePosition))
            {
                menuOpen = false;
                return;
            }
            // The expanded entry only changes between frames, so Layout and Repaint see the same menu
            if (e.type == EventType.Layout) expanded = nextExpanded;
            menuRect = GUILayout.Window(MenuWindowId, menuRect, DrawMenu, menuTitle, UiStyle.Window, GUILayout.MinWidth(200f));
            // opened near the right or the bottom edge: the whole menu stays on the screen
            menuRect.x = Mathf.Max(0f, Mathf.Min(menuRect.x, Screen.width - menuRect.width));
            menuRect.y = Mathf.Max(0f, Mathf.Min(menuRect.y, Screen.height - menuRect.height));
            ScreenUi.Block(menuRect);
        }

        void DrawMenu(int id)
        {
            var e = Event.current;
            bool repaint = e.type == EventType.Repaint;
            int hovered = -1;
            MenuItem clicked = null;
            for (int i = 0; i < menu.Count; i++)
            {
                var item = menu[i];
                GUI.enabled = item.Enabled;
                if (GUILayout.Button(item.Label)) clicked = item;
                // The entry stays open while the mouse is over it or over its sub-options, and closes otherwise
                var area = repaint ? GUILayoutUtility.GetLastRect() : Rect.zero;
                if (i == expanded)
                {
                    foreach (var child in item.Children)
                    {
                        GUI.enabled = child.Enabled;
                        using (new GUILayout.HorizontalScope())
                        {
                            GUILayout.Space(16f);
                            if (GUILayout.Button(child.Label)) clicked = child;
                        }
                        if (repaint)
                        {
                            var childRect = GUILayoutUtility.GetLastRect();
                            area = Rect.MinMaxRect(Mathf.Min(area.xMin, childRect.xMin), Mathf.Min(area.yMin, childRect.yMin),
                                                   Mathf.Max(area.xMax, childRect.xMax), Mathf.Max(area.yMax, childRect.yMax));
                        }
                    }
                }
                if (repaint && item.Children.Count > 0 && area.Contains(e.mousePosition)) hovered = i;
            }
            GUI.enabled = true;
            if (repaint) nextExpanded = hovered;
            if (clicked != null) Run(clicked);
        }

        void Run(MenuItem item)
        {
            menuOpen = false;
            item.Run?.Invoke();
        }

        // ------------------------------------------------------------------ orders

        void AssignAttack(List<Unit> units, List<ResourceNode> targets)
        {
            units.RemoveAll(u => u == null);
            targets.RemoveAll(t => t == null || !t.CanBeHit);
            if (units.Count == 0 || targets.Count == 0) return;
            foreach (var u in units) u.Worker.Assign(new AttackJob(new List<ResourceNode>(targets)));
            if (logActions) Debug.Log($"[Orders] {units.Count} character(s): attack {targets.Count} object(s)");
        }

        void AssignBuild(List<Unit> units, Building b, string verb)
        {
            units.RemoveAll(u => u == null);
            foreach (var u in units) u.Worker.Assign(new BuildJob(b));
            if (logActions) Debug.Log($"[Orders] {units.Count} villager(s): {verb} {b.DisplayName}");
        }

        void AssignSupply(List<Unit> units, Building b)
        {
            foreach (var u in units) if (u != null) u.Worker.Assign(new SupplyJob(b));
            if (logActions) Debug.Log($"[Orders] {units.Count} villager(s): supply {b.Definition?.DisplayName} ({b.MaterialsText()})");
        }

        void AssignEnter(List<Unit> units, Building b)
        {
            foreach (var u in units) if (u != null) u.Worker.Assign(new EnterBuildingJob(b, false));
        }

        void AssignStock(List<Unit> units, Building b)
        {
            foreach (var u in units) if (u != null) u.Worker.Assign(new StockLootJob(b));
        }

        void AssignWithdraw(List<Unit> units, Building b, SpawnableDefinition item)
        {
            units.RemoveAll(u => u == null);
            if (units.Count == 0) return;
            PickWorker(units, b.GroundPoint).Worker.Assign(new WithdrawJob(b, item));
        }

        /// <summary>Every pile goes to the nearest free character (one pile per character).</summary>
        /// <summary>The nearest villagers who can carry (not soldiers on duty, not captives), for orders given with nobody selected.</summary>
        static List<Unit> NearestFreeVillagers(Vector2 from, int count)
        {
            var list = new List<Unit>();
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || v.IsCaptive || v.IsBard || v.IsSoldier) continue;
                var u = v.GetComponent<Unit>();
                if (u != null && !u.IsHidden) list.Add(u);
            }
            list.Sort((a, b) => (((Vector2)a.transform.position) - from).sqrMagnitude.CompareTo((((Vector2)b.transform.position) - from).sqrMagnitude));
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            return list;
        }

        /// <summary>Every pile to the nearest store with room: shared out among the haulers, each one's piles queued.</summary>
        static void AssignHaul(List<Unit> units, List<WorldObject> piles)
        {
            units.RemoveAll(u => u == null);
            piles.RemoveAll(p => p == null || p.IsCarried);
            if (units.Count == 0) return;
            var started = new HashSet<Unit>();
            var rest = new List<WorldObject>(piles);
            int turn = 0;
            while (rest.Count > 0)
            {
                var u = units[turn++ % units.Count];
                // the pile nearest to where this hauler will be
                int best = 0;
                float bestDistance = float.MaxValue;
                for (int i = 0; i < rest.Count; i++)
                {
                    float d = Vector2.Distance(u.transform.position, rest[i].GroundPoint);
                    if (d < bestDistance) { bestDistance = d; best = i; }
                }
                u.Worker.Assign(new HaulJob(rest[best]), !started.Add(u));
                rest.RemoveAt(best);
            }
        }

        void AssignCarryLoot(List<Unit> units, List<WorldObject> piles)
        {
            units.RemoveAll(u => u == null);
            piles.RemoveAll(p => p == null || p.IsCarried);
            var free = new List<Unit>(units);
            foreach (var pile in piles)
            {
                if (free.Count == 0) break;
                Unit best = null;
                float bestDistance = float.MaxValue;
                foreach (var u in free)
                {
                    float d = Vector2.Distance(u.transform.position, pile.GroundPoint);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = u;
                    }
                }
                free.Remove(best);
                best.Worker.Assign(new CarryLootJob(pile));
            }
        }

        /// <summary>Individually: each character works on its own object (the nearest free one). Together: everybody on the same one.</summary>
        void AssignWork(List<Unit> units, List<ResourceNode> targets, string verb, bool together)
        {
            units.RemoveAll(u => u == null);
            targets.RemoveAll(t => t == null || !t.CanBeHit);
            if (units.Count == 0 || targets.Count == 0) return;
            var group = new WorkGroup(targets, together);
            foreach (var u in units)
            {
                u.Worker.ClearJobs();
                u.Worker.Assign(new GroupHitJob(group, verb), true);
            }
            if (logActions) Debug.Log($"[Orders] {units.Count} character(s): {verb} {targets.Count} object(s) {(together ? "together" : "individually")}");
        }

        void BeginPlacement(List<WorldObject> objects, WorldObject anchor, PlacementMode mode)
        {
            objects.RemoveAll(o => o == null);
            if (objects.Count == 0) return;
            placement = mode;
            preview.Begin(objects, anchor);
        }

        void ConfirmCarry()
        {
            var units = new List<Unit>(menuUnits);
            units.RemoveAll(u => u == null);
            if (units.Count == 0)
            {
                EndPlacement();
                return;
            }
            foreach (var u in units) u.Worker.ClearJobs();
            var objects = new List<WorldObject>(preview.Objects);
            var targets = new List<Vector2Int>(preview.Targets);
            EndPlacement();
            // Every object goes to the character with the fewest jobs; the nearest one on a tie
            for (int i = 0; i < objects.Count; i++)
            {
                var o = objects[i];
                if (o == null || o.IsCarried) continue;
                PickWorker(units, o.GroundPoint).Worker.Assign(new CarryObjectJob(o, targets[i]), true);
            }
            ObjectSelection.Clear();
        }

        void ConfirmDeveloperMove()
        {
            var objects = new List<WorldObject>(preview.Objects);
            var targets = new List<Vector2Int>(preview.Targets);
            EndPlacement();
            var history = History;
            history?.BeginAction(objects.Count == 1 && objects[0] != null ? $"Taşı: {objects[0].DisplayName}" : $"{objects.Count} nesneyi taşı");
            for (int i = 0; i < objects.Count; i++)
                if (objects[i] != null && !objects[i].IsCarried) objects[i].MoveTo(targets[i]);
            history?.EndAction();
            ObjectSelection.Clear();
            if (logActions) Debug.Log($"[Dev] Moved {objects.Count} objects");
        }

        void DeveloperDestroy(List<WorldObject> objects)
        {
            objects.RemoveAll(o => o == null);
            if (objects.Count == 0) return;
            foreach (var o in objects) ObjectSelection.Remove(o);
            var history = History;
            history?.BeginAction(objects.Count == 1 ? $"Yok et: {objects[0].DisplayName}" : $"{objects.Count} nesneyi yok et");
            foreach (var o in objects) if (o != null && !o.IsCarried) o.Remove();
            history?.EndAction();
            if (logActions) Debug.Log($"[Dev] Destroyed {objects.Count} objects");
        }

        MapChangeHistory History => generator != null ? generator.History : null;

        static Unit PickWorker(List<Unit> units, Vector2 near)
        {
            Unit best = units[0];
            float bestScore = float.MaxValue;
            foreach (var u in units)
            {
                float score = u.Worker.QueuedCount * 1000f + Vector2.Distance(u.transform.position, near);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }
    }
}
