using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Economy
{
    /// <summary>
    /// Mercenaries (Tüccarlar ve Ekonomi 3.6): soldiers in grey steel who come with the wandering merchant. The fee
    /// (3d20+30 gold) is paid up front for 3 days. They only fight and patrol, eat from the stores like soldiers, and
    /// break the contract after a whole hungry day. When it ends, d20 15+ and they offer three more days for the same
    /// fee. Their stats are rolled and grow like the villagers' (health never above 145, blows never above the damage
    /// cap); they are always hungrier (two more hours); no house, no school. A dead mercenary costs 2 reputation.
    /// </summary>
    public static class Mercenaries
    {
        public static readonly Color Steel = new Color(0.43f, 0.443f, 0.471f);
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hooked = false;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += OnMorning;
        }

        public static Villager Hire(Vector2 at)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null) return null;
            var roles = new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer };
            var role = roles[Dice.Range(0, roles.Length - 1)];
            var v = spawner.SpawnVillager(role, at, VillagerOrigin.Mercenary);
            if (v == null) return null;
            // rolled like a villager (SpawnVillager); the caps come with being hired
            v.UpdateMaxHealth(false);
            v.Memory.contractUntilDay = GameCalendar.Day + 3;
            v.Memory.contractFee = Dice.Roll(3, 20, 30);
            v.Memory.carriedGold = v.Memory.contractFee;
            v.Memory.renewalOffered = false;
            v.RefreshStateTints();
            return v;
        }

        static void OnMorning(int day)
        {
            foreach (var v in new List<Villager>(Villager.All))
            {
                if (v == null || v.IsDead || v.Origin != VillagerOrigin.Mercenary) continue;
                var m = v.Memory;
                // a whole hungry day: the contract is broken
                if (v.Needs.Satiety.current <= 0.01f) m.hungryDays++;
                else m.hungryDays = 0;
                if (m.hungryDays >= 1)
                {
                    RedMerchant.LeaveVillage(v);
                    continue;
                }
                if (day < m.contractUntilDay) continue;
                if (!m.renewalOffered && Dice.D20() >= 15)
                {
                    m.renewalOffered = true;
                    m.contractUntilDay = day + 1;
                    v.Say(PH.SymCoin, 1f, true);
                    continue;
                }
                RedMerchant.LeaveVillage(v);
            }
        }

        /// <summary>Pays the fee again for three more days (the offer lasts one day).</summary>
        public static bool Renew(Villager v)
        {
            if (v == null || v.Origin != VillagerOrigin.Mercenary || !v.Memory.renewalOffered) return false;
            var gold = KingOfNothing.World.MapData.Instance != null ? KingOfNothing.World.MapData.Instance.Gameplay.goldCoin : null;
            if (gold == null || !KingOfNothing.World.Buildings.Building.SpendFromTreasury(gold, v.Memory.contractFee)) return false;
            v.Memory.contractUntilDay = GameCalendar.Day + 3;
            v.Memory.renewalOffered = false;
            return true;
        }
    }
}
