using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Core
{
    /// <summary>
    /// A dice expression such as "3d10+5" (count, sides, flat bonus). Values of characters, creatures and objects
    /// are rolled once with it and stored; chance dice (hit, crit, saves, events) are rolled every time.
    /// </summary>
    [Serializable]
    public struct DiceSpec
    {
        [Min(0)] public int count;
        [Min(1)] public int sides;
        public int bonus;

        public DiceSpec(int count, int sides, int bonus = 0)
        {
            this.count = count;
            this.sides = Mathf.Max(1, sides);
            this.bonus = bonus;
        }

        /// <summary>Average of the expression: X * (Y + 1) / 2 + Z.</summary>
        public float Average => count * (Mathf.Max(1, sides) + 1) / 2f + bonus;
        public int Min => count + bonus;
        public int Max => count * Mathf.Max(1, sides) + bonus;
        public bool IsEmpty => count <= 0 && bonus == 0;

        public int Roll(System.Random rng = null) => Dice.Roll(count, sides, bonus, rng);

        /// <summary>The same dice with extra dice of the same kind (spring goblins, level steps).</summary>
        public DiceSpec WithExtraDice(int extra) => new DiceSpec(Mathf.Max(0, count + extra), sides, bonus);

        public DiceSpec WithBonus(int extra) => new DiceSpec(count, sides, bonus + extra);

        public override string ToString()
        {
            if (count <= 0) return bonus.ToString();
            string s = count + "d" + sides;
            if (bonus > 0) s += "+" + bonus;
            else if (bonus < 0) s += bonus.ToString();
            return s;
        }

        /// <summary>Reads "3d10+5", "2d6-1", "1d20", "7" (invalid text gives 0).</summary>
        public static DiceSpec Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return default;
            text = text.Replace(" ", "").ToLowerInvariant();
            int d = text.IndexOf('d');
            if (d < 0) return int.TryParse(text, out int flat) ? new DiceSpec(0, 1, flat) : default;
            int.TryParse(d == 0 ? "1" : text.Substring(0, d), out int count);
            string rest = text.Substring(d + 1);
            int sign = rest.IndexOfAny(new[] { '+', '-' });
            int sides, bonus = 0;
            if (sign < 0) int.TryParse(rest, out sides);
            else
            {
                int.TryParse(rest.Substring(0, sign), out sides);
                int.TryParse(rest.Substring(sign), out bonus);
            }
            return new DiceSpec(count, Mathf.Max(1, sides), bonus);
        }
    }

    /// <summary>Dice and chance helpers. A System.Random can be passed for seeded rolls (world creation).</summary>
    public static class Dice
    {
        public static int Range(int minInclusive, int maxInclusive, System.Random rng = null)
        {
            if (maxInclusive < minInclusive) return minInclusive;
            return rng != null ? rng.Next(minInclusive, maxInclusive + 1) : UnityEngine.Random.Range(minInclusive, maxInclusive + 1);
        }

        public static float Value(System.Random rng = null) => rng != null ? (float)rng.NextDouble() : UnityEngine.Random.value;

        public static float Range(float min, float max, System.Random rng = null) => min + (max - min) * Value(rng);

        public static int Roll(int count, int sides, int bonus = 0, System.Random rng = null)
        {
            int total = bonus;
            sides = Mathf.Max(1, sides);
            for (int i = 0; i < count; i++) total += Range(1, sides, rng);
            return total;
        }

        public static int Roll(string notation, System.Random rng = null) => DiceSpec.Parse(notation).Roll(rng);

        public static int D20(System.Random rng = null) => Range(1, 20, rng);

        /// <summary>d20 with advantage (higher of two) or disadvantage (lower of two); both cancel out.</summary>
        public static int D20(bool advantage, bool disadvantage, System.Random rng = null)
        {
            if (advantage == disadvantage) return D20(rng);
            int a = D20(rng), b = D20(rng);
            return advantage ? Mathf.Max(a, b) : Mathf.Min(a, b);
        }

        /// <summary>True with the given probability (0..1).</summary>
        public static bool Chance(float probability, System.Random rng = null) => probability > 0f && Value(rng) < probability;

        public static bool Percent(float percent, System.Random rng = null) => Chance(percent / 100f, rng);

        public static float Average(int count, int sides, int bonus = 0) => count * (sides + 1) / 2f + bonus;

        public static T Pick<T>(IList<T> list, System.Random rng = null) =>
            list == null || list.Count == 0 ? default : list[Range(0, list.Count - 1, rng)];

        /// <summary>Index chosen by weights (non-positive weights never win). -1 when every weight is 0.</summary>
        public static int Weighted(IList<float> weights, System.Random rng = null)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++) if (weights[i] > 0f) total += weights[i];
            if (total <= 0f) return -1;
            float r = Value(rng) * total;
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0f) continue;
                if (r < weights[i]) return i;
                r -= weights[i];
            }
            return weights.Count - 1;
        }

        public static void Shuffle<T>(IList<T> list, System.Random rng = null)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i, rng);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Rounds a fractional amount up by chance ("10.4 products" = 10, or 11 with 40%).</summary>
        public static int RoundByChance(float value, System.Random rng = null)
        {
            int whole = Mathf.FloorToInt(value);
            return whole + (Value(rng) < value - whole ? 1 : 0);
        }

        /// <summary>Roman numerals I..XX for levels and training tiers.</summary>
        public static string Roman(int n)
        {
            string[] r = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
            if (n <= 0) return "";
            if (n <= 10) return r[n];
            if (n <= 20) return "X" + r[n - 10];
            return n.ToString();
        }
    }
}
