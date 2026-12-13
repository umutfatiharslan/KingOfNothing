using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// The dead of the kingdom with the day they died: a priest with Miracle (Healing 20) can call back one who
    /// died in the last 3 days, in the church, once a week. Saved with the game.
    /// </summary>
    public static class Graveyard
    {
        [Serializable]
        public class Grave
        {
            public int day;
            public string json;
            public string name;
        }

        static readonly List<Grave> graves = new List<Grave>();

        public static IReadOnlyList<Grave> All => graves;

        public static void Record(Villager v)
        {
            if (v == null) return;
            var save = CharacterSave.Capture(v);
            save.health = v.MaxHealth;
            graves.Add(new Grave { day = KingOfNothing.Core.GameCalendar.Day, json = JsonUtility.ToJson(save), name = v.DisplayName });
            if (graves.Count > 200) graves.RemoveAt(0);
        }

        /// <summary>Dead villagers that can still be called back (died at most this many days ago).</summary>
        public static List<Grave> Recent(int days)
        {
            var list = new List<Grave>();
            int today = KingOfNothing.Core.GameCalendar.Day;
            foreach (var g in graves) if (today - g.day <= days) list.Add(g);
            return list;
        }

        public static void Remove(Grave g) => graves.Remove(g);

        public static List<Grave> Save() => new List<Grave>(graves);

        public static void Load(List<Grave> saved)
        {
            graves.Clear();
            if (saved != null) graves.AddRange(saved);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => graves.Clear();
    }
}
