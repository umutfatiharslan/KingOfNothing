using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.World.Navigation
{
    /// <summary>
    /// Finds the characters' paths a little every frame (MovementSettings: cells per frame), one request after the
    /// other, so many orders at once never stall the game. A character starts walking straight at once and switches
    /// to the found path when it is ready (usually the same or the next frame).
    /// </summary>
    public class PathService : MonoBehaviour
    {
        sealed class Request
        {
            public object owner;
            public int id;
            public Vector2 from, to;
            public bool avoidFog;
            public Action<int, List<Vector2>> done;
        }

        static PathService instance;
        readonly LinkedList<Request> queue = new LinkedList<Request>();
        readonly List<Vector2> result = new List<Vector2>();
        GridPathfinder finder;
        Request active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static PathService Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<PathService>();
            if (instance == null) instance = new GameObject("Path Service").AddComponent<PathService>();
            return instance;
        }

        /// <summary>
        /// Asks for a path; <paramref name="done"/> gets the request id and the waypoints (the last one is the goal or
        /// the reachable point closest to it). A newer request of the same owner replaces the waiting one.
        /// </summary>
        public static void Find(object owner, int id, Vector2 from, Vector2 to, bool avoidFog, Action<int, List<Vector2>> done)
        {
            var s = Ensure();
            for (var node = s.queue.First; node != null; node = node.Next)
                if (ReferenceEquals(node.Value.owner, owner))
                {
                    s.queue.Remove(node);
                    break;
                }
            s.queue.AddLast(new Request { owner = owner, id = id, from = from, to = to, avoidFog = avoidFog, done = done });
        }

        /// <summary>Forgets the waiting request of an owner (it stopped or walks straight now).</summary>
        public static void Cancel(object owner)
        {
            if (instance == null) return;
            for (var node = instance.queue.First; node != null; node = node.Next)
                if (ReferenceEquals(node.Value.owner, owner))
                {
                    instance.queue.Remove(node);
                    break;
                }
            if (instance.active != null && ReferenceEquals(instance.active.owner, owner)) instance.active = null;
        }

        void Update()
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            var m = map.Movement;
            if (finder == null || !finder.Fits(map)) finder = new GridPathfinder(map);
            int budget = Mathf.Max(200, m.pathCellsPerFrame);
            int guard = 64;
            while (budget > 0 && guard-- > 0)
            {
                if (active == null)
                {
                    if (queue.Count == 0) return;
                    active = queue.First.Value;
                    queue.RemoveFirst();
                    if (active.owner == null || (active.owner is UnityEngine.Object o && o == null) ||
                        !finder.Begin(active.from, active.to, active.avoidFog, m.pathMaxCells))
                    {
                        active = null;
                        continue;
                    }
                }
                budget -= Mathf.Max(1, finder.Step(budget));
                if (finder.Running) return;
                var done = active;
                active = null;
                finder.Result(result, m.pathGoalReach);
                try { done.done?.Invoke(done.id, result); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }
}
