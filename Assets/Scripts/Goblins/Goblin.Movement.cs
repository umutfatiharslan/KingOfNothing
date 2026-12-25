using System.Collections.Generic;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>Walking (straight on, sliding along what blocks the way) and the look of a goblin.</summary>
    public partial class Goblin
    {
        Vector2 destination;
        bool hasDestination;
        float stuckSince = -1f;

        SpriteRenderer body;
        /// <summary>The drawn body (null when a placeholder stands in).</summary>
        public SpriteRenderer BodyRenderer => body;
        PlaceholderVisual placeholder;
        GoblinLook look;
        float animTime;
        float attackAnimUntil;
        bool facingLeft;
        float torchOutUntil;

        public bool IsMoving => hasDestination;
        public Vector2 Destination => destination;
        public bool TorchLit => type == GoblinType.Torch && Time.time >= torchOutUntil;

        /// <summary>Walks straight to a point, sliding along obstacles.</summary>
        public void MoveTo(Vector2 point)
        {
            if (hasDestination && (point - destination).sqrMagnitude < 0.25f) return;
            destination = point;
            hasDestination = true;
            stuckSince = -1f;
        }

        public void Stop()
        {
            hasDestination = false;
            stuckSince = -1f;
        }

        float lastTurn = -10f;

        /// <summary>Turns left / right calmly (MovementSettings facing): no flicker when the target is straight above or below.</summary>
        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.000001f) return;
            float nx = direction.normalized.x;
            bool left = nx < 0f;
            if (left == facingLeft) return;
            var map = MapData.Instance;
            var m = map != null ? map.Movement : MovementSettings.Fallback;
            if (Mathf.Abs(nx) < m.facingDeadZone || Time.time - lastTurn < m.facingMinSeconds) return;
            facingLeft = left;
            lastTurn = Time.time;
        }

        /// <summary>Knocked back (a shield wave, Push Back).</summary>
        public void Push(Vector2 from, float distance)
        {
            if (ImmuneToStatus) return;
            Vector2 p = transform.position;
            var dir = p - from;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            var to = p + dir.normalized * distance;
            var map = MapData.Instance;
            if (map != null && map.IsReady && !map.IsWalkable(MapData.WorldToCell(to))) return;
            transform.position = new Vector3(to.x, to.y, 0f);
            Stop();
        }

        public void Teleport(Vector2 point)
        {
            transform.position = new Vector3(point.x, point.y, 0f);
            Stop();
        }

        /// <summary>The nearest point a goblin can stand on: the point itself, or the middle of the closest walkable cell.</summary>
        public static Vector2 Standable(Vector2 point)
        {
            var map = MapData.Instance;
            var cell = MapData.WorldToCell(point);
            if (map == null || !map.IsReady || map.IsWalkable(cell)) return point;
            for (int r = 1; r <= 12; r++)
            {
                var best = point;
                float bestD = float.MaxValue;
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != r) continue;
                        var c = new Vector2Int(cell.x + x, cell.y + y);
                        if (!map.InBounds(c) || !map.IsWalkable(c)) continue;
                        var p = MapData.CellCenter(c);
                        float d = (p - point).sqrMagnitude;
                        if (d >= bestD) continue;
                        bestD = d;
                        best = p;
                    }
                if (bestD < float.MaxValue) return best;
            }
            return point;
        }

        void UpdateMovement(float dt)
        {
            if (!hasDestination) return;
            if (status != null && (status.Disabled || status.IsImmobile)) return;
            if (Brain != null && Brain.Rooted) return;
            Vector2 p = transform.position;
            if ((destination - p).sqrMagnitude < 0.04f)
            {
                Stop();
                return;
            }
            // Places goblins never enter (Silver Willow Spring, the Mercy of the God): stop at the edge, or walk out
            var inside = GoblinNoGo.ForbiddenAt(p);
            if (inside.HasValue)
            {
                var away = p - inside.Value;
                if (away.sqrMagnitude < 0.0001f) away = Vector2.right;
                var outStep = p + away.normalized * WalkSpeed * dt;
                var grid = MapData.Instance;
                if (grid == null || !grid.IsReady || grid.IsWalkable(MapData.WorldToCell(outStep))) transform.position = new Vector3(outStep.x, outStep.y, 0f);
                return;
            }
            if (GoblinNoGo.Blocks(Vector2.MoveTowards(p, destination, 0.6f)))
            {
                Stop();
                return;
            }
            var map = MapData.Instance;
            // the swamp slows goblins too, a little less than people
            float terrain = 1f;
            if (map != null && map.IsReady)
            {
                float t = map.SpeedMultiplierAt(p);
                if (t < 1f) terrain = Mathf.Lerp(t, 1f, S.swampEase);
            }
            float step = WalkSpeed * terrain * dt;
            var to = destination - p;
            if (to.magnitude <= step)
            {
                if (map == null || !map.IsReady || map.IsWalkable(MapData.WorldToCell(destination)))
                    transform.position = new Vector3(destination.x, destination.y, 0f);
                Stop();
                return;
            }
            var move = p + to.normalized * step;
            if (map != null && map.IsReady && !map.IsWalkable(MapData.WorldToCell(move)))
            {
                // straight walking blocked: slide along the obstacle
                var side = new Vector2(-to.y, to.x).normalized * step;
                if (map.IsWalkable(MapData.WorldToCell(p + side))) move = p + side;
                else if (map.IsWalkable(MapData.WorldToCell(p - side))) move = p - side;
                else move = p;
            }
            // no way on for a while: give up this destination
            if ((move - p).sqrMagnitude < step * step * 0.01f)
            {
                if (stuckSince < 0f) stuckSince = Time.time;
                else if (Time.time - stuckSince > 2f)
                {
                    Stop();
                    return;
                }
            }
            else stuckSince = -1f;
            transform.position = new Vector3(move.x, move.y, 0f);
            Face(to);
            // A torch goes out in water for a while
            if (type == GoblinType.Torch && map != null && map.IsReady && map.IsWater(MapData.WorldToCell(move)))
                torchOutUntil = Time.time + S.torchWaterSeconds;
        }

        /// <summary>Goblins do not stand on each other or on people either: one too close steps aside.</summary>
        void KeepApart(float dt)
        {
            if (PerchedOn != null || (status != null && status.IsImmobile)) return;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            var m = map.Movement;
            Vector2 p = transform.position;
            var push = BodySpacing.Push(this, p, m.bodySpacing);
            if (push.sqrMagnitude < 0.000001f) return;
            push = Vector2.ClampMagnitude(push, m.bodySpacingSpeed * dt);
            var to = p + push;
            if (!map.IsWalkable(MapData.WorldToCell(to))) return;
            transform.position = new Vector3(to.x, to.y, 0f);
        }

        // ------------------------------------------------------------------ look

        void BuildVisual()
        {
            // the chiefs, the Mother, the Last Judgement (the chained goblin) and every kind without its own pictures
            // are drawn as the melee goblin (Melee_Red)
            look = S.Look(type == GoblinType.CampChief || type == GoblinType.GreatChief || type == GoblinType.LastJudgement || type == GoblinType.Mother ? GoblinType.Normal : type)
                   ?? S.Look(GoblinType.Normal);
            float scale = BodyScale;
            if (look != null)
            {
                var go = new GameObject("Body");
                go.transform.SetParent(transform, false);
                body = go.AddComponent<SpriteRenderer>();
                body.sprite = look.idle[0];
                float s = look.scale * scale;
                go.transform.localScale = new Vector3(s, s, 1f);
                go.transform.localPosition = new Vector3(0f, look.yOffset * s + PerchHeight, 0f);
            }
            else placeholder = PlaceholderVisual.Attach(gameObject, Block != null ? Block.placeholderId : PH.Goblin, scale, Vector2.zero, true);
            // the goblin's own colour (its kind of skin), not a passing tint
            if (body != null) body.color = BodyTint;
            else if (placeholder != null) placeholder.SetColor(BodyTint);
            var bl = GetComponent<BodyLanguage>();
            if (bl != null) bl.Rebind();
        }

        /// <summary>
        /// The goblin's colour: a goblin drawn with its own pictures keeps their original colours (no darkening); only
        /// the placeholder squares (kinds without pictures yet) are coloured by their skin.
        /// </summary>
        public Color BodyTint
        {
            get
            {
                if (look != null && S.originalColors) return Color.white;
                if (motherChild) return S.motherChildTint;
                if (type == GoblinType.Mother) return new Color(0.557f, 0.165f, 0.133f);
                // the Chain Guards are drawn as black lancers: their own colours
                if (type == GoblinType.ChainGuard && look != null) return Color.white;
                var tints = S.tints;
                return tints != null && tints.Length > 0 ? tints[Mathf.Clamp(tintIndex, 0, tints.Length - 1)] : Color.white;
            }
        }

        public void RefreshScale()
        {
            float scale = BodyScale * GiftEffects.SizeMultiplier(this);
            if (body != null && look != null)
            {
                float s = look.scale * scale;
                body.transform.localScale = new Vector3(s, s, 1f);
                body.transform.localPosition = new Vector3(0f, look.yOffset * s + PerchHeight, 0f);
            }
            if (placeholder != null) placeholder.SetScale(scale);
        }

        // ------------------------------------------------------------------ on a tower

        GoblinStructure perchedOn;

        /// <summary>The watchtower the goblin stands on (drawn on its deck), or null on the ground.</summary>
        public GoblinStructure PerchedOn => perchedOn != null && perchedOn.IsAlive ? perchedOn : null;

        /// <summary>Was put on this tower (also while it is falling).</summary>
        public bool IsOnTower(GoblinStructure tower) => tower != null && perchedOn == tower;

        /// <summary>Height of the body above the ground point (the deck of the tower).</summary>
        public float PerchHeight => PerchedOn != null ? PerchedOn.DeckHeight : 0f;

        /// <summary>Puts the goblin on the deck of a tower (null = back on the ground).</summary>
        public void PerchOn(GoblinStructure tower)
        {
            perchedOn = tower != null && tower.Tower ? tower : null;
            RefreshScale();
            if (placeholder != null)
            {
                var root = placeholder.Renderer != null ? placeholder.Renderer.transform.parent : null;
                if (root != null) root.localPosition = new Vector3(0f, PerchHeight, 0f);
            }
        }

        public void PlayAttack(float seconds) => PlayAttack(seconds, Vector2.zero);

        Vector2 attackDirection;

        /// <summary>The attack animation towards a direction (up / down / side when the look has them).</summary>
        public void PlayAttack(float seconds, Vector2 direction)
        {
            attackAnimUntil = Time.time + Mathf.Max(0.2f, seconds);
            attackDirection = direction;
            attackStart = animTime;
        }

        float attackStart;

        /// <summary>Holds the attack animation without starting it over (the burning barrel on its last steps).</summary>
        public void HoldAttack(float seconds)
        {
            if (Time.time >= attackAnimUntil) attackStart = animTime;
            attackDirection = Vector2.zero;
            attackAnimUntil = Mathf.Max(attackAnimUntil, Time.time + seconds);
        }

        Sprite[] AttackFrames()
        {
            if (look == null) return null;
            if (attackDirection.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(attackDirection.y, Mathf.Abs(attackDirection.x)) * Mathf.Rad2Deg;
                if (angle > 50f && look.attackUp != null && look.attackUp.Length > 0) return look.attackUp;
                if (angle < -50f && look.attackDown != null && look.attackDown.Length > 0) return look.attackDown;
            }
            return look.attack;
        }

        void UpdateVisual(float dt)
        {
            animTime += dt;
            bool hidden = FogOfWar.IsHidden(transform.position) || GiftEffects.InSmoke(this);
            if (body != null)
            {
                body.enabled = !hidden;
                var attackFrames = AttackFrames();
                bool attacking = Time.time < attackAnimUntil && attackFrames != null && attackFrames.Length > 0;
                Sprite[] frames = attacking ? attackFrames : hasDestination && look.run.Length > 0 ? look.run : look.idle;
                // an attack plays from its first frame
                float t = attacking ? animTime - attackStart : animTime;
                if (frames != null && frames.Length > 0) body.sprite = frames[(int)(Mathf.Max(0f, t) * 10f) % frames.Length];
                body.flipX = facingLeft;
                body.sortingOrder = perchedOn != null ? perchedOn.FrontSortingOrder : MapSorting.Order(transform.position.x, transform.position.y);
            }
            if (placeholder != null)
            {
                placeholder.SetVisible(!hidden);
                // a small bob while walking, a lunge while attacking
                var root = placeholder.Renderer != null ? placeholder.Renderer.transform.parent : null;
                if (root != null)
                {
                    float bob = hasDestination ? Mathf.Abs(Mathf.Sin(animTime * 12f)) * 0.06f : 0f;
                    float lunge = Time.time < attackAnimUntil ? (facingLeft ? -0.08f : 0.08f) : 0f;
                    root.localPosition = new Vector3(lunge, bob + PerchHeight, 0f);
                }
            }
        }
    }
}
