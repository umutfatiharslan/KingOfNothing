using System;
using System.Collections.Generic;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.World.Navigation
{
    /// <summary>
    /// A* path search on the map grid, run a little at a time (PathService gives it a number of cells per frame).
    /// Walkable: land and finished bridges without a solid object on them (buildings, trees, rocks block; water
    /// needs a bridge or a boat). The cost of a cell is 1 / its speed (characters go around a swamp when that is
    /// faster). If the goal cannot be reached (water, a closed fence, the fog for a routine walk) the path ends at the
    /// reachable cell closest to it. The result is smoothed: waypoints that can be skipped in a straight line go.
    /// </summary>
    public sealed class GridPathfinder
    {
        readonly MapData map;
        readonly int width, height, count;
        readonly float[] g;
        readonly int[] parent;
        readonly int[] openStamp;
        readonly int[] closedStamp;
        readonly MinHeap heap = new MinHeap(4096);
        readonly List<int> cells = new List<int>();
        int stamp;

        // the running search
        int startCell, goalCell, best, expanded, maxNodes;
        float bestH;
        bool avoidFog, exactGoal, running;
        Vector2 start, goal;

        public bool Running => running;
        public bool Found { get; private set; }

        public GridPathfinder(MapData map)
        {
            this.map = map;
            width = map.Width;
            height = map.Height;
            count = width * height;
            g = new float[count];
            parent = new int[count];
            openStamp = new int[count];
            closedStamp = new int[count];
        }

        public bool Fits(MapData other) => other == map && other.Width == width && other.Height == height;

        bool Walkable(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height) return false;
            var c = new Vector2Int(x, y);
            if (!map.IsWalkable(c)) return false;
            // a routine walk does not go into the unexplored land
            return !avoidFog || FogOfWar.IsExplored(new Vector2(x + 0.5f, y + 0.5f));
        }

        float Cost(int x, int y) => 1f / Mathf.Max(0.05f, map.SpeedMultiplierAt(new Vector2Int(x, y)));

        static float Heuristic(int x, int y, int gx, int gy)
        {
            int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
            // octile distance (the cheapest ground costs 1)
            return Math.Max(dx, dy) + 0.41421356f * Math.Min(dx, dy);
        }

        /// <summary>Nearest walkable cell within the radius (rings around the cell), or -1.</summary>
        int NearestWalkable(int cx, int cy, int radius)
        {
            if (Walkable(cx, cy)) return cx + cy * width;
            for (int r = 1; r <= radius; r++)
            {
                int bestCell = -1;
                float bestD = float.MaxValue;
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    if (!Walkable(cx + dx, cy + dy)) continue;
                    float d = dx * dx + dy * dy;
                    if (d < bestD)
                    {
                        bestD = d;
                        bestCell = cx + dx + (cy + dy) * width;
                    }
                }
                if (bestCell >= 0) return bestCell;
            }
            return -1;
        }

        /// <summary>Starts a search. False if there is no walkable cell near the start or the goal.</summary>
        public bool Begin(Vector2 from, Vector2 to, bool fogAvoided, int nodeLimit)
        {
            running = false;
            Found = false;
            avoidFog = fogAvoided;
            start = from;
            goal = to;
            maxNodes = Mathf.Max(500, nodeLimit);
            int sx = Mathf.FloorToInt(from.x), sy = Mathf.FloorToInt(from.y);
            // the start cell itself counts as free (a character standing in the fog's edge or next to a tree)
            bool fogWas = avoidFog;
            avoidFog = false;
            startCell = NearestWalkable(sx, sy, 3);
            avoidFog = fogWas;
            if (startCell < 0) return false;
            int gxRaw = Mathf.FloorToInt(to.x), gyRaw = Mathf.FloorToInt(to.y);
            goalCell = NearestWalkable(gxRaw, gyRaw, 12);
            if (goalCell < 0) goalCell = gxRaw >= 0 && gyRaw >= 0 && gxRaw < width && gyRaw < height ? gxRaw + gyRaw * width : startCell;
            exactGoal = goalCell == gxRaw + gyRaw * width;

            if (++stamp == int.MaxValue)
            {
                Array.Clear(openStamp, 0, count);
                Array.Clear(closedStamp, 0, count);
                stamp = 1;
            }
            heap.Clear();
            g[startCell] = 0f;
            parent[startCell] = -1;
            openStamp[startCell] = stamp;
            int gx = goalCell % width, gy = goalCell / width;
            heap.Push(Heuristic(startCell % width, startCell / width, gx, gy), startCell);
            best = startCell;
            bestH = float.MaxValue;
            expanded = 0;
            running = true;
            return true;
        }

        /// <summary>Expands at most <paramref name="budget"/> cells; returns how many it used. Done when Running is false.</summary>
        public int Step(int budget)
        {
            if (!running) return 0;
            int used = 0;
            int gx = goalCell % width, gy = goalCell / width;
            while (used < budget)
            {
                if (!heap.TryPop(out _, out int i, out _))
                {
                    running = false;
                    break;
                }
                if (closedStamp[i] == stamp) continue;
                closedStamp[i] = stamp;
                used++;
                int x = i % width, y = i / width;
                float h = Heuristic(x, y, gx, gy);
                if (h < bestH)
                {
                    bestH = h;
                    best = i;
                }
                if (i == goalCell)
                {
                    Found = true;
                    running = false;
                    break;
                }
                if (++expanded > maxNodes)
                {
                    running = false;
                    break;
                }
                float ci = Cost(x, y);
                for (int k = 0; k < 8; k++)
                {
                    int dx = Generation.GridAlgorithms.Dx8[k], dy = Generation.GridAlgorithms.Dy8[k];
                    int nx = x + dx, ny = y + dy;
                    int j = nx + ny * width;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height || closedStamp[j] == stamp) continue;
                    if (!Walkable(nx, ny)) continue;
                    // no corner cutting: a diagonal step needs both side cells free
                    if (dx != 0 && dy != 0 && (!Walkable(x + dx, y) || !Walkable(x, y + dy))) continue;
                    float ng = g[i] + Generation.GridAlgorithms.Length8[k] * 0.5f * (ci + Cost(nx, ny));
                    if (openStamp[j] == stamp && ng >= g[j]) continue;
                    openStamp[j] = stamp;
                    g[j] = ng;
                    parent[j] = i;
                    heap.Push(ng + Heuristic(nx, ny, gx, gy), j);
                }
            }
            return used;
        }

        /// <summary>The waypoints of the finished search (world positions, without the start), smoothed.</summary>
        public void Result(List<Vector2> path, float goalReach)
        {
            path.Clear();
            int end = Found ? goalCell : best;
            cells.Clear();
            for (int c = end; c >= 0; c = parent[c])
            {
                cells.Add(c);
                if (cells.Count > count) break;
            }
            cells.Reverse();
            Smooth(cells, path);
            if (path.Count == 0) path.Add(Center(end));
            // the real goal: exactly on it when it is free, or up to it when it stands next to the path's end
            // (a tree to cut, a building's door): the last steps slide along its edge
            var last = path[path.Count - 1];
            if (Found && exactGoal) path[path.Count - 1] = goal;
            else if ((goal - last).sqrMagnitude <= goalReach * goalReach && !(avoidFog && !FogOfWar.IsExplored(goal))) path.Add(goal);
        }

        void Smooth(List<int> route, List<Vector2> path)
        {
            if (route.Count == 0) return;
            if (route.Count == 1)
            {
                path.Add(Center(route[0]));
                return;
            }
            int anchor = 0;
            while (anchor < route.Count - 1)
            {
                int next = anchor + 1;
                // the furthest cell still in a straight free line (checked from the far end, a limited look ahead)
                int far = Mathf.Min(route.Count - 1, anchor + 48);
                for (int k = far; k > anchor + 1; k--)
                {
                    if (!LineOfSight(route[anchor], route[k])) continue;
                    next = k;
                    break;
                }
                path.Add(Center(route[next]));
                anchor = next;
            }
        }

        Vector2 Center(int i) => new Vector2(i % width + 0.5f, i / width + 0.5f);

        /// <summary>Every cell on the line is walkable and not slower than the slower end point.</summary>
        bool LineOfSight(int a, int b)
        {
            int x0 = a % width, y0 = a / width, x1 = b % width, y1 = b / width;
            float limit = Math.Max(Cost(x0, y0), Cost(x1, y1)) + 1e-4f;
            int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx - dy;
            int x = x0, y = y0;
            while (true)
            {
                if (!Walkable(x, y) || Cost(x, y) > limit) return false;
                if (x == x1 && y == y1) return true;
                int e2 = 2 * err;
                // a diagonal move: both side cells must be passable too (the body has a width)
                if (e2 > -dy && e2 < dx)
                {
                    if (!Walkable(x + sx, y) || !Walkable(x, y + sy)) return false;
                    if (Cost(x + sx, y) > limit || Cost(x, y + sy) > limit) return false;
                }
                if (e2 > -dy)
                {
                    err -= dy;
                    x += sx;
                }
                if (e2 < dx)
                {
                    err += dx;
                    y += sy;
                }
            }
        }
    }
}
