using System;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Economy;
using KingOfNothing.Special;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// The Event Calendar (Zaman 3.13): the first arrival of every event is rolled when the world begins, the next one
    /// when the event ends; an event comes at 06:00 of its day and waits while it cannot come (another merchant is in
    /// the village, the knight sulks...). Smiling Knight 3d10+5 / 2d6+12, Wandering Merchant 2d4+3 / 2d4+3, Red Merchant
    /// 2d6+8 / 2d6+6, Slave Merchants 3d6+6 / 2d6+8, Roadside Trust 6d8+8 / 3d10+11. The Oldest Tale, the Sheep's Pleas, the Night Lantern, White
    /// Winter and migration keep their own dice. Every morning the village's mood is recorded (Ozan) and the slaves'
    /// revolt is checked.
    /// </summary>
    public static class EventCalendar
    {
        [Serializable]
        class State
        {
            public bool started;
            public int knight = -1, merchant = -1, red = -1, trust = -1, slaver = -1;
            public bool merchantHere, redHere, trustHere, slaverHere;
        }

        static State st = new State();
        static bool hooked;
        static WorldRules R => WorldRules.Current;

        public static int NextKnight => st.knight;
        public static int NextMerchant => st.merchant;
        public static int NextRedMerchant => st.red;
        public static int NextRoadsideTrust => st.trust;
        public static int NextSlaveMerchant => st.slaver;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += OnMorning;
            SmilingKnight.Departed += () =>
            {
                int day = GameCalendar.Day;
                st.knight = Mathf.Max(day + Mathf.Max(1, R.smilingKnightRepeat.Roll()), SmilingKnight.SulkUntilDay);
            };
            CharacterSave.Saving += data => data.Set("events", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("events");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            };
            CharacterSave.NewGameStarted += () => st = new State();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
        }

        /// <summary>The world begins: the first arrivals are rolled.</summary>
        public static void StartNew()
        {
            int day = GameCalendar.Day;
            var r = R;
            st = new State
            {
                started = true,
                knight = day + Mathf.Max(1, r.smilingKnightFirst.Roll()),
                merchant = day + Mathf.Max(1, r.merchantFirst.Roll()),
                red = day + Mathf.Max(1, r.redMerchantFirst.Roll()),
                trust = day + Mathf.Max(1, r.roadsideTrustFirst.Roll()),
                slaver = day + Mathf.Max(1, r.slaveMerchantFirst.Roll()),
            };
        }

        static void OnMorning(int day)
        {
            RecordMood();
            RedMerchant.MorningCheck();
            if (!st.started) StartNew();
            var r = R;

            // Departures: the repeat dice
            if ((st.merchantHere || st.redHere || st.slaverHere) && Merchant.Current == null)
            {
                if (st.merchantHere) st.merchant = day + Mathf.Max(1, r.merchantRepeat.Roll());
                if (st.redHere) st.red = day + Mathf.Max(1, r.redMerchantRepeat.Roll());
                if (st.slaverHere) st.slaver = day + Mathf.Max(1, r.slaveMerchantRepeat.Roll());
                st.merchantHere = st.redHere = st.slaverHere = false;
            }
            // an older save without the slave merchants
            if (st.slaver < 0) st.slaver = day + Mathf.Max(1, r.slaveMerchantFirst.Roll());
            if (st.trustHere && !RoadsideTrust.Active)
            {
                st.trustHere = false;
                st.trust = day + Mathf.Max(1, r.roadsideTrustRepeat.Roll());
            }

            // Arrivals (one merchant at a time; they wait)
            if (day >= st.merchant && Merchant.Current == null)
            {
                if (Reputation.MerchantsSkip) st.merchant = day + Mathf.Max(1, r.merchantRepeat.Roll());
                else
                {
                    Merchant.Spawn(MerchantKind.Travelling);
                    st.merchantHere = true;
                }
            }
            if (day >= st.red && Merchant.Current == null)
            {
                if (RedMerchant.Banned) st.red = int.MaxValue;
                else if (RedMerchant.Arrive() != null) st.redHere = true;
            }
            if (day >= st.slaver && Merchant.Current == null)
            {
                if (Reputation.MerchantsSkip) st.slaver = day + Mathf.Max(1, r.slaveMerchantRepeat.Roll());
                else if (Merchant.ArriveSlaver() != null) st.slaverHere = true;
            }
            if (day >= st.knight && !SmilingKnight.IsPresent && day >= SmilingKnight.SulkUntilDay)
            {
                if (SmilingKnight.Arrive()) st.knight = int.MaxValue;
            }
            if (day >= st.trust && !st.trustHere && !RoadsideTrust.Active)
            {
                RoadsideTrust.Arrive();
                st.trustHere = true;
            }
        }

        static void RecordMood()
        {
            float sum = 0f;
            int n = 0;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead) continue;
                sum += v.MoodShare;
                n++;
            }
            if (n > 0) GameSession.RecordDailyMood(sum / n);
        }
    }
}
