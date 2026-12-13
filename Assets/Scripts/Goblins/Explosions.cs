using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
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
    /// Blasts (dynamite, TNT, Last Gift): everybody in the 3x3 area takes the damage, a Dex save halves it;
    /// buildings and trees take the structure damage; goblins are hurt by their own explosions too.
    /// </summary>
    public static class Explosions
    {
        static readonly List<WorldObject> Objects = new List<WorldObject>();

        public static void Blast(Vector2 at, float halfSize, int damage, int saveDC, int structureDamage, float fireChance, Component source, bool hurtsGoblins)
        {
            Effects.Play(halfSize > 1.6f ? FxKind.ExplosionBig : FxKind.Explosion, at + new Vector2(0f, 0.3f), Mathf.Max(1f, halfSize));
            bool In(Vector2 p) => Mathf.Abs(p.x - at.x) <= halfSize && Mathf.Abs(p.y - at.y) <= halfSize;
            foreach (var v in new List<Villager>(Villager.All))
            {
                if (v == null || !v.IsAlive || !In(v.GroundPoint)) continue;
                v.ReceiveHit(HitInfo.Area(damage, source, SaveKind.Dex, saveDC));
            }
            if (hurtsGoblins)
                foreach (var g in new List<Goblin>(Goblin.All))
                {
                    if (g == null || g.IsDead || ReferenceEquals(g, source) || !In(g.GroundPoint)) continue;
                    g.ReceiveHit(HitInfo.Area(damage, source, SaveKind.Dex, saveDC));
                }
            foreach (var s in new List<Sheep>(Sheep.All))
            {
                if (s == null || !s.IsAlive || !In(s.GroundPoint)) continue;
                s.ReceiveHit(HitInfo.Area(damage, source, SaveKind.Dex, saveDC));
            }
            var map = MapData.Instance;
            if (map == null || structureDamage <= 0) return;
            Objects.Clear();
            int r = Mathf.CeilToInt(halfSize);
            var c = MapData.WorldToCell(at);
            map.CollectObjects(new RectInt(c.x - r, c.y - r, r * 2 + 1, r * 2 + 1), Objects);
            var flammable = new List<WorldObject>();
            foreach (var o in Objects)
            {
                if (o == null) continue;
                if (o is Building b && b.CanBeHit) b.ApplyHit(structureDamage, source != null ? source.gameObject : null);
                else if (o is ResourceNode node && node.CanBeHit && node.Definition != null && node.Definition.Kind == WorldObjectKind.Tree)
                    node.ApplyHit(structureDamage, source != null ? source.gameObject : null);
                if (o != null && FireSystem.IsFlammable(o)) flammable.Add(o);
            }
            foreach (var s in GoblinStructure.All.ToArray())
                if (s != null && s.IsAlive && In(s.GroundPoint)) s.TakeDamage(structureDamage);
            if (fireChance > 0f && flammable.Count > 0 && Random.value < fireChance) FireSystem.Ignite(flammable[Random.Range(0, flammable.Count)], false);
        }
    }
}
