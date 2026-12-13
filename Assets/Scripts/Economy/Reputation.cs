using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using UnityEngine;

namespace KingOfNothing.Economy
{
    /// <summary>
    /// The kingdom's reputation with the merchants (Tüccarlar ve Ekonomi 3.3): 0-100, starting at 50. It changes the
    /// prices (merchant sells / buys): 0-19 x1.3 / x0.7, 20-39 x1.15 / x0.85, 40-59 x1, 60-79 x0.9 / x1.1, 80-100 x0.8 /
    /// x1.2. Below 20 merchants skip a visit. The exact value is only in the Archive's economy page.
    /// </summary>
    public static class Reputation
    {
        [Serializable]
        class State
        {
            public float value = 50f;
            public List<string> log = new List<string>();
        }

        static State st = new State();
        static bool hooked;

        public static float Value => st.value;
        public static IReadOnlyList<string> Log => st.log;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("reputation", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("reputation");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            };
            CharacterSave.NewGameStarted += () => st = new State();
            KingOfNothing.Interaction.ArchiveWindow.EconomyLines = Lines;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
        }

        public static void Change(float delta, string reason)
        {
            st.value = Mathf.Clamp(st.value + delta, 0f, 100f);
            if (!string.IsNullOrEmpty(reason))
            {
                st.log.Add($"{(delta >= 0 ? "+" : "")}{delta:0} {reason}");
                if (st.log.Count > 20) st.log.RemoveAt(0);
            }
        }

        /// <summary>Price multiplier of what the merchant sells.</summary>
        public static float SellMultiplier
        {
            get
            {
                float v = st.value;
                return v < 20f ? 1.3f : v < 40f ? 1.15f : v < 60f ? 1f : v < 80f ? 0.9f : 0.8f;
            }
        }

        /// <summary>Price multiplier of what the merchant buys from the kingdom.</summary>
        public static float BuyMultiplier
        {
            get
            {
                float v = st.value;
                return v < 20f ? 0.7f : v < 40f ? 0.85f : v < 60f ? 1f : v < 80f ? 1.1f : 1.2f;
            }
        }

        public static bool MerchantsSkip => st.value < 20f;

        static List<string> Lines()
        {
            var lines = new List<string> { $"İtibar: {Mathf.RoundToInt(st.value)} / 100", $"Tüccarın fiyatları x{SellMultiplier:0.00}, aldığı mallar x{BuyMultiplier:0.00}" };
            for (int i = st.log.Count - 1; i >= 0; i--) lines.Add(st.log[i]);
            return lines;
        }
    }
}
