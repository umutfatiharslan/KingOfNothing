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
        LightSource torchLight;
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

        public void Face(Vector2 direction)
        {
            if (Mathf.Abs(direction.x) > 0.01f) facingLeft = direction.x < 0f;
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

        // ------------------------------------------------------------------ look

        void BuildVisual()
        {
            look = S.Look(type == GoblinType.CampChief || type == GoblinType.GreatChief || type == GoblinType.LastJudgement ? GoblinType.Normal : type);
            float scale = size * (Block != null ? Block.scale : 1f);
            if (look != null)
            {
                var go = new GameObject("Body");
                go.transform.SetParent(transform, false);
                body = go.AddComponent<SpriteRenderer>();
                body.sprite = look.idle[0];
                float s = look.scale * scale;
                go.transform.localScale = new Vector3(s, s, 1f);
                go.transform.localPosition = new Vector3(0f, look.yOffset * s, 0f);
            }
            else placeholder = PlaceholderVisual.Attach(gameObject, Block != null ? Block.placeholderId : PH.Goblin, scale, Vector2.zero, true);
            var tint = BodyTint;
            var tc = TintController.Of(this);
            tc.BaseColor = tint;
            if (type == GoblinType.Torch)
            {
                torchLight = LightSource.Add(gameObject, 2f, 0.9f);
                torchLight.offset = new Vector2(0.25f, 0.6f);
            }
            var bl = GetComponent<BodyLanguage>();
            if (bl != null) bl.Rebind();
        }

        public Color BodyTint
        {
            get
            {
                if (motherChild) return S.motherChildTint;
                if (type == GoblinType.Mother) return new Color(0.557f, 0.165f, 0.133f);
                var tints = S.tints;
                return tints != null && tints.Length > 0 ? tints[Mathf.Clamp(tintIndex, 0, tints.Length - 1)] : Color.white;
            }
        }

        public void RefreshScale()
        {
            float scale = size * (Block != null ? Block.scale : 1f) * GiftEffects.SizeMultiplier(this);
            if (body != null && look != null)
            {
                float s = look.scale * scale;
                body.transform.localScale = new Vector3(s, s, 1f);
                body.transform.localPosition = new Vector3(0f, look.yOffset * s, 0f);
            }
            if (placeholder != null) placeholder.SetScale(scale);
        }

        public void PlayAttack(float seconds) => attackAnimUntil = Time.time + Mathf.Max(0.2f, seconds);

        void UpdateVisual(float dt)
        {
            animTime += dt;
            bool hidden = FogOfWar.IsHidden(transform.position) || GiftEffects.InSmoke(this);
            if (torchLight != null) torchLight.lit = TorchLit && !hidden;
            if (body != null)
            {
                body.enabled = !hidden;
                Sprite[] frames = Time.time < attackAnimUntil && look.attack.Length > 0 ? look.attack : hasDestination && look.run.Length > 0 ? look.run : look.idle;
                if (frames != null && frames.Length > 0) body.sprite = frames[(int)(animTime * 10f) % frames.Length];
                body.flipX = facingLeft;
                body.sortingOrder = MapSorting.Order(transform.position.x, transform.position.y);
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
                    root.localPosition = new Vector3(lunge, bob, 0f);
                }
            }
        }
    }
}
