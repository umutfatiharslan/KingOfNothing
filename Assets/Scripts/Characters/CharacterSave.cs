using System;
using System.Collections.Generic;
using System.IO;
using KingOfNothing.Animals;
using KingOfNothing.Units;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Persistence;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// The game save next to the edited map file (&lt;map&gt;_characters.json): the clock, every villager (stats with their
    /// rolled values, mood, health, satiety, inventory, titles, aptitudes, plan, priorities, journal,
    /// counters), the sheep, the designations and named sections written by the other systems (
    /// fog of war, goblins, scrolls, economy, world features...). Saved every 30 seconds and when the game closes;
    /// saved dice values are never rolled again.
    /// </summary>
    public static class CharacterSave
    {
        const int Version = 2;
        const float AutosaveSeconds = 30f;

        [Serializable]
        public class VillagerSave
        {
            public string id;
            public string name;
            public int age;
            public int role;
            public int origin;
            public float x, y;
            public int hostUid;
            public bool perched;
            public VillagerIdentity identity;
            public List<StatProgress> stats = new List<StatProgress>();
            public List<StatType> aptitudes = new List<StatType>();
            public float health, satiety;
            public MoodState mood;
            public List<InventoryItem> inventory = new List<InventoryItem>();
            public TitleState titles;
            public bool wound;
            public int woundHealth;
            public int[] schedule;
            public List<WorkPriority> priorities = new List<WorkPriority>();
            public List<JournalEntry> journal = new List<JournalEntry>();
            public VillagerMemory memory;
            public TrainingAssignment training;
            public string extra;
        }

        [Serializable]
        public class SheepSave
        {
            public string id;
            public float x, y, homeX, homeY, health, maxHealth;
            public int herd;
            public bool marked;
            public int color;
            public string extra;
        }

        /// <summary>A part of the save owned by another system (key + JSON).</summary>
        [Serializable]
        public class Section
        {
            public string key;
            public string json;
        }

        [Serializable]
        public class Data
        {
            public int version = Version;
            public int day = 1;
            public float secondsIntoDay;
            public List<VillagerSave> villagers = new List<VillagerSave>();
            public List<SheepSave> sheep = new List<SheepSave>();
            public List<int> designations = new List<int>();
            public List<Section> sections = new List<Section>();

            public string Get(string key)
            {
                foreach (var s in sections) if (s != null && s.key == key) return s.json;
                return null;
            }

            public void Set(string key, string json)
            {
                sections.RemoveAll(s => s == null || s.key == key);
                if (!string.IsNullOrEmpty(json)) sections.Add(new Section { key = key, json = json });
            }
        }

        /// <summary>Other systems write their sections here.</summary>
        public static event Action<Data> Saving;
        /// <summary>Other systems read their sections (after the villagers and sheep are back).</summary>
        public static event Action<Data> Loaded;
        /// <summary>A brand new game started (no save): systems reset and generate their parts.</summary>
        public static event Action NewGameStarted;
        /// <summary>Villager JSON extras (Ozan's Breath...): written / read by the owners.</summary>
        public static event Action<Villager, VillagerSave> CapturingVillager;
        public static event Action<Villager, VillagerSave> RestoringVillager;

        static StartingPartySpawner owner;
        static float nextSave;
        static bool active;

        static string PathFor(MapGenerator generator) =>
            Path.Combine(EditedMapFile.Folder, (generator != null ? generator.EditedMapFileName : "map") + "_characters.json");

        public static string FilePath => owner != null ? PathFor(owner.Generator) : null;
        public static bool IsActive => active;

        static bool Saves(StartingPartySpawner spawner) =>
            spawner != null && spawner.Generator != null && spawner.Generator.ShowsOriginalMap && spawner.Generator.History != null;

        /// <summary>
        /// A save that cannot be played on (an older version of the rules, nobody left alive): a new game follows. The
        /// systems take from it what they have to clear away (the ruins and camps of that world still stand on the map).
        /// </summary>
        public static event Action<Data> Discarded;

        public static bool TryLoad(StartingPartySpawner spawner)
        {
            owner = spawner;
            active = Saves(spawner);
            EnsureRunner(spawner);
            if (!active) return false;
            string path = PathFor(spawner.Generator);
            if (!File.Exists(path)) return false;
            Data data;
            try { data = JsonUtility.FromJson<Data>(File.ReadAllText(path)); }
            catch (Exception e)
            {
                Debug.LogError($"[CharacterSave] Could not read {path}: {e.Message}");
                return false;
            }
            if (data == null) return false;
            if (data.villagers == null || data.villagers.Count == 0)
            {
                Discarded?.Invoke(data);
                return false;
            }
            if (data.version < Version)
            {
                Discarded?.Invoke(data);
                Debug.LogWarning($"[CharacterSave] {path} is from an older version of the rules; a new game starts.");
                return false;
            }
            Apply(spawner, data);
            Debug.Log($"[CharacterSave] {data.villagers.Count} characters and {data.sheep.Count} sheep loaded (day {data.day}).");
            return true;
        }

        static void Apply(StartingPartySpawner spawner, Data data)
        {
            GameClock.Ensure().SetTime(data.day, data.secondsIntoDay);
            foreach (var s in data.villagers) Instantiate(spawner, s, true);
            var herds = SheepHerds.Ensure();
            herds.Clear();
            foreach (var s in data.sheep) herds.Restore(s);
            Designations.Load(data.designations);
            Loaded?.Invoke(data);
        }

        /// <summary>Creates a villager from saved data (loading, Miracle, candidates).</summary>
        public static Villager Instantiate(StartingPartySpawner spawner, VillagerSave s, bool placeInHost)
        {
            if (spawner == null || s == null) return null;
            var map = MapData.Instance;
            var v = spawner.CreateVillager(new Vector2(s.x, s.y));
            if (v == null) return null;
            v.Stats.Load(s.stats);
            v.LoadFrom(s.id, s.name, s.age, (VillagerRole)s.role, (VillagerOrigin)s.origin);
            v.LoadParts(s.identity, s.mood, s.inventory, s.titles, s.aptitudes, s.wound, s.woundHealth);
            v.LoadMemory(s.memory);
            v.LoadTraining(s.training);
            v.SetSchedule(s.schedule);
            v.LoadPriorities(s.priorities);
            v.LoadJournal(s.journal);
            var needs = v.Needs;
            needs.Health.max = v.MaxHealth;
            needs.Health.current = Mathf.Clamp(s.health, 1f, needs.Health.max);
            needs.Satiety.current = Mathf.Clamp(s.satiety, 0f, needs.Satiety.max);
            RestoringVillager?.Invoke(v, s);
            if (placeInHost && s.hostUid > 0 && map != null && map.FindObject(s.hostUid) is Building b)
            {
                var unit = v.Movement;
                if (s.perched) b.Climb(unit);
                else b.Enter(unit);
            }
            return v;
        }

        /// <summary>Everything about one villager as save data.</summary>
        public static VillagerSave Capture(Villager v)
        {
            var unit = v.Movement;
            var host = unit != null ? unit.Host as Building : null;
            var s = new VillagerSave
            {
                id = v.Id,
                name = v.DisplayName,
                age = v.Identity.age,
                role = (int)v.Role,
                origin = (int)v.Origin,
                x = v.transform.position.x,
                y = v.transform.position.y,
                hostUid = host != null ? host.Uid : 0,
                perched = unit != null && unit.IsPerched,
                identity = v.Identity,
                stats = v.Stats.Snapshot(),
                aptitudes = new List<StatType>(v.Aptitudes),
                health = v.Needs.Health.current,
                satiety = v.Needs.Satiety.current,
                mood = v.Mood,
                titles = v.Titles,
                wound = v.HasWound,
                woundHealth = v.WoundHealth,
                schedule = v.ScheduleCopy(),
                priorities = v.PrioritiesCopy(),
                journal = new List<JournalEntry>(v.Journal),
                memory = v.Memory,
                training = v.Training,
            };
            foreach (var item in v.Inventory) if (item != null) s.inventory.Add(item.Clone());
            if (host != null && unit != null && !unit.IsPerched)
            {
                // Standing at the door when the building is gone next time
                var door = host.DoorPoint;
                s.x = door.x;
                s.y = door.y;
            }
            CapturingVillager?.Invoke(v, s);
            return s;
        }

        public static void Save()
        {
            if (!active || owner == null || !Saves(owner)) return;
            var data = new Data();
            var clock = GameClock.Instance;
            if (clock != null)
            {
                data.day = clock.Day;
                data.secondsIntoDay = clock.ElapsedInDay;
            }
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead) data.villagers.Add(Capture(v));
            foreach (var sheep in Sheep.All)
                if (sheep != null && sheep.IsAlive && sheep.SavedWithHerds) data.sheep.Add(sheep.Capture());
            data.designations = Designations.SavedUids();
            try { Saving?.Invoke(data); }
            catch (Exception e) { Debug.LogError("[CharacterSave] A system failed to save its part: " + e); }
            string path = PathFor(owner.Generator);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[CharacterSave] Could not write {path}: {e.Message}");
            }
        }

        /// <summary>Deletes the save and starts the new-game flow again (developer tool).</summary>
        public static void ResetCharacters()
        {
            if (owner == null) owner = UnityEngine.Object.FindAnyObjectByType<StartingPartySpawner>();
            if (owner == null) return;
            string path = PathFor(owner.Generator);
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogError($"[CharacterSave] Could not delete {path}: {e.Message}"); }
            Designations.Load(null);
            owner.Spawn();
            Debug.Log("[CharacterSave] The game was reset: a new game starts.");
        }

        /// <summary>Called by the new-game flow when a fresh game begins (systems generate their worlds).</summary>
        public static void RaiseNewGame() => NewGameStarted?.Invoke();

        static void EnsureRunner(StartingPartySpawner spawner)
        {
            if (spawner == null || spawner.GetComponent<Runner>() != null) return;
            spawner.gameObject.AddComponent<Runner>();
        }

        sealed class Runner : MonoBehaviour
        {
            void Update()
            {
                if (Time.unscaledTime < nextSave) return;
                nextSave = Time.unscaledTime + AutosaveSeconds;
                if (Villager.All.Count > 0) Save();
            }

            void OnApplicationQuit() => Save();
        }
    }
}
