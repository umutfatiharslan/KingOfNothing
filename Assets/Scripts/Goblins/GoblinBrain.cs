using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// What a goblin does (Goblinler: types and AI). It looks around (perception),
    /// picks a target by its kind's priorities (fist goblins: villagers first; torch goblins: buildings; dynamite
    /// throwers: the biggest cluster of villagers, towers, buildings; TNT goblins: the biggest cluster or the nearest
    /// building), keeps with its group, turns a sighting of the village into a raid, and runs when it is about to
    /// die or its brothers fell. Watchers stay on their tower; half-transformed slaves work until a villager comes
    /// close. The bosses have their own brains.
    /// </summary>
    public class GoblinBrain : MonoBehaviour
    {
        public enum Mode
        {
            Roam,
            Raid,
            Camp,
            Watch,
            Work,
            Flee,
            Boss,
        }

        Goblin g;
        ICombatTarget target;
        float nextThink;
        float nextAttack;
        float rootedUntil;
        float fleeUntil;
        float fleeSpeed = 1f;
        float nextBubble;
        bool tntStunned;
        public Mode Current = Mode.Roam;
        /// <summary>Camp centre, lake, tower or spawn point: where it returns to.</summary>
        public Vector2 Home;
        public bool Leashed;
        public float LeashCells = 20f;

        static readonly List<ICombatTarget> Found = new List<ICombatTarget>();
        static GoblinSettings S => GoblinSettings.Current;

        public bool Rooted => Time.time < rootedUntil;
        public ICombatTarget Target => target;

        public void Bind(Goblin goblin)
        {
            g = goblin;
            Home = goblin.GroundPoint;
            if (goblin.Type == GoblinType.LastJudgement || goblin.Type == GoblinType.Mother || goblin.Type == GoblinType.ChainGuard) Current = Mode.Boss;
            if (goblin.Watcher) Current = Mode.Watch;
        }

        public void Root(float seconds) => rootedUntil = Mathf.Max(rootedUntil, Time.time + seconds);

        public void Flee(float seconds, float speed)
        {
            fleeUntil = Time.time + seconds;
            fleeSpeed = speed;
            Current = Mode.Flee;
            target = null;
        }

        /// <summary>Struck: it turns on the attacker (and the group hears about it).</summary>
        public void OnAttacked(HitInfo hit)
        {
            if (g == null || Current == Mode.Boss) return;
            var attacker = hit.Attacker != null && hit.Attacker.Villager != null ? hit.Attacker.Villager as ICombatTarget : null;
            if (attacker != null && Current != Mode.Flee && (target == null || !CombatTargets.Valid(target))) target = attacker;
            if (Current == Mode.Work) Current = Mode.Camp;
            GoblinDirector.Alarm(g, hit.Attacker != null ? (Vector2)hit.Attacker.transform.position : g.GroundPoint);
        }

        public void LickWounds()
        {
            if (Random.value < 0.02f) BodyLanguage.Play(g, BodyCue.Crouch, 1.2f);
        }

        /// <summary>Gives it a fight target (group alarm, raids).</summary>
        public void Engage(ICombatTarget t)
        {
            if (Current == Mode.Flee || Current == Mode.Boss || Current == Mode.Watch) return;
            if (target == null || !CombatTargets.Valid(target)) target = t;
        }

        void Update()
        {
            if (g == null || g.IsDead || Current == Mode.Boss) return;
            var status = g.Status;
            if (status != null && status.Disabled) return;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 0.4f + Random.value * 0.2f;
                Think();
            }
            Act();
        }

        // ------------------------------------------------------------------ deciding

        void Think()
        {
            if (Current == Mode.Flee)
            {
                if (Time.time >= fleeUntil)
                {
                    Current = g.Camp >= 0 ? Mode.Camp : Mode.Roam;
                }
                else return;
            }
            // Near death or the brothers fell: run (some Gifts keep it fighting)
            float share = g.Health / Mathf.Max(1f, g.MaxHealth);
            if (share < S.fleeHealthShare && !g.Has(Gift.GloryOfDeath) && g.GiftData.echoRole != 1 && g.Type != GoblinType.TNT && !g.Watcher)
            {
                Flee(15f, 1f);
                return;
            }
            // The hidden half of Echo of One Soul keeps away from everybody
            if (g.GiftData.echoRole == 2 && NearestVillager(g.GroundPoint, 6f) != null)
            {
                Flee(5f, 1.2f);
                return;
            }
            if (target != null && !CombatTargets.Valid(target)) target = null;
            if (target != null && Leashed && (target.GroundPoint - Home).sqrMagnitude > LeashCells * LeashCells) target = null;
            if (target == null || Random.value < 0.15f)
            {
                var best = Choose();
                if (best != null) target = best;
            }
            // A village structure in sight turns a roaming group into a raid (not in the first days)
            if (Current == Mode.Roam && !GoblinDirector.InPeace)
            {
                var structure = NearestStructure(g.GroundPoint, g.Perception);
                if (structure != null) GoblinDirector.StartRaid(g.Group, structure.GroundPoint);
            }
        }

        ICombatTarget Choose()
        {
            float r = g.Perception;
            if (Current == Mode.Work) r = 8f;
            if (r <= 0f) return null;
            Vector2 p = g.GroundPoint;
            switch (g.Type)
            {
                case GoblinType.Torch:
                    return First(NearestStructure(p, r), NearestVillager(p, r), NearestPrey(p, r * 1.5f), NearestSheep(p, r));
                case GoblinType.Dynamite:
                    return First(BiggestCluster(p, Mathf.Max(r, g.Range)), NearestTower(p, r), NearestStructure(p, r));
                case GoblinType.TNT:
                    return First(BiggestCluster(p, r), NearestStructure(p, r), NearestVillager(p, r));
                case GoblinType.HalfTransformed:
                    return NearestVillager(p, r);
                default:
                    return First(LoneWorker(p, r), NearestVillager(p, r), NearestPrey(p, r * 1.5f), NearestStructure(p, r), NearestSheep(p, r));
            }
        }

        static ICombatTarget First(params ICombatTarget[] options)
        {
            foreach (var o in options) if (o != null && (o as Object) != null) return o;
            return null;
        }

        static Villager NearestVillager(Vector2 p, float r)
        {
            Villager best = null;
            float bestD = r * r;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                float d = (v.GroundPoint - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = v;
                }
            }
            return best;
        }

        /// <summary>A worker alone (nobody within 6 cells) is the favourite prey.</summary>
        static Villager LoneWorker(Vector2 p, float r)
        {
            Villager best = null;
            float bestD = r * r;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || v.IsSoldier) continue;
                float d = (v.GroundPoint - p).sqrMagnitude;
                if (d >= bestD) continue;
                bool alone = true;
                foreach (var o in Villager.All)
                    if (o != null && o != v && o.IsAlive && (o.GroundPoint - v.GroundPoint).sqrMagnitude <= 36f) { alone = false; break; }
                if (!alone) continue;
                bestD = d;
                best = v;
            }
            return best;
        }

        /// <summary>Travellers of the roads (merchants, a Roadside Trust convoy): goblins notice them from farther.</summary>
        static NpcFigure NearestPrey(Vector2 p, float r)
        {
            NpcFigure best = null;
            float bestD = r * r;
            foreach (var f in NpcFigure.All)
            {
                if (f == null || !f.GoblinPrey || !f.IsAlive) continue;
                float d = (f.GroundPoint - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = f;
                }
            }
            return best;
        }

        static Sheep NearestSheep(Vector2 p, float r)
        {
            Sheep best = null;
            float bestD = r * r;
            foreach (var s in Sheep.All)
            {
                if (s == null || !s.IsAlive || s.IsSpecial) continue;
                float d = (s.GroundPoint - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = s;
                }
            }
            return best;
        }

        public static Building NearestStructure(Vector2 p, float r)
        {
            Building best = null;
            float bestD = r * r;
            foreach (var b in Building.All)
            {
                // the ruins of the abandoned kingdoms are nobody's: a band goes for the kingdom
                if (b == null || !b.CanBeHit || b.IsTemplate || b.IsDepleted || b.IsAbandoned) continue;
                float d = (b.GroundPoint - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        static Building NearestTower(Vector2 p, float r)
        {
            Building best = null;
            float bestD = r * r;
            foreach (var b in Building.All)
            {
                if (b == null || b.Type != BuildingType.Tower || !b.CanBeHit || b.IsAbandoned) continue;
                float d = (b.GroundPoint - p).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>The villager with the most others within 1.5 cells (dynamite and TNT aim at crowds).</summary>
        static Villager BiggestCluster(Vector2 p, float r)
        {
            Villager best = null;
            int bestCount = 1;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || (v.GroundPoint - p).sqrMagnitude > r * r) continue;
                int n = 0;
                foreach (var o in Villager.All)
                    if (o != null && o.IsAlive && (o.GroundPoint - v.GroundPoint).sqrMagnitude <= 2.25f) n++;
                if (n > bestCount || best == null)
                {
                    bestCount = n;
                    best = v;
                }
            }
            return best;
        }

        // ------------------------------------------------------------------ acting

        void Act()
        {
            if (Current == Mode.Flee)
            {
                var threat = NearestVillager(g.GroundPoint, 20f);
                Vector2 away = threat != null ? g.GroundPoint - threat.GroundPoint : (g.GroundPoint - Home);
                if (away.sqrMagnitude < 0.01f) away = Random.insideUnitCircle;
                var goal = g.Camp >= 0 || g.MotherChild ? Home : g.GroundPoint + away.normalized * 6f;
                g.MoveTo(goal);
                return;
            }
            if (target != null && CombatTargets.Valid(target))
            {
                Fight();
                return;
            }
            switch (Current)
            {
                case Mode.Watch:
                    g.Stop();
                    return;
                case Mode.Camp:
                case Mode.Work:
                    if ((g.GroundPoint - Home).sqrMagnitude > 9f) g.MoveTo(Home + Random.insideUnitCircle * 2f);
                    else if (!g.IsMoving && Random.value < 0.005f) g.MoveTo(Home + Random.insideUnitCircle * 3f);
                    return;
                default:
                    var goal2 = GoblinDirector.GoalOf(g);
                    if (goal2.HasValue && (goal2.Value - g.GroundPoint).sqrMagnitude > 4f) g.MoveTo(goal2.Value);
                    return;
            }
        }

        const float BurningFuseDistance = 2.2f;

        void Fight()
        {
            var box = target is Building b ? b.WorkBox : target.Hitbox;
            float distance = DistanceTo(box);
            var aim = box.center - g.GroundPoint;
            if (g.Type == GoblinType.Dynamite && !(distance <= 1.1f))
            {
                if (distance > g.Range)
                {
                    if (g.Watcher) return;
                    g.MoveTo(target.GroundPoint);
                    return;
                }
                g.Stop();
                g.Face(aim);
                if (Time.time < nextAttack) return;
                nextAttack = Time.time + g.FuseSeconds + 2f;
                Throw(target.GroundPoint);
                return;
            }
            if (g.Type == GoblinType.TNT)
            {
                // its fuse burns on the last steps (looks only: the blast comes when it always came)
                if (distance <= BurningFuseDistance) g.HoldAttack(0.25f);
                if (distance > 0.9f)
                {
                    g.MoveTo(target.GroundPoint);
                    return;
                }
                g.Stop();
                if (Time.time < nextAttack) return;
                Detonate();
                return;
            }
            if (distance > g.Reach + 0.15f)
            {
                if (g.Watcher) return;
                g.MoveTo(target.GroundPoint);
                return;
            }
            g.Stop();
            g.Face(aim);
            if (Time.time < nextAttack) return;
            nextAttack = Time.time + g.Interval;
            Strike(target, g.Type == GoblinType.Dynamite ? Mathf.Max(1, Mathf.RoundToInt(Dice.Roll(1, 4, 1) * S.strength)) : g.BaseDamage);
        }

        float DistanceTo(Rect box)
        {
            Vector2 p = g.GroundPoint;
            float dx = Mathf.Max(box.xMin - p.x, 0f, p.x - box.xMax);
            float dy = Mathf.Max(box.yMin - p.y, 0f, p.y - box.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>A melee blow: d20 + hit against the target's AC (structures: no roll, building multiplier).</summary>
        public void Strike(ICombatTarget t, int damage)
        {
            g.MarkCombat();
            g.PlayAttack(Mathf.Min(0.6f, g.Interval * 0.6f), t != null ? t.GroundPoint - g.GroundPoint : Vector2.zero);
            var hit = new HitInfo
            {
                Damage = damage,
                DicePart = Mathf.Min(damage, g.DicePart),
                HitBonus = g.HitBonus,
                Source = g,
                Multiplier = 1f,
                BuildingMultiplier = g.BuildingMultiplier,
                Weapon = InteractionTool.Auto,
            };
            if (t.TargetKind == TargetKind.Building || t.TargetKind == TargetKind.Object) hit.AutoHit = true;
            GiftEffects.Outgoing(g, t, ref hit);
            // the torch: a Con save or the target catches fire; buildings, trees and bushes may start burning
            if (g.Type == GoblinType.Torch && g.TorchLit)
            {
                if (t is Villager v && !CombatRules.Save(v.SaveBonus(SaveKind.Con), S.torchBurnDC)) hit.Burn = true;
                if (t is WorldObject wo && (Random.value < S.torchIgnite || TorchMustIgnite(wo, damage * Mathf.Max(1f, g.BuildingMultiplier)))) FireSystem.Ignite(wo, false);
            }
            int dealt = t.ReceiveHit(hit);
            GiftEffects.AfterHit(g, t, dealt);
            if (t is Building && dealt > 0) Effects.Play(FxKind.Dust, t.GroundPoint + new Vector2(0f, 0.6f), 0.6f, new Color(0.5f, 0.5f, 0.5f, 0.8f));
            if (Time.time >= nextBubble && (g.Type == GoblinType.Normal || g.Type == GoblinType.CampChief || g.Type == GoblinType.GreatChief))
            {
                nextBubble = Time.time + Random.Range(6f, 12f);
                SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, Random.value < 0.5f ? "Gruk!!" : "Brak!", BubbleStyle.Goblin);
            }
        }

        /// <summary>
        /// No building falls to a torch goblin without catching fire: the blow that would take it below torchIgniteBelow of
        /// its health always lights it (a weak one like the Kukla would fall before the usual chance came up).
        /// </summary>
        static bool TorchMustIgnite(WorldObject target, float damage) =>
            target is Building b && b.MaxHealth > 0 && b.Health - damage <= b.MaxHealth * S.torchIgniteBelow;

        /// <summary>Dynamite: DC 10 throw (bonus +5); a miss lands a cell off. The fuse smokes on the target cell.</summary>
        void Throw(Vector2 at)
        {
            g.MarkCombat();
            g.PlayAttack(0.5f);
            var cell = MapData.WorldToCell(at);
            if (Dice.D20() + S.throwBonus < S.throwDC) cell += new Vector2Int(Random.Range(-1, 2), Random.Range(-1, 2));
            int damage = g.BaseDamage;
            var hit = new HitInfo { Damage = damage, Multiplier = 1f };
            GiftEffects.Outgoing(g, target, ref hit);
            DynamiteStick.Throw(g, MapData.CellCenter(cell), Mathf.RoundToInt(hit.Damage * hit.TotalMultiplier), g.FuseSeconds);
            if (Time.time >= nextBubble)
            {
                nextBubble = Time.time + Random.Range(5f, 10f);
                SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, "Bum!!", BubbleStyle.Goblin);
            }
        }

        /// <summary>TNT: blows itself up on the target; it takes its own blast (not the Gift part), lies stunned, gets up.</summary>
        void Detonate()
        {
            g.MarkCombat();
            int baseDamage = g.BaseDamage;
            var hit = new HitInfo { Damage = baseDamage, Multiplier = 1f };
            GiftEffects.Outgoing(g, target, ref hit);
            int damage = Mathf.RoundToInt(hit.Damage * hit.TotalMultiplier);
            Explosions.Blast(g.GroundPoint, 1.5f, damage, S.tntSaveDC, damage * 2, 0f, g, true);
            SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, "BUM!!", BubbleStyle.Goblin);
            nextAttack = Time.time + S.tntStunSeconds + 0.5f;
            g.Status?.Stun(S.tntStunSeconds);
            g.TakeAreaDamage(baseDamage, g);
        }
    }

    /// <summary>A thrown dynamite stick: flies in an arc, smokes on the cell during its fuse, then explodes.</summary>
    public class DynamiteStick : MonoBehaviour
    {
        Vector2 from, to;
        float flight = 0.6f, time, fuse;
        int damage;
        Component source;
        int level;
        float nextSmoke;

        public static void Throw(Goblin thrower, Vector2 at, int damage, int fuseSeconds)
        {
            var go = new GameObject("Dynamite");
            // from the hand (up on the deck for a watcher on a tower)
            go.transform.position = thrower.GroundPoint + new Vector2(0f, 0.6f + thrower.PerchHeight);
            var d = go.AddComponent<DynamiteStick>();
            d.from = go.transform.position;
            d.to = at;
            d.damage = damage;
            d.fuse = Mathf.Max(1f, fuseSeconds);
            d.source = thrower;
            d.level = thrower.Level;
            var sprite = GoblinSettings.Current.dynamiteSprite;
            if (sprite != null)
            {
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = sprite;
                r.sortingOrder = short.MaxValue - 60;
                go.transform.localScale = Vector3.one * 0.6f;
            }
            else
            {
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = KingOfNothing.Utilities.ProceduralSprites.Square;
                r.color = new Color(0.75f, 0.2f, 0.15f);
                r.sortingOrder = short.MaxValue - 60;
                go.transform.localScale = new Vector3(0.12f, 0.3f, 1f);
            }
        }

        void Update()
        {
            time += Time.deltaTime;
            if (time < flight)
            {
                float t = time / flight;
                var p = Vector2.Lerp(from, to, t) + Vector2.up * (4f * 0.8f * t * (1f - t));
                transform.position = new Vector3(p.x, p.y, 0f);
                transform.Rotate(0f, 0f, 720f * Time.deltaTime);
                return;
            }
            transform.position = new Vector3(to.x, to.y, 0f);
            // the target smoke mark during the fuse
            if (Time.time >= nextSmoke)
            {
                nextSmoke = Time.time + 0.25f;
                Effects.SmolderSmoke(to);
            }
            if (time < flight + fuse) return;
            Explosions.Blast(to, 1.5f, damage, GoblinSettings.Current.dynamiteSaveDC, damage * 2, 0f, source, true);
            Destroy(gameObject);
        }
    }
}
