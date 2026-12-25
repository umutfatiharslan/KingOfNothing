using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Navigation;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Units
{
    /// <summary>
    /// A unit that can be selected and moved. The object's position is the point where the feet touch the
    /// ground; the visual (body) is a child slightly above it. Movement follows a path of the grid path finder
    /// (PathService: around buildings, trees, rocks and water; smoothed), so units do not get stuck on buildings;
    /// terrain and walk-through objects change the speed (set in the biomes, the MovementSettings asset and the
    /// object assets). The hitboxes of solid objects near the unit (CharacterProximitySystem) still stop it and make
    /// it slide along them, and two living characters never stand on each other (they step apart).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Unit : MonoBehaviour
    {
        public static readonly List<Unit> All = new List<Unit>();

        [Header("Movement")]
        [Min(0f)] [SerializeField] float moveSpeed = 3f;
        [Tooltip("Use the movement multiplier of the terrain under the unit (swamp, shallow water...).")]
        [SerializeField] bool useTerrainSpeed = true;
        [Tooltip("Collide with the hitboxes of solid objects (trees, stones...).")]
        [SerializeField] bool collideWithObjects = true;
        [Tooltip("How far the body sinks while wading in water (units), so it looks like walking in water.")]
        [Min(0f)] [SerializeField] float waterSinkDepth = 0.25f;

        [Header("Visual")]
        [SerializeField] SpriteRenderer body;
        [Tooltip("All pawn animations (idle, run, tools, carrying). Empty = only the two frame lists below.")]
        [SerializeField] PawnAnimationSet animations;
        [SerializeField] Sprite[] idleFrames;
        [SerializeField] Sprite[] runFrames;
        [Min(0f)] [SerializeField] float fps = 10f;

        [Header("Selection ring")]
        [SerializeField] Color selectionColor = new Color(0.45f, 1f, 0.45f, 0.95f);
        [SerializeField] Vector2 selectionSize = new Vector2(0.9f, 0.45f);

        public bool IsSelected { get; private set; }
        /// <summary>The villager component on the same object (null for plain units).</summary>
        public KingOfNothing.Characters.Villager Villager { get; private set; }
        public bool IsMoving { get; private set; }
        public float MoveSpeed
        {
            get => moveSpeed;
            set => moveSpeed = Mathf.Max(0f, value);
        }

        SpriteRenderer ring;
        Vector2 target;
        Sprite[] currentFrames;
        float animationTime;
        readonly List<Vector2> path = new List<Vector2>();
        int pathIndex;
        Vector3 bodyBasePosition;
        float currentSink;
        Vector2 finalDestination;
        float bestWaypointDistance;
        float lastProgressTime;
        int pathRequest;
        bool repathTried;
        float lastTurnTime = -10f;
        float steppingAsideUntil;

        /// <summary>Remaining waypoints (world positions); the last one is the destination.</summary>
        public IReadOnlyList<Vector2> Path => path;
        public int PathIndex => pathIndex;
        public Vector2 Destination => path.Count > 0 ? path[path.Count - 1] : target;
        /// <summary>Speed multiplier from the Walk Speed stat, its milestones, the ground and slowing blows (1 = normal).</summary>
        public float SpeedModifier { get; set; } = 1f;
        /// <summary>Speed multiplier of the current work (carrying something = 0.85...).</summary>
        public float WorkSpeedModifier { get; set; } = 1f;
        /// <summary>
        /// Group walk (Pathfinder, walk speed 20): the speed (cells per second, terrain aside) this unit keeps until
        /// it arrives; below 0 = its own speed.
        /// </summary>
        public float SpeedOverride { get; set; } = -1f;
        /// <summary>Speed on open ground right now (cells per second).</summary>
        public float CurrentSpeed => SpeedOverride > 0f ? SpeedOverride : moveSpeed * SpeedModifier * WorkSpeedModifier;
        /// <summary>What the unit is fighting / hunting right now (Hunting Party, hunters' prey...).</summary>
        public ICombatTarget CurrentTarget { get; set; }
        /// <summary>Stunned (War Hammer): no walking, no work.</summary>
        public bool IsStunned
        {
            get
            {
                if (status == null) status = GetComponent<StatusEffects>();
                return status != null && status.IsStunned;
            }
        }
        StatusEffects status;
        /// <summary>Sorting order of the body (objects carried by the unit are drawn just above it).</summary>
        public int SortingOrder => body != null ? body.sortingOrder : MapSorting.Order(transform.position.x, transform.position.y);
        /// <summary>Jobs (hit, carry...) of this unit.</summary>
        public UnitWorker Worker { get; private set; }
        /// <summary>Loot the unit holds in its hands ("Carry loot"), kept across move orders.</summary>
        public LootCarrier Carrier { get; private set; }
        /// <summary>Sprite renderer of the body.</summary>
        public SpriteRenderer Body => body;

        void OnEnable()
        {
            All.Add(this);
            CharacterProximitySystem.Ensure();
        }
        void OnDisable() => All.Remove(this);

        void Awake()
        {
            if (body == null) body = GetComponentInChildren<SpriteRenderer>();
            if (body != null) bodyBasePosition = body.transform.localPosition;
            target = transform.position;
            if (GetComponent<UnitPathIndicator>() == null) gameObject.AddComponent<UnitPathIndicator>();
            Worker = GetComponent<UnitWorker>();
            if (Worker == null) Worker = gameObject.AddComponent<UnitWorker>();
            Villager = GetComponent<KingOfNothing.Characters.Villager>();
            Carrier = GetComponent<LootCarrier>();
            if (Carrier == null) Carrier = gameObject.AddComponent<LootCarrier>();
            CreateSelectionRing();
            SetSelected(false);
            // Units should not animate in sync
            animationTime = Random.Range(0f, 1f);
        }

        /// <summary>Used when a unit is built from code instead of a prefab.</summary>
        public void SetVisuals(SpriteRenderer newBody, Sprite[] idle, Sprite[] run)
        {
            body = newBody;
            idleFrames = idle;
            runFrames = run;
        }

        public PawnAnimationSet Animations
        {
            get => animations;
            set => animations = value;
        }

        // ------------------------------------------------------------------ work animation state

        InteractionTool workTool;
        bool working;
        float swingStart = -1f, swingDuration;
        ResourceType carrying;

        /// <summary>Tool of the last action (its idle / run animations stay until the next order).</summary>
        public InteractionTool WorkTool => workTool;

        /// <summary>Back to the plain animations (Pawn_Idle / Pawn_Run): a move order without an action.</summary>
        public void ClearWorkAnimation()
        {
            SetWorkAnimation(InteractionTool.Auto, false);
            carrying = ResourceType.None;
        }

        /// <summary>Tool in hand (walking to / standing at an object) and whether the unit is working with it.</summary>
        public void SetWorkAnimation(InteractionTool tool, bool atWork)
        {
            workTool = tool;
            working = atWork && tool != InteractionTool.Auto;
            if (!working) swingStart = -1f;
        }

        Sprite[] swingFrames;
        bool alternateSwing;

        /// <summary>
        /// Plays the interact (work / attack) animation of the current tool once, over the given time (one hit).
        /// The direction picks directional attacks (lancer) and turns the body; warriors alternate their two attacks.
        /// </summary>
        public void PlaySwing(float duration, Vector2 direction = default)
        {
            swingStart = Time.time;
            var tool = animations != null ? animations.ForTool(workTool) : null;
            swingFrames = tool != null ? tool.InteractFor(direction, alternateSwing) : null;
            // the animation always plays at its own natural speed: never sped up or slowed down by stats or work
            var frames = swingFrames != null && swingFrames.Length > 0 ? swingFrames : tool != null ? tool.interact : null;
            float fpsNow = animations != null ? animations.framesPerSecond : fps;
            float natural = frames != null && frames.Length > 0 && fpsNow > 0f ? frames.Length / fpsNow : duration;
            swingDuration = Mathf.Max(0.05f, natural);
            alternateSwing = !alternateSwing;
            if (direction.sqrMagnitude > 0.0001f) Face(direction);
        }

        /// <summary>What the unit carries (wood / gold / meat have their own pawn sprites; None = nothing or another object).</summary>
        public void SetCarrying(ResourceType resource) => carrying = resource;

        /// <summary>What the inventory slots hold, shown when no work load is carried (Villager.RefreshInventoryCarry).</summary>
        public ResourceType InventoryCarry { get; set; }

        /// <summary>Frames played while the unit stands (the bard's Bard_Sing while he plays); null = the normal ones.</summary>
        public Sprite[] LoopOverride { get; set; }

        /// <summary>Picture of the inventory item held above the head (Villager.RefreshInventoryCarry); null = none.</summary>
        public Sprite HeldItemSprite { get; set; }

        /// <summary>Picture of a work load (meat of a hunt, a fish...): the first item of that resource the game knows.</summary>
        static Sprite HeldSpriteFor(ResourceType resource)
        {
            var def = KingOfNothing.Characters.ItemNames.ForResource(resource);
            return def != null ? KingOfNothing.Characters.ItemNames.HeldPicture(def) : null;
        }

        /// <summary>Picture of the pile lifted from the ground (a loot order): both hands up, the pile above the head; null = none.</summary>
        public Sprite LoadSprite { get; set; }

        /// <summary>The picture this unit would hold above its head for a pile (null: wood / gold sheets, or it cannot hold things up).</summary>
        public Sprite LoadPictureFor(WorldObject pile, ResourceType resource)
        {
            if (pile == null || pile.Definition == null || animations == null || animations.Holding(false) == null) return null;
            if ((resource == ResourceType.Wood || resource == ResourceType.Gold) && ShowsCarried(resource)) return null;
            var kind = pile.Definition.Kind;
            if (kind != WorldObjectKind.Item && !pile.Definition.MovableByCharacters) return null;
            return KingOfNothing.Characters.ItemNames.HeldPicture(pile.Definition);
        }

        SpriteRenderer heldRenderer;
        Sprite heldShown;

        /// <summary>The held item above the head (Pawn_Holding_Item): follows the body, drawn just in front of it.</summary>
        void ShowHeld(Sprite sprite)
        {
            if (sprite == null)
            {
                if (heldRenderer != null && heldRenderer.enabled) heldRenderer.enabled = false;
                heldShown = null;
                return;
            }
            if (body == null) return;
            if (heldRenderer == null)
            {
                var go = new GameObject("Held Item");
                go.transform.SetParent(body.transform, false);
                heldRenderer = go.AddComponent<SpriteRenderer>();
            }
            if (heldShown != sprite)
            {
                heldShown = sprite;
                heldRenderer.sprite = sprite;
                float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                float wanted = animations != null ? animations.heldItemSize : 0.42f;
                float k = size > 0.0001f ? wanted / size : 1f;
                // the body may be scaled; the item keeps its own size
                var bodyScale = body.transform.lossyScale;
                float sx = Mathf.Abs(bodyScale.x) > 0.0001f ? k / Mathf.Abs(bodyScale.x) : k;
                float sy = Mathf.Abs(bodyScale.y) > 0.0001f ? k / Mathf.Abs(bodyScale.y) : k;
                heldRenderer.transform.localScale = new Vector3(sx, sy, 1f);
            }
            var offset = animations != null ? animations.heldItemOffset : new Vector2(0f, 0.42f);
            var bs = body.transform.lossyScale;
            heldRenderer.transform.localPosition = new Vector3((body.flipX ? -offset.x : offset.x) / Mathf.Max(0.0001f, Mathf.Abs(bs.x)),
                offset.y / Mathf.Max(0.0001f, Mathf.Abs(bs.y)), 0f);
            heldRenderer.flipX = body.flipX;
            heldRenderer.sortingOrder = body.sortingOrder + 1;
            heldRenderer.enabled = body.enabled;
            var c = body.color;
            heldRenderer.color = new Color(1f, 1f, 1f, c.a);
        }

        /// <summary>True if the pawn sprite itself shows this carried resource (the object is hidden then).</summary>
        public bool ShowsCarried(ResourceType resource) => animations != null && animations.Carrying(resource, false) != null;

        // ------------------------------------------------------------------ buildings (inside / on a tower)

        /// <summary>Building the unit is inside of or standing on (null = outside).</summary>
        public IUnitHost Host { get; private set; }
        /// <summary>Inside a building: invisible, cannot be clicked, does not collide.</summary>
        public bool IsHidden { get; private set; }
        /// <summary>Standing on top of a tower: visible and selectable but does not walk.</summary>
        public bool IsPerched { get; private set; }
        int sortingOverride;

        /// <summary>Called by a building: the unit goes inside (hidden) or on top of it (perched at the given point).</summary>
        public void EnterHost(IUnitHost host, bool hidden, Vector2 perchPoint, int perchSortingOrder)
        {
            // a job that goes on inside (putting on gear in the Kışla) stays, everything else ends at the door
            if (Worker != null && Worker.Current != null && Worker.Current.GoesOnInside) Worker.ClearQueue();
            else Worker?.ClearJobs();
            Stop();
            Host = host;
            IsHidden = hidden;
            IsPerched = !hidden;
            if (IsPerched)
            {
                transform.position = new Vector3(perchPoint.x, perchPoint.y, transform.position.z);
                sortingOverride = perchSortingOrder;
            }
            SetVisible(!hidden);
            if (hidden && IsSelected) SelectionManager.Instance?.Deselect(this);
        }

        /// <summary>Draw order while standing on a tower (just above the tower).</summary>
        public void SetPerchSortingOrder(int order) => sortingOverride = order;

        /// <summary>Called by the building when the unit comes out (at the door / at the foot of the tower).</summary>
        public void LeaveHost(Vector2 exitPoint)
        {
            if (Host == null) return;
            Host = null;
            IsHidden = false;
            IsPerched = false;
            transform.position = new Vector3(exitPoint.x, exitPoint.y, transform.position.z);
            target = exitPoint;
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r != ring) r.enabled = visible;
            if (ring != null) ring.enabled = visible && IsSelected;
            var hit = GetComponent<Collider2D>();
            if (hit != null) hit.enabled = visible;
            if (body != null) body.color = Color.white;
        }

        /// <summary>Leaves a building before walking somewhere else.</summary>
        void LeaveHostForMove()
        {
            if (Host != null) Host.Release(this);
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (ring != null) ring.enabled = selected;
        }

        public void MoveTo(Vector2 destination)
        {
            LeaveHostForMove();
            PlanPath(destination);
        }

        /// <summary>
        /// Starts towards the destination at once (straight) and asks the path finder for the way around what
        /// stands between (buildings, trees, rocks, water); the found path replaces the straight line.
        /// </summary>
        void PlanPath(Vector2 destination)
        {
            finalDestination = destination;
            target = destination;
            ResetProgress();
            repathTried = false;
            path.Clear();
            pathIndex = 0;
            path.Add(destination);
            IsMoving = true;
            RequestPath(destination, false);
        }

        void RequestPath(Vector2 destination, bool always)
        {
            pathRequest++;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            var m = map.Movement;
            if (!m.usePathfinding) return;
            Vector2 from = transform.position;
            if (!always && (destination - from).sqrMagnitude <= m.pathStraightDistance * m.pathStraightDistance && StraightIsFree(map, from, destination)) return;
            PathService.Find(this, pathRequest, from, destination, AvoidsFog, OnPathFound);
        }

        void OnPathFound(int id, List<Vector2> found)
        {
            if (this == null || id != pathRequest || !IsMoving || Host != null || found == null || found.Count == 0) return;
            path.Clear();
            path.AddRange(found);
            pathIndex = 0;
            // the first waypoint may already lie behind (the unit walked straight while the path was searched)
            Vector2 p = transform.position;
            while (pathIndex < path.Count - 1 && (path[pathIndex] - p).sqrMagnitude < 0.36f) pathIndex++;
            target = path[path.Count - 1];
            ResetProgress();
        }

        /// <summary>No solid object and no water on the straight line (cells checked every half cell).</summary>
        static bool StraightIsFree(MapData map, Vector2 from, Vector2 to)
        {
            float d = Vector2.Distance(from, to);
            int steps = Mathf.Max(1, Mathf.CeilToInt(d * 2f));
            var startCell = MapData.WorldToCell(from);
            for (int i = 1; i <= steps; i++)
            {
                var c = MapData.WorldToCell(Vector2.Lerp(from, to, i / (float)steps));
                if (c == startCell) continue;
                if (!map.IsWalkable(c)) return i == steps; // the goal itself may be the object worked on
            }
            return true;
        }

        /// <summary>
        /// A villager's own walk (no order of the player behind it) never leads into the unexplored land: the path
        /// ends at the edge of the fog.
        /// </summary>
        public bool AvoidsFog
        {
            get
            {
                if (Villager == null || KingOfNothing.Visuals.FogOfWar.Instance == null) return false;
                var job = Worker != null ? Worker.Current : null;
                if (job != null && !job.IsRoutine) return false;
                if (Villager.Memory != null && Villager.Memory.manualHold) return false;
                return true;
            }
        }

        /// <summary>Walks in a straight line (short distances next to a target; collisions still apply).</summary>
        public void MoveStraight(Vector2 destination)
        {
            LeaveHostForMove();
            pathRequest++;
            PathService.Cancel(this);
            finalDestination = destination;
            target = destination;
            ResetProgress();
            path.Clear();
            pathIndex = 0;
            path.Add(destination);
            IsMoving = true;
        }

        /// <summary>Turns the body towards a direction (calmly: see TurnTowards).</summary>
        public void Face(Vector2 direction) => TurnTowards(direction);

        /// <summary>
        /// Turns left / right only when the way really goes sideways (MovementSettings facing dead zone) and not again
        /// within a short time: a soldier chasing something straight above or below him does not flicker.
        /// </summary>
        void TurnTowards(Vector2 direction)
        {
            if (body == null || direction.sqrMagnitude < 0.000001f) return;
            float nx = direction.normalized.x;
            bool left = nx < 0f;
            if (left == body.flipX) return;
            var map = MapData.Instance;
            var m = map != null ? map.Movement : MovementSettings.Fallback;
            if (Mathf.Abs(nx) < m.facingDeadZone || Time.time - lastTurnTime < m.facingMinSeconds) return;
            body.flipX = left;
            lastTurnTime = Time.time;
        }

        float lungeTime;
        Vector2 lungeDirection;
        float lungeDistance;
        const float LungeDuration = 0.22f;

        /// <summary>Short lean of the body towards a direction (hitting something).</summary>
        public void PlayLunge(Vector2 direction, float distance)
        {
            Face(direction);
            lungeDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.zero;
            lungeDistance = distance;
            lungeTime = LungeDuration;
        }

        public void Stop()
        {
            pathRequest++;
            PathService.Cancel(this);
            target = transform.position;
            path.Clear();
            pathIndex = 0;
            IsMoving = false;
        }

        void Update()
        {
            if (IsMoving && Host == null && !IsStunned) Move();
            if (Host == null && !IsPerched) KeepApart();
            if (!IsMoving) SpeedOverride = -1f;
            Animate();
            UpdateWading();
            UpdateSorting();
        }

        void Move()
        {
            if (pathIndex >= path.Count)
            {
                IsMoving = false;
                return;
            }
            Vector2 position = transform.position;
            Vector2 waypoint = path[pathIndex];
            Vector2 toWaypoint = waypoint - position;
            float terrain = useTerrainSpeed && MapData.Instance != null && MapData.Instance.IsReady ? MapData.Instance.SpeedMultiplierAt(position) : 1f;
            float step = CurrentSpeed * terrain * Time.deltaTime;

            if (toWaypoint.magnitude <= step)
            {
                if (KeepOnWalkableGround(position, waypoint) != waypoint)
                {
                    // The waypoint lies in deep water (a straight walk next to a bridge): stop at the edge
                    Stop();
                    return;
                }
                transform.position = waypoint;
                pathIndex++;
                    ResetProgress();
                if (pathIndex >= path.Count)
                {
                    target = waypoint;
                    IsMoving = false;
                }
                return;
            }
            Vector2 next = position + toWaypoint.normalized * step;
            if (collideWithObjects) next = ResolveCollisions(next);
            next = KeepOnWalkableGround(position, next);
            transform.position = next;
            TurnTowards(toWaypoint);
            CheckStuck(Vector2.Distance(next, waypoint));
        }

        // ------------------------------------------------------------------ collisions

        /// <summary>
        /// Characters never step from walkable ground into a cell they cannot walk on (deep water more than the
        /// wadeable depth from the shore, e.g. off the side of a bridge far out at sea). They slide along the edge
        /// instead. A character already standing on such a cell (its bridge was destroyed) may walk out.
        /// </summary>
        Vector2 KeepOnWalkableGround(Vector2 from, Vector2 to)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return to;
            var toCell = MapData.WorldToCell(to);
            if (map.IsTerrainWalkable(toCell)) return to;
            if (!map.IsTerrainWalkable(MapData.WorldToCell(from))) return to;
            var alongX = new Vector2(to.x, from.y);
            if (map.IsTerrainWalkable(MapData.WorldToCell(alongX))) return alongX;
            var alongY = new Vector2(from.x, to.y);
            if (map.IsTerrainWalkable(MapData.WorldToCell(alongY))) return alongY;
            return from;
        }

        /// <summary>Pushes the feet (a circle) out of the hitboxes of the solid objects near the unit.</summary>
        Vector2 ResolveCollisions(Vector2 p)
        {
            var system = CharacterProximitySystem.Instance;
            var map = MapData.Instance;
            if (system == null || map == null) return p;
            float radius = map.Movement.characterCollisionRadius;
            var solids = system.SolidsNear(this);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < solids.Count; i++)
                {
                    var o = solids[i];
                    if (o == null) continue;
                    var box = o.Hitbox;
                    var closest = new Vector2(Mathf.Clamp(p.x, box.xMin, box.xMax), Mathf.Clamp(p.y, box.yMin, box.yMax));
                    var away = p - closest;
                    float distance = away.magnitude;
                    if (distance >= radius) continue;
                    if (distance > 0.0001f)
                    {
                        p += away / distance * (radius - distance);
                        continue;
                    }
                    // Centre inside the box: leave by the shortest side
                    float left = p.x - box.xMin, right = box.xMax - p.x, down = p.y - box.yMin, up = box.yMax - p.y;
                    float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                    if (min == left) p.x = box.xMin - radius;
                    else if (min == right) p.x = box.xMax + radius;
                    else if (min == down) p.y = box.yMin - radius;
                    else p.y = box.yMax + radius;
                }
            }
            return p;
        }

        void ResetProgress()
        {
            bestWaypointDistance = float.MaxValue;
            lastProgressTime = Time.time;
        }

        /// <summary>No progress towards the destination for a while (an obstacle the slide cannot pass): stop there.</summary>
        void CheckStuck(float waypointDistance)
        {
            if (waypointDistance < bestWaypointDistance - 0.02f)
            {
                bestWaypointDistance = waypointDistance;
                lastProgressTime = Time.time;
                return;
            }
            var map = MapData.Instance;
            float limit = map != null ? map.Movement.stuckRepathTime : 0.75f;
            if (Time.time - lastProgressTime < limit) return;
            // first a new path from where it stands (something new stands in the way); stuck again: stop there
            if (!repathTried && map != null && map.Movement.usePathfinding)
            {
                repathTried = true;
                ResetProgress();
                RequestPath(finalDestination, true);
                return;
            }
            Stop();
        }

        // ------------------------------------------------------------------ bodies apart

        /// <summary>Living characters never stand on each other: one that stands too close steps aside (walking, not sliding).</summary>
        void KeepApart()
        {
            if (Villager != null && Villager.IsDead) return;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            var m = map.Movement;
            Vector2 p = transform.position;
            var push = BodySpacing.Push(this, p, m.bodySpacing);
            if (push.sqrMagnitude < 0.000001f) return;
            push = Vector2.ClampMagnitude(push, m.bodySpacingSpeed * Time.deltaTime);
            var next = p + push;
            if (collideWithObjects) next = ResolveCollisions(next);
            next = KeepOnWalkableGround(p, next);
            transform.position = next;
            // a standing character takes small steps (run frames) instead of gliding over the ground
            if (!IsMoving) steppingAsideUntil = Time.time + 0.2f;
        }

        /// <summary>Walking or stepping aside: the run frames are shown.</summary>
        bool ShowsWalking => IsMoving || Time.time < steppingAsideUntil;

        /// <summary>Sinks the body a little while the unit stands in water, and plays the hit lunge.</summary>
        void UpdateWading()
        {
            if (body == null) return;
            var map = MapData.Instance;
            var feetCell = MapData.WorldToCell(transform.position);
            bool inWater = waterSinkDepth > 0f && !IsPerched && map != null && map.IsReady && map.IsWater(feetCell) && !map.IsBridge(feetCell);
            float wanted = inWater ? waterSinkDepth : 0f;
            bool lunging = lungeTime > 0f;
            if (Mathf.Approximately(currentSink, wanted) && !lunging && !lungedLastFrame) return;
            currentSink = Mathf.MoveTowards(currentSink, wanted, Time.deltaTime * 2f);

            Vector3 lunge = Vector3.zero;
            if (lunging)
            {
                lungeTime = Mathf.Max(0f, lungeTime - Time.deltaTime);
                float t = 1f - lungeTime / LungeDuration;
                lunge = (Vector3)(lungeDirection * (Mathf.Sin(t * Mathf.PI) * lungeDistance));
            }
            lungedLastFrame = lunging;
            body.transform.localPosition = bodyBasePosition - new Vector3(0f, currentSink, 0f) + lunge;
        }

        bool lungedLastFrame;

        Sprite[] overrideFrames;
        float overrideStart, overrideUntil;

        /// <summary>Plays frames once over the given time instead of the normal animation (guard / block).</summary>
        public void PlayFrames(Sprite[] frames, float seconds)
        {
            if (frames == null || frames.Length == 0) return;
            overrideFrames = frames;
            overrideStart = Time.time;
            overrideUntil = Time.time + Mathf.Max(0.05f, seconds);
        }

        /// <summary>The guard / defence animation of the class (Warrior_Guard, Lancer_Right_Defence).</summary>
        public void PlayGuard(float seconds)
        {
            if (animations != null) PlayFrames(animations.guard, seconds);
        }

        void Animate()
        {
            if (body == null) return;
            if (overrideFrames != null && Time.time < overrideUntil)
            {
                float t = (Time.time - overrideStart) / Mathf.Max(0.01f, overrideUntil - overrideStart);
                body.sprite = overrideFrames[Mathf.Clamp((int)(t * overrideFrames.Length), 0, overrideFrames.Length - 1)];
                return;
            }
            // One swing of the interact animation per hit
            if (animations != null && working && swingStart >= 0f)
            {
                var tool = animations.ForTool(workTool);
                var swing = swingFrames != null && swingFrames.Length > 0 ? swingFrames : tool != null ? tool.interact : null;
                if (swing != null && swing.Length > 0)
                {
                    float t = (Time.time - swingStart) / swingDuration;
                    if (t < 1f)
                    {
                        currentFrames = swing;
                        body.sprite = swing[Mathf.Clamp((int)(t * swing.Length), 0, swing.Length - 1)];
                        return;
                    }
                }
            }

            var frames = PickLoopFrames();
            if (frames == null || frames.Length == 0) return;
            if (frames != currentFrames)
            {
                currentFrames = frames;
                animationTime = 0f;
            }
            animationTime += Time.deltaTime;
            float speed = animations != null ? animations.framesPerSecond : fps;
            body.sprite = frames[(int)(animationTime * speed) % frames.Length];
        }

        Sprite[] PickLoopFrames()
        {
            bool walking = ShowsWalking;
            // a standing loop of its own (the bard playing): shown while the unit stands
            if (!walking && LoopOverride != null && LoopOverride.Length > 0)
            {
                ShowHeld(null);
                return LoopOverride;
            }
            if (animations == null)
            {
                ShowHeld(null);
                return walking && runFrames != null && runFrames.Length > 0 ? runFrames : idleFrames;
            }

            // Wood and gold keep their own Tiny Swords carrying sheets
            var resource = LoadSprite != null ? ResourceType.None : carrying != ResourceType.None ? carrying : InventoryCarry;
            if (resource == ResourceType.Wood || resource == ResourceType.Gold)
            {
                var load = animations.Carrying(resource, walking);
                if (load != null)
                {
                    ShowHeld(null);
                    return load;
                }
            }
            // Every other carried thing (bread, meat, fish...): both hands up, the item's picture above the head
            var held = LoadSprite != null ? LoadSprite : carrying != ResourceType.None ? HeldSpriteFor(carrying) : HeldItemSprite;
            var holding = held != null ? animations.Holding(walking) : null;
            if (holding != null)
            {
                ShowHeld(held);
                return holding;
            }
            ShowHeld(null);
            var carried = animations.Carrying(resource, walking);
            if (carried != null) return carried;
            var tool = animations.ForTool(workTool);
            if (tool != null)
            {
                var toolFrames = walking ? tool.run : tool.idle;
                if (toolFrames != null && toolFrames.Length > 0) return toolFrames;
            }
            var basic = walking ? animations.run : animations.idle;
            if (basic != null && basic.Length > 0) return basic;
            return walking && runFrames != null && runFrames.Length > 0 ? runFrames : idleFrames;
        }

        void UpdateSorting()
        {
            int order = IsPerched ? sortingOverride : MapSorting.Order(transform.position.x, transform.position.y);
            if (body != null) body.sortingOrder = order;
            if (ring != null) ring.sortingOrder = order - 1;
        }

        // ------------------------------------------------------------------ selection ring

        static Sprite ringSprite;

        /// <summary>Shared white elliptic ring sprite (selection ring, destination markers).</summary>
        public static Sprite RingSprite
        {
            get
            {
                if (ringSprite == null) ringSprite = BuildEllipseRingSprite(64, 32, 3);
                return ringSprite;
            }
        }

        void CreateSelectionRing()
        {
            var go = KingOfNothing.Utilities.RuntimeChild.Replace(transform, "Selection Ring");
            go.transform.localScale = new Vector3(selectionSize.x, selectionSize.y * 2f, 1f);
            ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = RingSprite;
            ring.color = selectionColor;
        }

        /// <summary>White elliptic ring; 64 px = 1 unit wide.</summary>
        static Sprite BuildEllipseRingSprite(int width, int height, float thickness)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            float rx = width / 2f - 1f, ry = height / 2f - 1f;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = (x + 0.5f - width / 2f) / rx;
                float dy = (y + 0.5f - height / 2f) / ry;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // Approximate pixel distance to the ring
                float distancePx = Mathf.Abs(d - 1f) * Mathf.Min(rx, ry) * 1.6f;
                float alpha = Mathf.Clamp01(thickness / 2f + 0.5f - distancePx);
                pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), width);
        }
    }
}
