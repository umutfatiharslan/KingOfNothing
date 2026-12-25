using System.Collections.Generic;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// The school (Okul, Barracks.png; Stat Tablosu 3.3): the player picks a stat for a villager (not a stat at 0, not
    /// Health or an innate stat). While training the villager does no work. Each finished training gives that stat a
    /// permanent +0.20 XP multiplier and half of the XP needed for the next level. Three trainings per stat, four for
    /// an aptitude stat; 5 / 10 / 15 / 15 days; the cost doubles every tier. Stray warriors and mercenaries cannot
    /// go to school; Healing only for priests, Music only for Ozan.
    /// </summary>
    public static class TrainingService
    {
        static StatSettings S => StatSettings.Current;

        public static bool IsSchool(Building b) => b != null && b.Type == BuildingType.School;

        public static List<StatType> StatsFor(Villager v)
        {
            var list = new List<StatType>();
            if (v == null) return list;
            foreach (var s in StatInfo.Improvable) list.Add(s);
            if (v.IsPriest) list.Add(StatType.Healing);
            if (v.IsBard) list.Add(StatType.MusicMastery);
            return list;
        }

        public static int MaxTrainings(Villager v, StatType stat) => v != null && v.HasAptitude(stat) ? S.maxTrainingsAptitude : S.maxTrainings;

        /// <summary>Cost of the next training of a stat: gold coins and materials, x2 every tier.</summary>
        public static List<DropEntry> Cost(Villager v, StatType stat)
        {
            var list = new List<DropEntry>();
            var c = S.CostOf(stat);
            int tier = v != null ? v.Stats.Trainings(stat) : 0;
            int mult = 1 << Mathf.Clamp(tier, 0, 3);
            var cs = CharacterSettings.Current;
            var gold = MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;
            if (gold != null && c.gold > 0) list.Add(new DropEntry(gold, c.gold * mult));
            if (cs.wood != null && c.wood > 0) list.Add(new DropEntry(cs.wood, c.wood * mult));
            if (cs.stone != null && c.stone > 0) list.Add(new DropEntry(cs.stone, c.stone * mult));
            var product = ProductOf(stat);
            if (product != null && c.product > 0) list.Add(new DropEntry(product, c.product * mult));
            return list;
        }

        static SpawnableDefinition ProductOf(StatType stat)
        {
            var c = CharacterSettings.Current;
            switch (stat)
            {
                case StatType.Farming: return c.vegetable != null ? c.vegetable : c.grain;
                case StatType.Hunting: return c.rawMeat;
                case StatType.Fishing: return c.rawFish;
                case StatType.Baking: return c.bread;
                default: return null;
            }
        }

        public static float HoursFor(Villager v, StatType stat) => S.TrainingDays(v != null ? v.Stats.Trainings(stat) : 0) * 24f;

        public static bool CanStart(Villager v, Building school, StatType stat, out string reason)
        {
            reason = null;
            if (v == null || !IsSchool(school) || !school.IsUsable) { reason = "Okul kullanılamıyor"; return false; }
            if (v.Origin == VillagerOrigin.StrayWarrior || v.Origin == VillagerOrigin.Mercenary) { reason = "Okula gitmez"; return false; }
            if (!StatsFor(v).Contains(stat)) { reason = "Bu stat okulda öğretilmez"; return false; }
            if (!v.Stats.CanDo(stat)) { reason = "Stat 0: hiç öğrenemez"; return false; }
            if (v.Stats.Base(stat) >= v.Stats.Cap(stat)) { reason = "Statın tavanında"; return false; }
            if (v.Stats.Trainings(stat) >= MaxTrainings(v, stat)) { reason = "Bütün eğitimleri bitti"; return false; }
            var p = v.Stats.Progress(stat);
            if (!p.trainingPaid && !HasCost(school, Cost(v, stat))) { reason = "Bedel okulun deposunda yok"; return false; }
            return true;
        }

        /// <summary>The school pays from its own store (not from the kingdom's); developer mode is free.</summary>
        static bool HasCost(Building school, List<DropEntry> cost)
        {
            if (Building.DevInfinite) return true;
            foreach (var c in cost)
                if (c != null && c.item != null && school.Inventory.Count(c.item) < c.amount) return false;
            return true;
        }

        static void PayFrom(Building school, List<DropEntry> cost)
        {
            if (Building.DevInfinite) return;
            foreach (var c in cost)
                if (c != null && c.item != null) school.Withdraw(c.item, c.amount);
        }

        /// <summary>Something of the cost is missing in the school but lies in the kingdom's stores: haulers can bring it.</summary>
        public static bool CanRequest(Villager v, Building school, StatType stat)
        {
            if (v == null || !IsSchool(school) || !school.IsUsable || v.Stats.Progress(stat).trainingPaid) return false;
            foreach (var c in Cost(v, stat))
            {
                int missing = c.amount - school.Inventory.Count(c.item);
                if (missing > school.Requested(c.item) && Building.TreasuryCount(c.item) > 0) return true;
            }
            return false;
        }

        /// <summary>Asks the haulers (Efficiency) to bring what is missing for the training into the school's store.</summary>
        public static void RequestCost(Villager v, Building school, StatType stat)
        {
            foreach (var c in Cost(v, stat))
            {
                int missing = c.amount - school.Inventory.Count(c.item);
                if (missing > school.Requested(c.item)) school.Request(c.item, missing);
            }
        }

        /// <summary>Starts (or continues) a training: the cost is paid from the school's own store the first time.</summary>
        public static bool Start(Villager v, Building school, StatType stat)
        {
            if (!CanStart(v, school, stat, out _)) return false;
            var p = v.Stats.Progress(stat);
            if (!p.trainingPaid)
            {
                PayFrom(school, Cost(v, stat));
                p.trainingPaid = true;
                p.trainingHours = 0f;
            }
            v.Training.Start(school.Uid, stat);
            return true;
        }

        public static void Stop(Villager v)
        {
            if (v == null) return;
            v.Training.Stop();
        }

        public static Building SchoolOf(Villager v)
        {
            var map = MapData.Instance;
            var t = v != null ? v.Training : null;
            return map != null && t != null && t.buildingUid > 0 ? map.FindObject(t.buildingUid) as Building : null;
        }

        public static bool Eligible(Villager v, out string reason)
        {
            reason = null;
            var t = v.Training;
            if (!t.active) { reason = "Eğitim yok"; return false; }
            var b = SchoolOf(v);
            if (b == null || !b.IsUsable) { reason = "Okul yok"; t.Stop(); return false; }
            var stats = v.Stats;
            if (!stats.CanDo(t.stat) || stats.Base(t.stat) >= stats.Cap(t.stat) || stats.Trainings(t.stat) >= MaxTrainings(v, t.stat))
            {
                reason = "Öğrenecek bir şey kalmadı";
                t.Stop();
                return false;
            }
            return true;
        }

        /// <summary>Training hours inside the school. Returns true when the training was finished now.</summary>
        public static bool Tick(Villager v, float hours)
        {
            var t = v.Training;
            var p = v.Stats.Progress(t.stat);
            p.trainingHours += hours;
            if (p.trainingHours < HoursFor(v, t.stat)) return false;
            Complete(v, p);
            return true;
        }

        /// <summary>Finishes a training: +1 tier (+0.20 XP multiplier for good) and half of the XP to the next level.</summary>
        public static void Complete(Villager v, StatProgress p)
        {
            int level = p.level;
            p.trainings++;
            p.trainingHours = 0f;
            p.trainingPaid = false;
            v.Training.Stop();
            v.Training.carefulUntil = GameClock.Now + 1f;
            v.Stats.AddXp(p.type, S.XpToNext(level) * S.trainingXpShare, S.XpToNext);
            v.AddJournal(JournalLines.TrainingDone);
            v.Say(KingOfNothing.Visuals.PH.SymBook, 0.5f);
        }

        /// <summary>Developer tool: finishes the running training at once.</summary>
        public static void FinishNow(Villager v, StatType stat)
        {
            if (v == null) return;
            Complete(v, v.Stats.Progress(stat));
        }
    }
}
