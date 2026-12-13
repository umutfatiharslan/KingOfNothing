using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// Who worked how much on what: the finish bonus of a job (tree felled, stone broken, enemy down, building
    /// done) goes to the SINGLE villager who did the most (Stat Tablosu 3.2).
    /// </summary>
    public static class WorkCredit
    {
        sealed class Entry
        {
            public readonly Dictionary<Villager, float> Points = new Dictionary<Villager, float>();
        }

        static readonly Dictionary<object, Entry> entries = new Dictionary<object, Entry>();

        public static void Add(object target, Villager v, float points)
        {
            if (target == null || v == null || points <= 0f) return;
            if (!entries.TryGetValue(target, out var e)) entries[target] = e = new Entry();
            e.Points.TryGetValue(v, out float p);
            e.Points[v] = p + points;
        }

        /// <summary>The villager who did the most (null when nobody worked on it); the record is cleared.</summary>
        public static Villager Take(object target)
        {
            if (target == null || !entries.TryGetValue(target, out var e)) return null;
            entries.Remove(target);
            Villager best = null;
            float most = 0f;
            foreach (var pair in e.Points)
                if (pair.Key != null && !pair.Key.IsDead && pair.Value > most)
                {
                    most = pair.Value;
                    best = pair.Key;
                }
            return best;
        }

        public static IEnumerable<Villager> Contributors(object target)
        {
            if (target == null || !entries.TryGetValue(target, out var e)) yield break;
            foreach (var v in e.Points.Keys) if (v != null) yield return v;
        }

        public static void Forget(object target)
        {
            if (target != null) entries.Remove(target);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => entries.Clear();
    }

    /// <summary>
    /// Rewards when work finishes (Stat Tablosu milestones): felled trees (finish bonus, Wood Pile, Sprouting,
    /// Falling Giant, Forest Guardian, scroll in a tree hollow), broken stones (finish bonus, extra resource, veins,
    /// hidden compartments), gathered wild vegetables and fruit (harvest XP, seeds).
    /// </summary>
    public static class WoodcuttingRewards
    {
        static bool subscribed;
        static readonly List<WorldObject> Nearby = new List<WorldObject>();
        static StatSettings S => StatSettings.Current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => subscribed = false;

        public static void Ensure()
        {
            if (subscribed) return;
            subscribed = true;
            TreeResource.Felled += OnFelled;
            ResourceNode.AnyDepletedBy += OnDepleted;
        }

        static Villager VillagerOf(GameObject go) => go != null ? go.GetComponent<Villager>() : null;

        static void OnFelled(TreeResource tree, StumpObject stump, GameObject instigator)
        {
            if (tree == null) return;
            var top = WorkCredit.Take(tree) ?? VillagerOf(instigator);
            var v = VillagerOf(instigator) ?? top;
            if (top != null)
            {
                top.GainXp(StatType.Woodcutting, tree.MaxHealth);
                top.CountTitle(TitleCounter.TreesCut);
            }
            if (v == null) return;
            var s = S;
            var map = MapData.Instance;
            var definition = tree.Definition;
            var area = tree.Area;
            v.Memory.felledDay = GameCalendar.Day;
            var wood = FirstDrop(definition, out int woodAmount);
            int extra = 0;
            // A sprout of a Forest Guardian gives more wood the first time
            if (tree.BonusWood > 0f) extra += Mathf.RoundToInt(woodAmount * tree.BonusWood);
            // Wood Pile (5)
            if (v.Stats.Has(StatType.Woodcutting, 5) && Dice.Chance(s.woodPileChance)) extra++;
            if (extra > 0 && wood != null && map != null)
                ItemDropper.Drop(new List<DropEntry> { new DropEntry(wood, extra) }, area, tree.transform.parent, map);
            // Sprouting (10 / 15 / 20)
            float chance = v.Stats.Has(StatType.Woodcutting, 20) ? s.sprout20 : v.Stats.Has(StatType.Woodcutting, 15) ? s.sprout15
                         : v.Stats.Has(StatType.Woodcutting, 10) ? s.sprout10 : 0f;
            if (stump != null && chance > 0f && Dice.Chance(chance))
            {
                bool guardian = v.Stats.Has(StatType.Woodcutting, 20);
                stump.BeginRegrow(s.sproutDays * 24f / (guardian ? 2f : 1f), guardian ? s.guardianFirstCutBonus : 0f);
                // The priest's healing light around the stump
                HealSparkles.Burst(new Rect(stump.GroundPoint.x - 0.5f, stump.GroundPoint.y - 0.1f, 1f, 0.8f), new Color(0.45f, 1f, 0.5f));
            }
            // Falling Giant (15): the falling tree hits the trees within 2 cells
            if (v.Stats.Has(StatType.Woodcutting, 15) && map != null)
            {
                int r = Mathf.CeilToInt(s.fallingGiantRadius);
                Nearby.Clear();
                map.CollectObjects(new RectInt(area.xMin - r, area.yMin - r, area.width + 2 * r, area.height + 2 * r), Nearby);
                foreach (var o in Nearby)
                {
                    if (!(o is TreeResource other) || other == tree || !other.CanBeHit) continue;
                    if (Vector2.Distance(other.GroundPoint, tree.GroundPoint) > s.fallingGiantRadius) continue;
                    other.ApplyHit(Mathf.Max(1, v.Stats.Get(StatType.Woodcutting)), instigator);
                }
            }
            // A scroll in the hollow of the tree
            KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.TreeHollow, tree.GroundPoint, 1f, v);
        }

        static void OnDepleted(ResourceNode node, GameObject instigator)
        {
            if (node == null || node is TreeResource || node is Building) return;
            var definition = node.Definition;
            var map = MapData.Instance;
            if (definition == null || map == null) return;
            var top = WorkCredit.Take(node);
            var v = VillagerOf(instigator) ?? top;
            var s = S;
            switch (definition.Kind)
            {
                case WorldObjectKind.Stone:
                case WorldObjectKind.GoldStone:
                {
                    if (top != null)
                    {
                        top.GainXp(StatType.Mining, node.MaxHealth);
                        top.CountTitle(TitleCounter.StonesBroken);
                    }
                    if (v == null) break;
                    var item = FirstDrop(definition, out int amount);
                    int extra = 0;
                    if (item != null && Dice.Chance(StatEffects.ExtraResourceChance(v))) extra++;
                    // Vein Eye (5): sometimes a vein: the stone gives twice its resources
                    if (item != null && v.Stats.Has(StatType.Mining, 5) && Dice.Chance(s.veinChance))
                    {
                        extra += amount;
                        Effects.Play(FxKind.Dust, node.GroundPoint, 0.8f, new Color(1f, 0.85f, 0.4f, 0.9f));
                    }
                    if (extra > 0) ItemDropper.Drop(new List<DropEntry> { new DropEntry(item, extra) }, node.Area, node.transform.parent, map);
                    // A hidden compartment under the stone (Mine Chief: twice as often)
                    float mult = v.Stats.Has(StatType.Mining, 10) ? 2f : 1f;
                    KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.UnderStone, node.GroundPoint, mult, v);
                    break;
                }
                case WorldObjectKind.Mushroom:
                case WorldObjectKind.Pumpkin:
                case WorldObjectKind.Bush:
                {
                    if (v == null) break;
                    int products = 0;
                    var extras = new List<DropEntry>();
                    float bonus = StatEffects.HarvestBonus(v);
                    if (definition.Drops != null)
                        foreach (var d in definition.Drops)
                        {
                            if (d == null || d.item == null || d.amount <= 0) continue;
                            products += d.amount;
                            int whole = Dice.RoundByChance(d.amount * bonus);
                            if (whole > 0)
                            {
                                extras.Add(new DropEntry(d.item, whole));
                                products += whole;
                            }
                        }
                    // Wild vegetables sometimes give a seed
                    var seed = CharacterSettings.Current.seed;
                    if (seed != null && definition.Kind != WorldObjectKind.Bush && Dice.Chance(WorldRules.Current.wildSeedChance)) extras.Add(new DropEntry(seed, 1));
                    if (extras.Count > 0) ItemDropper.Drop(extras, node.Area, node.transform.parent, map);
                    v.GainXp(StatType.Farming, s.harvestXpPerProduct * Mathf.Max(1, products));
                    v.CountTitle(TitleCounter.Harvests);
                    break;
                }
            }
        }

        static SpawnableDefinition FirstDrop(SpawnableDefinition definition, out int amount)
        {
            amount = 0;
            if (definition == null || definition.Drops == null) return null;
            foreach (var d in definition.Drops)
                if (d != null && d.item != null)
                {
                    amount = d.amount;
                    return d.item;
                }
            return null;
        }
    }
}
