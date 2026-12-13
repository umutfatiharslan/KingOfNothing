using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public enum TitleType
    {
        None = 0,
        LordOfAxes = 1,
        ChildOfMountains = 2,
        HeirOfAbundance = 3,
        EyesOfTheWild = 4,
        SageOfTheDepths = 5,
        KingOfBreads = 6,
        ArchitectOfKingdoms = 7,
        ShieldOfComrades = 8,
        EndOfWalls = 9,
        BornFromAshes = 10,
        KeeperOfLife = 11,
        WitnessOfSilence = 12,
        Kinslayer = 13,
        Deserter = 14,
    }

    /// <summary>Counters that earn titles.</summary>
    public enum TitleCounter
    {
        TreesCut,
        StonesBroken,
        Harvests,
        AnimalsHunted,
        FishCaught,
        BreadBaked,
        MeatCooked,
        FishCooked,
        HearthMeatCooked,
        BuildingsBuilt,
        HitsTaken,
        EnemyStructures,
        Heals,
        Flights,
    }

    public sealed class TitleInfo
    {
        public TitleType Type;
        public string Name;
        public string Effect;
        public string HowEarned;
        public StatType? LaborStat;
        public bool Bad;
        public bool Removable = true;
    }

    /// <summary>Titles of the Köylüler document (text next to the name; one worn, the list is kept forever).</summary>
    public static class Titles
    {
        static readonly Dictionary<TitleType, TitleInfo> table = new Dictionary<TitleType, TitleInfo>
        {
            [TitleType.LordOfAxes] = new TitleInfo { Type = TitleType.LordOfAxes, Name = "Baltaların Hükümdarı", HowEarned = "100 ağaç kes", Effect = "Odunculuk XP +0,15", LaborStat = StatType.Woodcutting },
            [TitleType.ChildOfMountains] = new TitleInfo { Type = TitleType.ChildOfMountains, Name = "Dağların Çocuğu", HowEarned = "100 taş kır", Effect = "Madencilik XP +0,15", LaborStat = StatType.Mining },
            [TitleType.HeirOfAbundance] = new TitleInfo { Type = TitleType.HeirOfAbundance, Name = "Bereketin Varisi", HowEarned = "100 hasat topla", Effect = "Çiftçilik XP +0,15", LaborStat = StatType.Farming },
            [TitleType.EyesOfTheWild] = new TitleInfo { Type = TitleType.EyesOfTheWild, Name = "Yabanın Gözleri", HowEarned = "100 hayvan avla", Effect = "Avcılık XP +0,15", LaborStat = StatType.Hunting },
            [TitleType.SageOfTheDepths] = new TitleInfo { Type = TitleType.SageOfTheDepths, Name = "Derinliklerin Bilgesi", HowEarned = "100 balık tut", Effect = "Balıkçılık XP +0,15", LaborStat = StatType.Fishing },
            [TitleType.KingOfBreads] = new TitleInfo { Type = TitleType.KingOfBreads, Name = "Ekmeklerin ve Pastaların Kralı", HowEarned = "Her türden 100 yemek pişir", Effect = "Fırıncılık XP +0,15", LaborStat = StatType.Baking },
            [TitleType.ArchitectOfKingdoms] = new TitleInfo { Type = TitleType.ArchitectOfKingdoms, Name = "Krallıkların Mimarı", HowEarned = "20 bina inşa et", Effect = "İnşaatçı XP +0,15", LaborStat = StatType.Building },
            [TitleType.ShieldOfComrades] = new TitleInfo { Type = TitleType.ShieldOfComrades, Name = "Yoldaşlarının Siperi", HowEarned = "100 darbe al ya da blokla", Effect = "Alınan hasar −%5" },
            [TitleType.EndOfWalls] = new TitleInfo { Type = TitleType.EndOfWalls, Name = "Duvarların Sonu", HowEarned = "5 düşman yapısı yık", Effect = "Binalara verilen hasar +%10" },
            [TitleType.BornFromAshes] = new TitleInfo { Type = TitleType.BornFromAshes, Name = "Küllerden Doğan", HowEarned = "1 canla kurtul", Effect = "Her gün +5 can" },
            [TitleType.KeeperOfLife] = new TitleInfo { Type = TitleType.KeeperOfLife, Name = "Yaşamın Muhafızı", HowEarned = "20 kez bir köylüyü iyileştir", Effect = "İyileştirme etkisi +%10" },
            [TitleType.WitnessOfSilence] = new TitleInfo { Type = TitleType.WitnessOfSilence, Name = "Sessizliğin Tanığı", HowEarned = "İlk Ölümün Çığlığı'ndan sağ dön", Effect = "Bütün geliştirilebilir statlarda XP +0,05; bedeli ruh hali tavanı −20, olumsuz olaylar x1,2, olumlu olaylar x0,8" },
            [TitleType.Kinslayer] = new TitleInfo { Type = TitleType.Kinslayer, Name = "Kardeş Katili", HowEarned = "Bir köylüyü öldür", Effect = "3 hücre içindeki köylüler saatte ruh hali kaybeder; kaldırılamaz", Bad = true, Removable = false },
            [TitleType.Deserter] = new TitleInfo { Type = TitleType.Deserter, Name = "Kaçak", HowEarned = "5 kez savaştan kaç", Effect = "Savaştan kaçma ihtimali +%5", Bad = true },
        };

        public static TitleInfo Info(TitleType type) => table.TryGetValue(type, out var t) ? t : null;

        public static string Name(TitleType type) => Info(type)?.Name ?? "";

        public static IEnumerable<TitleInfo> All => table.Values;

        /// <summary>The labour title of a stat (XP +0.15 in it while worn).</summary>
        public static TitleType LaborTitleOf(StatType stat)
        {
            foreach (var t in table.Values) if (t.LaborStat == stat) return t.Type;
            return TitleType.None;
        }
    }

    /// <summary>Titles of one villager: counters, the earned list and the worn title.</summary>
    [Serializable]
    public class TitleState
    {
        public int active;
        public List<int> earned = new List<int>();
        public List<int> counters = new List<int>();

        public TitleType Active => (TitleType)active;

        public bool Has(TitleType t) => earned.Contains((int)t);

        /// <summary>Is this title worn (its effect works only while worn; Kinslayer always works)?</summary>
        public bool Wears(TitleType t) => active == (int)t || (t == TitleType.Kinslayer && Has(t));

        public int Count(TitleCounter c)
        {
            int i = (int)c;
            return i < counters.Count ? counters[i] : 0;
        }

        public int Add(TitleCounter c, int amount = 1)
        {
            int i = (int)c;
            while (counters.Count <= i) counters.Add(0);
            counters[i] += amount;
            return counters[i];
        }

        /// <summary>Adds the title to the list; returns true if it is new (the first one is worn at once).</summary>
        public bool Earn(TitleType t)
        {
            if (t == TitleType.None || Has(t)) return false;
            earned.Add((int)t);
            var info = Titles.Info(t);
            if (active == 0 || (info != null && !info.Removable)) active = (int)t;
            return true;
        }

        public bool Wear(TitleType t)
        {
            if (t != TitleType.None && !Has(t)) return false;
            var current = Titles.Info(Active);
            if (current != null && !current.Removable) return false;
            active = (int)t;
            return true;
        }
    }
}
