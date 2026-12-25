using System;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Core;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// Brings the first villagers of the kingdom: loads the saved game, or starts a new one (the new-game flow lets the
    /// player choose a colour, then 3 villagers out of the candidates, then shows the Start Letter). Also creates
    /// villagers for everything else that joins later (migrants, slaves, stray warriors, mercenaries, Ozan...).
    /// </summary>
    public class StartingPartySpawner : MonoBehaviour
    {
        [SerializeField] MapGenerator generator;
        [SerializeField] Villager villagerPrefab;
        [SerializeField] NamePool namePool;
        [Tooltip("Villagers the player chooses at the start, and how many candidates are offered.")]
        [Min(1)] [SerializeField] int partySize = 3;
        [Min(1)] [SerializeField] int candidates = 6;
        [Min(0.2f)] [SerializeField] float spacing = 1.2f;

        readonly List<Villager> spawned = new List<Villager>();

        public static StartingPartySpawner Instance { get; private set; }
        public IReadOnlyList<Villager> Spawned => spawned;
        public MapGenerator Generator => generator;
        public int PartySize => partySize;
        public int CandidateCount => candidates;
        public NamePool Names => namePool;

        /// <summary>A new game is waiting for the player's choices (colour, villagers, letter).</summary>
        public static event Action<StartingPartySpawner> NewGameRequested;
        /// <summary>The world is populated (new game started or save loaded).</summary>
        public static event Action<bool> WorldStarted;

        void Awake() => Instance = this;

        void Start()
        {
            if (generator == null) generator = FindAnyObjectByType<MapGenerator>();
            if (generator == null)
            {
                Debug.LogWarning("[StartingPartySpawner] No MapGenerator in the scene.", this);
                return;
            }
            generator.MapGenerated += OnMapGenerated;
            if (generator.HasMap) Spawn();
        }

        void OnDestroy()
        {
            if (generator != null) generator.MapGenerated -= OnMapGenerated;
            if (Instance == this) Instance = null;
        }

        void OnMapGenerated(MapGenerator _) => Spawn();

        public Villager CreateVillager(Vector2 position)
        {
            if (villagerPrefab == null)
            {
                Debug.LogError("[StartingPartySpawner] Villager Prefab is not assigned.", this);
                return null;
            }
            var villager = Instantiate(villagerPrefab, position, Quaternion.identity, transform);
            spawned.Add(villager);
            return villager;
        }

        /// <summary>A name no living member of the kingdom carries (two villagers are never called the same).</summary>
        public string PickName()
        {
            var taken = new HashSet<string>();
            foreach (var v in Villager.All) if (v != null && !v.IsDead) taken.Add(v.DisplayName);
            return namePool != null ? namePool.PickUnused(taken) : "Köylü " + (spawned.Count + 1);
        }

        /// <summary>A new member of the kingdom with a fresh stat roll (migrants, slaves, joined characters).</summary>
        public Villager SpawnVillager(VillagerRole role, Vector2 position, VillagerOrigin origin = VillagerOrigin.Free, string forcedName = null)
        {
            var villager = CreateVillager(position);
            if (villager == null) return null;
            var aptitudes = StatRoller.Roll(villager.Stats);
            villager.SetBirth(aptitudes, StatRoller.RollHeight());
            villager.Setup(string.IsNullOrEmpty(forcedName) ? PickName() : forcedName, UnityEngine.Random.Range(18, 45), role, origin);
            return villager;
        }

        /// <summary>A villager from a rolled candidate (bought slaves, the start party).</summary>
        public Villager SpawnFromCandidate(CharacterSave.VillagerSave c, Vector2 position, VillagerOrigin origin)
        {
            if (c == null) return null;
            var villager = CreateVillager(position);
            if (villager == null) return null;
            villager.Stats.Load(c.stats);
            villager.Stats.EnsureRolled();
            villager.SetBirth(c.aptitudes, c.identity != null ? c.identity.height : 1f);
            villager.Setup(c.name, c.age, VillagerRole.Villager, origin);
            return villager;
        }

        public void ClearAll()
        {
            foreach (var v in spawned)
                if (v != null) Destroy(v.gameObject);
            spawned.Clear();
            foreach (var v in Villager.All.ToArray())
                if (v != null) Destroy(v.gameObject);
        }

        public void Spawn()
        {
            ClearAll();
            if (CharacterSave.TryLoad(this))
            {
                WorldStarted?.Invoke(false);
                return;
            }
            // The new-game flow (KingOfNothing.Game.NewGameFlow) answers with StartNewGame
            if (NewGameRequested != null) NewGameRequested.Invoke(this);
            else StartNewGame(RollCandidates(partySize));
        }

        /// <summary>Candidates offered at the start (stats and aptitudes visible).</summary>
        public List<CharacterSave.VillagerSave> RollCandidates(int count)
        {
            var list = new List<CharacterSave.VillagerSave>();
            var used = new HashSet<string>();
            for (int i = 0; i < count; i++)
            {
                var stats = new StatBlock { Roller = StatSettings.Current.RollLevel };
                stats.Clean();
                var aptitudes = StatRoller.Roll(stats);
                string name = PickName();
                for (int tries = 0; tries < 10 && used.Contains(name); tries++) name = PickName();
                used.Add(name);
                list.Add(new CharacterSave.VillagerSave
                {
                    id = Guid.NewGuid().ToString("N"),
                    name = name,
                    age = UnityEngine.Random.Range(18, 45),
                    role = (int)VillagerRole.Villager,
                    stats = stats.Snapshot(),
                    aptitudes = aptitudes,
                    identity = new VillagerIdentity { displayName = name, height = StatRoller.RollHeight() },
                });
            }
            return list;
        }

        /// <summary>Starts a new game with the chosen villagers at the start of the map.</summary>
        public void StartNewGame(List<CharacterSave.VillagerSave> chosen, Vector2? at = null)
        {
            ClearAll();
            var start = generator.StartCell;
            if (!at.HasValue && start.x < 0)
            {
                Debug.LogWarning("[StartingPartySpawner] The map has no valid start cell.", this);
                return;
            }
            Vector2 center = at ?? MapData.CellCenter(start);
            int n = chosen != null ? chosen.Count : 0;
            for (int i = 0; i < n; i++)
            {
                float angle = i * Mathf.PI * 2f / Mathf.Max(1, n);
                Vector2 position = n == 1 ? center : center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spacing;
                var villager = CreateVillager(position);
                if (villager == null) continue;
                var c = chosen[i];
                villager.Stats.Load(c.stats);
                villager.Stats.EnsureRolled();
                villager.SetBirth(c.aptitudes, c.identity != null ? c.identity.height : 1f);
                villager.Setup(c.name, c.age, VillagerRole.Villager);
            }
            var herds = SheepHerds.Ensure();
            herds.Clear();
            herds.SpawnInitial(center);
            WorldStarted?.Invoke(true);
        }
    }

    /// <summary>
    /// The roll of a new villager (Stat Tablosu 4): every work and weapon stat 25% zero else 1d5; aptitude stats
    /// never zero and +1d4; Defense 1d5, Walk 1d6+2; Healing and Music 0; Health and the innate stats from the d100
    /// table. Aptitudes: 1d20 for the count, chosen evenly among the improvable stats.
    /// </summary>
    public static class StatRoller
    {
        public static List<StatType> Roll(StatBlock stats, System.Random rng = null)
        {
            var s = StatSettings.Current;
            if (stats.Roller == null) stats.Roller = s.RollLevel;
            var aptitudes = RollAptitudes(rng);
            foreach (var stat in StatInfo.Work) RollOne(stats, stat, s.workRoll, aptitudes, rng);
            foreach (var stat in StatInfo.War) RollOne(stats, stat, s.workRoll, aptitudes, rng);
            stats.Set(StatType.Defense, Mathf.Max(1, s.defenseRoll.Roll(rng) + (aptitudes.Contains(StatType.Defense) ? s.aptitudeExtra.Roll(rng) : 0)));
            stats.Set(StatType.WalkSpeed, Mathf.Max(1, s.walkRoll.Roll(rng) + (aptitudes.Contains(StatType.WalkSpeed) ? s.aptitudeExtra.Roll(rng) : 0)));
            stats.Set(StatType.Healing, 0);
            stats.Set(StatType.MusicMastery, 0);
            stats.Set(StatType.Health, InnateRoll(rng));
            foreach (var stat in StatInfo.Innate) stats.Set(stat, InnateRoll(rng));
            return aptitudes;
        }

        static void RollOne(StatBlock stats, StatType stat, DiceSpec roll, List<StatType> aptitudes, System.Random rng)
        {
            var s = StatSettings.Current;
            bool aptitude = aptitudes.Contains(stat);
            int level = !aptitude && Dice.Chance(s.zeroChance, rng) ? 0 : roll.Roll(rng);
            if (aptitude) level += s.aptitudeExtra.Roll(rng);
            stats.Set(stat, Mathf.Clamp(level, 0, StatBlock.MaxLevel));
        }

        /// <summary>Health and innate stats: 55% 1-4, 25% 5-8, 10% 9-12, 7% 13-16, 3% 17-20 (even inside the range).</summary>
        public static int InnateRoll(System.Random rng = null)
        {
            var table = StatSettings.Current.innateTableMax;
            int d100 = Dice.Range(1, 100, rng);
            for (int i = 0; i < table.Length; i++)
                if (d100 <= table[i]) return Dice.Range(i * 4 + 1, i * 4 + 4, rng);
            return Dice.Range(17, 20, rng);
        }

        public static List<StatType> RollAptitudes(System.Random rng = null)
        {
            var table = StatSettings.Current.aptitudeTableMax;
            int d20 = Dice.D20(rng);
            int count = 0;
            for (int i = 0; i < table.Length; i++)
                if (d20 > table[i]) count = i + 1;
            count = Mathf.Clamp(count, 0, 3);
            var pool = new List<StatType>(StatInfo.Improvable);
            var result = new List<StatType>();
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                int pick = Dice.Range(0, pool.Count - 1, rng);
                result.Add(pool[pick]);
                pool.RemoveAt(pick);
            }
            return result;
        }

        /// <summary>Everyone has the same height.</summary>
        public static float RollHeight(System.Random rng = null) => 1f;

        public static StatType? WeaponStat(VillagerRole role) => VillagerRoles.WeaponStat(role);
    }
}
