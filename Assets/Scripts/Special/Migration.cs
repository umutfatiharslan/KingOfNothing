using System;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// Migration (my rule, as agreed): every 2d6+4 days the kingdom is checked. When a bed is free in a house, the
    /// village's mood average is at least half of the caps, it is not White Winter and no goblin raid is on, 1d2
    /// migrants walk in from the edge of the explored land to the Castle. Each is a new villager with the full roll.
    /// </summary>
    public static class Migration
    {
        [Serializable]
        class State
        {
            public int nextDay = -1;
        }

        static State st = new State();
        static bool hooked;
        static WorldRules R => WorldRules.Current;

        public static int NextDay => st.nextDay;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += OnMorning;
            CharacterSave.Saving += data => data.Set("migration", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("migration");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            };
            CharacterSave.NewGameStarted += () => st = new State();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
        }

        static void OnMorning(int day)
        {
            if (st.nextDay < 0)
            {
                st.nextDay = day + Mathf.Max(1, R.migrationEvery.Roll());
                return;
            }
            if (day < st.nextDay) return;
            st.nextDay = day + Mathf.Max(1, R.migrationEvery.Roll());
            if (!Welcoming(out int beds)) return;
            int count = Mathf.Min(beds, Mathf.Max(1, R.migrants.Roll()));
            Arrive(count);
        }

        /// <summary>Would migrants come now? (free beds, good mood, peace, no White Winter)</summary>
        public static bool Welcoming(out int freeBeds)
        {
            freeBeds = FreeBeds();
            if (freeBeds <= 0) return false;
            var r = R;
            if (GameCalendar.Season == Season.WhiteWinter) return false;
            if (r.migrationNeedsPeace)
                foreach (var g in GoblinDirector.Groups)
                    if (g != null && g.raiding) return false;
            float sum = 0f;
            int n = 0;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead) continue;
                sum += v.MoodShare;
                n++;
            }
            return n > 0 && sum / n >= r.migrationMinMood;
        }

        static int FreeBeds()
        {
            int free = 0;
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.House || !b.IsUsable || b.Capacity <= 0) continue;
                int residents = 0;
                foreach (var v in Villager.All)
                    if (v != null && !v.IsDead && v.Memory.homeUid == b.Uid) residents++;
                free += Mathf.Max(0, b.Capacity - residents);
            }
            return free;
        }

        static void Arrive(int count)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null) return;
            var center = Settlement.Center;
            var map = MapData.Instance;
            Vector2 from = center + UnityEngine.Random.insideUnitCircle.normalized * 25f;
            for (int i = 0; i < 40 && map != null && map.IsReady; i++)
            {
                var p = center + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(22f, 30f);
                if (map.IsWalkable(MapData.WorldToCell(p)))
                {
                    from = p;
                    break;
                }
            }
            for (int i = 0; i < count; i++)
            {
                var v = spawner.SpawnVillager(VillagerRole.Villager, from + new Vector2(i * 0.8f, 0f));
                if (v == null) continue;
                v.AddJournal(JournalLines.Joined);
                v.Movement.MoveTo(center + UnityEngine.Random.insideUnitCircle * 3f);
                Effects.Play(FxKind.Dust, v.GroundPoint, 0.8f);
            }
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && UnityEngine.Random.value < 0.35f) v.AddJournal(JournalLines.Migrants);
        }
    }
}
