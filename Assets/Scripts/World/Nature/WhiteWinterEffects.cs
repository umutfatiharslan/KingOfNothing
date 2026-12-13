using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// The White Winter on the land (Zaman): every day every tree rolls d20; on 1-2 it loses half of its health, at 0
    /// it breaks into a stump (half of its wood falls) that grows back in the spring.
    /// </summary>
    public static class WhiteWinterEffects
    {
        static bool hooked;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.DayStarted += OnDay;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hooked = false;

        static void OnDay(int day)
        {
            if (GameCalendar.Season != Season.WhiteWinter) return;
            var map = MapData.Instance;
            if (map == null) return;
            var r = WorldRules.Current;
            // until the first day of the next spring (after this White Winter, the summer, the autumn and the winter)
            int daysLeft = GameCalendar.SeasonLength(Season.WhiteWinter) - GameCalendar.DayInSeason + 1 + r.summerDays + r.autumnDays + r.winterDays;
            float regrowHours = Mathf.Max(24f, daysLeft * 24f);
            var trees = new List<TreeResource>();
            foreach (var o in map.AllObjects) if (o is TreeResource t && !t.IsDepleted) trees.Add(t);
            foreach (var t in trees)
            {
                if (Dice.D20() > r.whiteWinterTreeMax) continue;
                int half = Mathf.Max(1, t.MaxHealth / 2);
                if (t.Health <= half) t.FellByWinter(regrowHours);
                else t.ApplyHit(half, null);
            }
        }
    }
}
