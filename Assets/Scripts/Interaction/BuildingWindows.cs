using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// Windows of a building, opened from its right click menu:
    ///  - Who is inside (or on top of a tower) and what can be done with them: Çık (leave), the book, the school's
    ///    trainings (Okul = Barracks.png), putting on / taking off a soldier's gear in the Kışla (Archery.png: 8 seconds
    ///    inside), the church (Monastery.png: +3 HP an hour while resting; Rahip Ol; a priest with Miracle calls back a
    ///    villager who died in the last 3 days, once a week).
    ///  - Inventory: the stored items with the days their food stays fresh; selected villagers carry items out.
    ///  - The state of the building's features (hearth fuel, a field's crop, a campfire's wood...).
    /// </summary>
    public class BuildingWindows : MonoBehaviour
    {
        const int CharactersWindowId = 0x434841;
        const int InventoryWindowId = 0x494E56;

        Building charactersOf;
        Building inventoryOf;
        Rect charactersRect = new Rect(340f, 90f, 480f, 10f);
        Rect inventoryRect = new Rect(720f, 120f, 360f, 10f);
        Vector2 charactersScroll, inventoryScroll;
        string message;
        float messageUntil;
        Villager priestPending;

        public static BuildingWindows Instance { get; private set; }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ShowCharacters(Building building)
        {
            charactersOf = building;
            charactersRect.height = 10f;
            priestPending = null;
        }

        public void ShowInventory(Building building)
        {
            inventoryOf = building;
            inventoryRect.height = 10f;
        }

        void Say(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 4f;
        }

        static GameplaySettings Settings => MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;

        void OnGUI()
        {
            if (charactersOf != null)
            {
                charactersRect = GUILayout.Window(CharactersWindowId, charactersRect, DrawCharacters,
                    $"{charactersOf.DisplayName} · içindekiler ({CountText(charactersOf)})", UiStyle.Window, GUILayout.Width(480f));
                ScreenUi.Block(charactersRect);
            }
            if (inventoryOf != null)
            {
                inventoryRect = GUILayout.Window(InventoryWindowId, inventoryRect, DrawInventory,
                    $"{inventoryOf.DisplayName} · envanter", UiStyle.Window, GUILayout.Width(360f));
                ScreenUi.Block(inventoryRect);
            }
        }

        static string CountText(Building b) => b.Capacity < 0 ? $"{b.OccupantCount}" : $"{b.OccupantCount}/{b.Capacity}";

        static void DescribeFeatures(Building b)
        {
            var lines = new List<string>();
            foreach (var f in b.GetComponents<KingOfNothing.World.Buildings.BuildingFeature>()) f.Describe(lines);
            foreach (var l in lines) GUILayout.Label(l);
        }

        // ------------------------------------------------------------------ who is inside

        void DrawCharacters(int id)
        {
            var b = charactersOf;
            if (b == null) return;
            var info = b.Info;
            DescribeFeatures(b);
            if (b.Type == BuildingType.GoldMine)
                GUILayout.Label(b.MineReserve >= 0 ? $"Madende kalan cevher: {b.MineReserve}" : "Madende kalan cevher: tükenmez");
            if (b.Type == BuildingType.Church) GUILayout.Label("Kilisede dinlenen her saat +3 can kazanır.");
            if (b.Type == BuildingType.ArmyHouse) GUILayout.Label("Kışla: içeride sekiz saniyede asker teçhizatı kuşanılır ya da çıkarılır.");
            var list = new List<Unit>(b.Occupants);
            if (b.Percher != null) list.Insert(0, b.Percher);
            if (TrainingService.IsSchool(b)) GUILayout.Label("Bir statı eğitmek için Eğitim'e bas (köylü içeride olmalı).");
            float rowHeight = b.Type == BuildingType.Church ? 110f : b.Type == BuildingType.ArmyHouse ? 96f : 70f;
            charactersScroll = GUILayout.BeginScrollView(charactersScroll, GUILayout.Height(Mathf.Clamp(list.Count * rowHeight + 10f, 90f, 470f)));
            if (list.Count == 0) GUILayout.Label(b.Type == BuildingType.Tower ? "Kulede kimse yok." : "İçeride kimse yok.");
            foreach (var unit in list)
            {
                if (unit == null) continue;
                var villager = unit.Villager;
                var role = villager != null ? villager.Role : VillagerRole.Villager;
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"{(villager != null ? villager.DisplayName : unit.name)} · {VillagerRoles.Name(role)}" + HealthText(villager));
                if (b.Type == BuildingType.Tower) DrawTowerRow(b, unit);
                else
                {
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Çık"))
                        {
                            b.Release(unit);
                            villager?.Brain?.ResumeRoutine();
                        }
                        if (villager != null && GUILayout.Button("Kitap")) CharacterWindows.Ensure().ShowBook(villager);
                        if (villager != null && TrainingService.IsSchool(b) && (b.Type != BuildingType.Church || role == VillagerRole.Priest))
                        {
                            var t = villager.Training;
                            string label = t.active && t.buildingUid == b.Uid ? $"{StatInfo.Name(t.stat)} eğitimi..." : "Eğitim...";
                            if (GUILayout.Button(label)) CharacterWindows.Ensure().ShowTraining(villager, b);
                        }
                    }
                    if (b.Type == BuildingType.ArmyHouse && villager != null && role != VillagerRole.Priest && role != VillagerRole.Bard) DrawGear(b, unit, villager, role);
                    if (b.Type == BuildingType.Church && villager != null) DrawChurchRow(b, villager, role);
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(message) && Time.unscaledTime < messageUntil) GUILayout.Label(message);
            if (GUILayout.Button("Kapat")) charactersOf = null;
            GUI.DragWindow();
        }

        static string HealthText(Villager villager)
        {
            if (villager == null) return "";
            var h = villager.Needs.Health;
            return $"  (can {Mathf.RoundToInt(h.current)}/{Mathf.RoundToInt(h.max)})";
        }

        void DrawTowerRow(Building b, Unit unit)
        {
            if (Building.IsUsefulArcher(unit))
                GUILayout.Label($"Menzil x{b.RangeMultiplierFor(unit):0.#}, Okçuluk +{b.ArcheryBonus} (en çok +{b.Info.archeryBonusMax}), kule +{b.Info.mannedHealthBonus} can");
            else GUILayout.Label("Kuleyi yalnızca okçular savunur.");
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("İn")) b.Release(unit);
                if (GUILayout.Button("Sola dön")) unit.Face(Vector2.left);
                if (GUILayout.Button("Sağa dön")) unit.Face(Vector2.right);
            }
        }

        /// <summary>Kışla: the gear of a class (its weapon stat must not be 0); 8 seconds inside.</summary>
        void DrawGear(Building b, Unit unit, Villager villager, VillagerRole role)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Label("Teçhizat:", GUILayout.Width(62f));
                foreach (var r in new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer, VillagerRole.Villager })
                {
                    var weapon = StatRoller.WeaponStat(r);
                    bool possible = !weapon.HasValue || villager.Stats.CanDo(weapon.Value);
                    GUI.enabled = role != r && possible && !villager.IsEquipping;
                    string text = r == VillagerRole.Villager ? "Çıkar" : VillagerRoles.Name(r);
                    if (GUILayout.Button(new GUIContent(text, possible ? null : $"{StatInfo.Name(weapon.Value)} 0: bu silahı kullanamaz")))
                    {
                        var chosen = r;
                        b.Release(unit);
                        unit.Worker.Assign(new EquipJob(b, chosen));
                        Say($"{villager.DisplayName} {(chosen == VillagerRole.Villager ? "teçhizatını çıkarıyor" : "kuşanıyor")}.");
                    }
                }
                GUI.enabled = true;
            }
        }

        void DrawChurchRow(Building b, Villager villager, VillagerRole role)
        {
            var info = b.Info;
            if (info != null && info.unlocksPriest && role != VillagerRole.Priest && role != VillagerRole.Bard)
            {
                if (priestPending != villager)
                {
                    if (GUILayout.Button(new GUIContent("Rahip Ol", "Rahip yalnızca iyileştirir: bütün iş ve silah statları kalıcı olarak 0 olur.")))
                        priestPending = villager;
                }
                else
                {
                    GUILayout.Label("Bütün iş ve silah statları sıfırlanır; geri dönüşü yok.");
                    using (new GUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Evet, rahip olsun"))
                        {
                            villager.SetRole(VillagerRole.Priest);
                            priestPending = null;
                            Say($"{villager.DisplayName} artık rahip.");
                        }
                        if (GUILayout.Button("Vazgeç")) priestPending = null;
                    }
                }
            }
            // Miracle (Healing 20): once a week, in the church, a villager who died in the last days comes back
            if (role == VillagerRole.Priest && villager.Stats.Has(StatType.Healing, 20))
            {
                var s = StatSettings.Current;
                bool ready = GameCalendar.Day - villager.Memory.miracleDay >= 7;
                var graves = Graveyard.Recent(s.miracleDays);
                if (!ready) GUILayout.Label("Mucize: bu hafta kullanıldı.");
                else if (graves.Count == 0) GUILayout.Label($"Mucize: son {s.miracleDays} günde ölen yok.");
                else
                    foreach (var g in graves)
                        if (GUILayout.Button($"Mucize: {g.name} geri çağır")) Miracle(b, villager, g);
            }
        }

        void Miracle(Building church, Villager priest, Graveyard.Grave g)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null || g == null) return;
            var save = JsonUtility.FromJson<CharacterSave.VillagerSave>(g.json);
            if (save == null) return;
            var door = church.DoorPoint;
            save.x = door.x;
            save.y = door.y - 0.5f;
            save.hostUid = 0;
            save.perched = false;
            var v = CharacterSave.Instantiate(spawner, save, false);
            if (v == null) return;
            Graveyard.Remove(g);
            priest.Memory.miracleDay = GameCalendar.Day;
            priest.SetMoodShare(priest.MoodShare * (1f - StatSettings.Current.miracleMoodCost));
            v.AddJournal(JournalLines.Revived);
            KingOfNothing.Visuals.Effects.Play(KingOfNothing.Visuals.FxKind.Heal, v.GroundPoint + new Vector2(0f, 0.5f), 1.2f);
            Say($"{v.DisplayName} karanlıktan geri döndü.");
        }

        // ------------------------------------------------------------------ inventory

        void DrawInventory(int id)
        {
            var b = inventoryOf;
            if (b == null) return;
            var info = b.Info;
            var inventory = b.Inventory;
            if (!b.IsUsable) GUILayout.Label(b.IsComplete ? "Yıkık: envanteri kullanmak için onarılmalı." : "Yalnızca bitmiş binalar eşya saklar.");
            GUILayout.Label($"Yuva: {inventory.UsedSlots}/{inventory.SlotCount}, her eşyadan en çok {inventory.SlotCapacity}");
            DescribeFeatures(b);
            if (info != null && info.privateStorage)
            {
                GUILayout.Label("Eğitim deposu: buradaki eğitimler bedelini bu depodan alır (krallığın deposuna sayılmaz).");
                foreach (var r in b.Requests)
                    if (r != null && r.item != null) GUILayout.Label($"Taşıyıcılardan istenen: {r.item.DisplayName} {r.count}");
                if (b.Requests.Count > 0 && GUILayout.Button("İstekleri iptal et")) b.ClearRequests();
            }
            if (info != null && info.IsFurnace)
            {
                foreach (var r in info.Recipes)
                {
                    var parts = new List<string>();
                    foreach (var i in r.inputs) if (i != null && i.item != null) parts.Add($"{i.amount} {i.item.DisplayName}");
                    GUILayout.Label($"{r.name}: {string.Join(" + ", parts)} → {r.outputAmount} {Name(r.output)}");
                }
                GUILayout.Label(b.FurnaceWorking ? $"Bir fırıncı çalışıyor: {b.CurrentRecipe?.name} %{Mathf.RoundToInt(b.FurnaceCycleProgress * 100f)}"
                                                 : "Boşta: yalnızca bir fırıncıyla çalışır (Fırında çalış ya da Fırıncılık işi).");
            }

            var selection = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
            bool hasUnits = selection != null && selection.Count > 0;
            inventoryScroll = GUILayout.BeginScrollView(inventoryScroll, GUILayout.MaxHeight(320f));
            if (inventory.UsedSlots == 0) GUILayout.Label("Boş.");
            foreach (var slot in new List<InventorySlot>(inventory.Slots))
            {
                if (slot == null || slot.item == null) continue;
                using (new GUILayout.HorizontalScope())
                {
                    BuildMenuController.DrawItem(GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f)), slot.item);
                    float days = slot.SoonestDays;
                    string fresh = days < 0f ? "" : days <= 0f ? " · bozuk" : $" · {days:0.#} gün taze";
                    GUILayout.Label($"{slot.item.DisplayName}: {slot.count}/{inventory.SlotCapacity}{fresh}");
                    GUI.enabled = hasUnits && b.IsUsable;
                    if (GUILayout.Button(new GUIContent("Çıkar", "Seçili bir köylü ganimet olarak dışarı taşır"), GUILayout.Width(64f)))
                        TakeOut(b, slot.item, selection);
                    GUI.enabled = true;
                }
            }
            GUILayout.EndScrollView();
            if (!hasUnits && inventory.UsedSlots > 0) GUILayout.Label("Eşya çıkarmak için bir köylü seç.");
            if (GUILayout.Button("Kapat")) inventoryOf = null;
            GUI.DragWindow();
        }

        static string Name(SpawnableDefinition item) => item != null ? item.DisplayName : "?";

        static void TakeOut(Building b, SpawnableDefinition item, IReadOnlyList<Unit> selection)
        {
            Unit best = null;
            float bestDistance = float.MaxValue;
            foreach (var u in selection)
            {
                if (u == null || u.IsHidden) continue;
                float d = Vector2.Distance(u.transform.position, b.GroundPoint);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = u;
                }
            }
            best?.Worker.Assign(new WithdrawJob(b, item));
        }
    }
}
