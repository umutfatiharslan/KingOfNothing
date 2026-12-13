using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// Places goblins never walk into: the Silver Willow Spring and the surroundings of the Mercy of the God's beings.
    /// A goblin outside such a place stops at its edge; one that finds itself inside walks out.
    /// </summary>
    public static class GoblinNoGo
    {
        /// <summary>Each rule returns the centre of the forbidden place that contains the point, or null.</summary>
        public static readonly List<Func<Vector2, Vector2?>> Rules = new List<Func<Vector2, Vector2?>>();

        public static Vector2? ForbiddenAt(Vector2 p)
        {
            for (int i = 0; i < Rules.Count; i++)
            {
                var r = Rules[i]?.Invoke(p);
                if (r.HasValue) return r;
            }
            return null;
        }

        public static bool Blocks(Vector2 p) => ForbiddenAt(p).HasValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Rules.Clear();
    }
}
