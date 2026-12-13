using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>Mood bands as shares of the mood cap (Köylüler 3.1).</summary>
    public enum MoodBand
    {
        /// <summary>Below 10%: refuses half of the orders, leaves work and sits.</summary>
        Collapse,
        /// <summary>Below 25%: works x0.9.</summary>
        Critical,
        /// <summary>Below 40%.</summary>
        Low,
        /// <summary>40% - 60%.</summary>
        Golden,
        /// <summary>60% - 80%.</summary>
        Normal,
        /// <summary>80% and above: walks fast and upright, hums while working.</summary>
        High,
    }

    /// <summary>Kinds of standing mood effects ("passive"): their total is capped at -15 / +15.</summary>
    public enum MoodPassive
    {
        Homeless,
        Rain,
        Bondage,
        SlavesInVillage,
        Prayer,
        Song,
        Celebration,
    }

    /// <summary>
    /// The mood of a villager: an accumulated value (hourly flows and events, each multiplied by N for negative and
    /// P for positive changes) plus standing passive effects (total capped at ±15). The cap is 40 + 3 x Mood Cap
    /// stat, changed by the First Death's Scream and the Witness of Silence title; never below 20.
    /// </summary>
    [Serializable]
    public class MoodState
    {
        public float value = 35f;
        [Tooltip("Permanent change of the cap (First Death's Scream: -10).")]
        public float capDelta;
        [Tooltip("Hours slept today (sleep gives mood for at most 8 hours a day).")]
        public float sleepHoursToday;

        [NonSerialized] readonly Dictionary<MoodPassive, float> passives = new Dictionary<MoodPassive, float>();

        public const float PassiveCap = 15f;
        public const float MinCap = 20f;

        public float PassiveSum
        {
            get
            {
                float sum = 0f;
                foreach (var p in passives.Values) sum += p;
                return Mathf.Clamp(sum, -PassiveCap, PassiveCap);
            }
        }

        public void SetPassive(MoodPassive kind, float amount)
        {
            if (Mathf.Approximately(amount, 0f)) passives.Remove(kind);
            else passives[kind] = amount;
        }

        public float Passive(MoodPassive kind) => passives.TryGetValue(kind, out var v) ? v : 0f;

        public float Effective(float cap) => Mathf.Clamp(value + PassiveSum, 0f, cap);

        public static MoodBand BandOf(float share)
        {
            if (share < 0.10f) return MoodBand.Collapse;
            if (share < 0.25f) return MoodBand.Critical;
            if (share < 0.40f) return MoodBand.Low;
            if (share < 0.60f) return MoodBand.Golden;
            if (share < 0.80f) return MoodBand.Normal;
            return MoodBand.High;
        }

        public static string BandName(MoodBand band)
        {
            switch (band)
            {
                case MoodBand.Collapse: return "Çöküş";
                case MoodBand.Critical: return "Kritik";
                case MoodBand.Low: return "Düşük";
                case MoodBand.Golden: return "Altın Orta";
                case MoodBand.Normal: return "İyi";
                default: return "Yüksek";
            }
        }

        public static string PassiveName(MoodPassive kind)
        {
            switch (kind)
            {
                case MoodPassive.Homeless: return "Evsizlik";
                case MoodPassive.Rain: return "Yağmur";
                case MoodPassive.Bondage: return "Esaret";
                case MoodPassive.SlavesInVillage: return "Köydeki köleler";
                case MoodPassive.Prayer: return "Dua";
                case MoodPassive.Song: return "Ozan'ın ezgisi";
                default: return "Kutlama";
            }
        }

        public IEnumerable<KeyValuePair<MoodPassive, float>> Passives => passives;
    }
}
