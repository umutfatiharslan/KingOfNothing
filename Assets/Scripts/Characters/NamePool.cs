using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>Pool of names for new villagers.</summary>
    [CreateAssetMenu(fileName = "NamePool", menuName = "King of Nothing/Characters/Name Pool")]
    public class NamePool : ScriptableObject
    {
        [SerializeField] List<string> names = new List<string>
        {
            "Aldric", "Bram", "Cedric", "Edda", "Fenna", "Gareth", "Hilda", "Ivo", "Jorund", "Kara",
            "Leofric", "Mabel", "Nils", "Odette", "Percival", "Quill", "Rowena", "Sten", "Tilda", "Ulric",
        };

        public string PickRandom() => names.Count > 0 ? names[UnityEngine.Random.Range(0, names.Count)] : "Villager";

        /// <summary>A name nobody in <paramref name="taken"/> carries: a free one from the pool at random, else a pool
        /// name with the next free number ("Tilda II", "Tilda III"...).</summary>
        public string PickUnused(ICollection<string> taken)
        {
            if (names.Count == 0) return "Villager";
            var free = new List<string>();
            foreach (var n in names) if (!taken.Contains(n)) free.Add(n);
            if (free.Count > 0) return free[UnityEngine.Random.Range(0, free.Count)];
            string root = PickRandom();
            for (int i = 2; ; i++)
            {
                string candidate = root + " " + Roman(i);
                if (!taken.Contains(candidate)) return candidate;
            }
        }

        static string Roman(int n)
        {
            string[] r = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
            return n < r.Length ? r[n] : n.ToString();
        }

#if UNITY_EDITOR
        public void EditorSetNames(List<string> newNames) => names = newNames;
#endif
    }
}
