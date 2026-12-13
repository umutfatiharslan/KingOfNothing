using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// The half-transformed (Yarı Dönüşmüş) join the kingdom when their master dies (the Mother for the lake ones, the
    /// camp leader for the camp ones): they drop their swords and become villagers with the Wound of Transformation
    /// (Goblinler): max HP 45 + 5 x Health - (1d21-1); walk and work x0.8; 1d3+1 random improvable stats get a cap
    /// of 20 - (1d11-1). The greenish skin stays.
    /// </summary>
    public static class GoblinConversions
    {
        public static Villager JoinKingdom(Goblin g)
        {
            if (g == null || g.IsDead) return null;
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null) return null;
            var at = g.GroundPoint;
            g.Despawn();
            var v = spawner.SpawnVillager(VillagerRole.Villager, at, VillagerOrigin.Free);
            if (v == null) return null;
            var caps = new Dictionary<StatType, int>();
            var pool = new List<StatType>();
            foreach (var s in StatInfo.Improvable) if (s != StatType.Healing && s != StatType.MusicMastery) pool.Add(s);
            Dice.Shuffle(pool);
            int count = Dice.Roll(1, 3, 1);
            for (int i = 0; i < count && i < pool.Count; i++) caps[pool[i]] = 20 - (Dice.Range(1, 11) - 1);
            v.ApplyWound(Dice.Range(1, 21) - 1, caps);
            // a level above the cap is clipped
            foreach (var c in caps) if (v.Stats.Base(c.Key) > c.Value) v.Stats.Set(c.Key, c.Value);
            v.AddJournal(JournalLines.HalfTransformedJoined);
            v.RefreshStateTints();
            return v;
        }
    }
}
