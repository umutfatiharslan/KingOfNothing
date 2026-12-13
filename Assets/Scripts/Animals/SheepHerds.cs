using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Animals
{
    /// <summary>
    /// The sheep of the world: herds placed at the start of a new game (colours rolled), new lambs every day (twice as
    /// likely in spring, a lamb inherits a parent's colour), Copper sheep that sometimes lamb by themselves.
    /// </summary>
    public class SheepHerds : MonoBehaviour
    {
        static SheepHerds instance;
        Transform root;

        public static SheepHerds Instance => instance;

        public static SheepHerds Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<SheepHerds>();
            if (instance == null) instance = new GameObject("Sheep Herds").AddComponent<SheepHerds>();
            return instance;
        }

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(this);
                return;
            }
            instance = this;
        }

        void OnEnable() => GameClock.DayPassed += OnDayPassed;
        void OnDisable() => GameClock.DayPassed -= OnDayPassed;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public Transform Root
        {
            get
            {
                if (root == null)
                {
                    root = new GameObject("Sheep").transform;
                    root.SetParent(transform, false);
                }
                return root;
            }
        }

        public Sheep Add(Vector2 position, int herd, Vector2 home, SheepColor color, bool lamb = false) =>
            Sheep.Create(position, herd, home, Root, color, lamb);

        public Sheep Restore(CharacterSave.SheepSave s)
        {
            if (s == null) return null;
            var sheep = Sheep.Create(new Vector2(s.x, s.y), s.herd, new Vector2(s.homeX, s.homeY), Root, (SheepColor)(s.color % 100));
            sheep.Restore(s);
            return sheep;
        }

        public void Clear()
        {
            foreach (var s in Sheep.All.ToArray())
                if (s != null && s.SavedWithHerds) Destroy(s.gameObject);
        }

        public void SpawnInitial(Vector2 center)
        {
            var map = MapData.Instance;
            var c = CharacterSettings.Current;
            if (map == null || !map.IsReady) return;
            int placed = 0;
            for (int h = 0; h < c.herdCount; h++)
            {
                if (!FindPasture(map, center, c.herdDistanceMin, c.herdDistanceMax, out var home)) continue;
                int size = Random.Range(c.herdSizeMin, c.herdSizeMax + 1);
                for (int i = 0; i < size; i++)
                {
                    var p = home + Random.insideUnitCircle * 1.5f;
                    if (!map.IsWalkable(MapData.WorldToCell(p))) p = home;
                    Add(p, h, home, Sheep.RollColor());
                    placed++;
                }
            }
            Debug.Log($"[Sheep] {placed} sheep in {c.herdCount} herds.");
        }

        static bool FindPasture(MapData map, Vector2 center, float min, float max, out Vector2 point)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float distance = Random.Range(min, max);
                var p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                var cell = MapData.WorldToCell(p);
                if (!map.IsLand(cell) || !map.IsWalkable(cell)) continue;
                point = MapData.CellCenter(cell);
                return true;
            }
            point = center;
            return false;
        }

        void OnDayPassed(int day)
        {
            var c = CharacterSettings.Current;
            int count = 0;
            foreach (var s in Sheep.All) if (s != null && s.SavedWithHerds) count++;
            if (count >= c.maxSheep) return;
            float chance = c.lambChancePerDay * (GameCalendar.Season == Season.Spring ? 2f : 1f);
            if (GameCalendar.Season == Season.WhiteWinter) chance = 0f;
            var herds = new Dictionary<int, List<Sheep>>();
            foreach (var s in Sheep.All)
            {
                if (s == null || !s.SavedWithHerds || s.IsLamb) continue;
                if (!herds.TryGetValue(s.Herd, out var list)) herds[s.Herd] = list = new List<Sheep>();
                list.Add(s);
            }
            foreach (var pair in herds)
            {
                if (count >= c.maxSheep) break;
                var list = pair.Value;
                if (list.Count >= 2 && Dice.Chance(chance))
                {
                    var a = list[Random.Range(0, list.Count)];
                    var b = list[Random.Range(0, list.Count)];
                    Add((Vector2)a.transform.position + Random.insideUnitCircle * 0.5f, pair.Key, a.Home, Sheep.InheritColor(a.Color, b.Color), true);
                    count++;
                }
                // Copper: each day 3% to lamb by itself
                foreach (var s in list)
                {
                    if (count >= c.maxSheep || s.Color != SheepColor.Copper || !Dice.Chance(c.copperLambChance)) continue;
                    Add((Vector2)s.transform.position + Random.insideUnitCircle * 0.5f, pair.Key, s.Home, Sheep.InheritColor(s.Color, s.Color), true);
                    count++;
                }
            }
        }
    }
}
