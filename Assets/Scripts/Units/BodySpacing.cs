using System.Collections.Generic;
using KingOfNothing.Goblins;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// Living characters never stand on each other (villagers, people of the world and goblins): every frame the
    /// feet of all of them are put in a grid, and each character gets the push that takes it out of its
    /// neighbours (MovementSettings body spacing). The characters themselves move by it (walking a step aside).
    /// </summary>
    public static class BodySpacing
    {
        struct Body
        {
            public Object who;
            public Vector2 p;
            public int order;
        }

        static readonly Dictionary<long, List<Body>> grid = new Dictionary<long, List<Body>>();
        static readonly Stack<List<Body>> spare = new Stack<List<Body>>();
        static int builtFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            grid.Clear();
            spare.Clear();
            builtFrame = -1;
        }

        static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;

        static void Add(Object who, Vector2 p)
        {
            var key = Key(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            if (!grid.TryGetValue(key, out var list))
            {
                list = spare.Count > 0 ? spare.Pop() : new List<Body>(4);
                grid[key] = list;
            }
            list.Add(new Body { who = who, p = p, order = Order(who) });
        }

        /// <summary>A stable number per body (only used to order two bodies on the same spot).</summary>
        static int Order(Object who)
        {
#pragma warning disable CS0618
            return who.GetInstanceID();
#pragma warning restore CS0618
        }

        static void Build()
        {
            if (builtFrame == Time.frameCount) return;
            builtFrame = Time.frameCount;
            foreach (var list in grid.Values)
            {
                list.Clear();
                spare.Push(list);
            }
            grid.Clear();
            foreach (var u in Unit.All)
            {
                if (u == null || !u.isActiveAndEnabled || u.IsHidden || u.IsPerched || u.Host != null) continue;
                if (u.Villager != null && u.Villager.IsDead) continue;
                Add(u, u.transform.position);
            }
            foreach (var g in Goblin.All)
            {
                if (g == null || !g.IsAlive || g.PerchedOn != null) continue;
                Add(g, g.transform.position);
            }
        }

        /// <summary>The push (world units) that takes a character at <paramref name="p"/> out of its neighbours.</summary>
        public static Vector2 Push(Object self, Vector2 p, float spacing)
        {
            Build();
            if (spacing <= 0f) return Vector2.zero;
            Vector2 push = Vector2.zero;
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            int reach = Mathf.CeilToInt(spacing);
            int me = self != null ? Order(self) : 0;
            for (int y = cy - reach; y <= cy + reach; y++)
            for (int x = cx - reach; x <= cx + reach; x++)
            {
                if (!grid.TryGetValue(Key(x, y), out var list)) continue;
                foreach (var b in list)
                {
                    if (b.order == me) continue;
                    var d = p - b.p;
                    float dist = d.magnitude;
                    if (dist >= spacing) continue;
                    Vector2 dir;
                    if (dist > 0.0001f) dir = d / dist;
                    else
                    {
                        // exactly on each other: the two go opposite ways (decided by who is who)
                        float a = (me > b.order ? 0.7f : 3.84f) + (me % 7) * 0.3f;
                        dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    }
                    // each one takes half of the way apart
                    push += dir * (spacing - dist) * 0.5f;
                }
            }
            return push;
        }
    }
}
