using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Interaction;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Economy
{
    /// <summary>
    /// Roadside Trust (Yoldaki Emanet; Tüccarlar ve Ekonomi 3.5): a merchant asks the kingdom to protect a caravan
    /// (1d4+4 people sharing 8d100 health, slow) or an important person (10d6+15 health) on the way to a place 10d10+35
    /// cells away. The kingdom sends whoever it wants as guards (the dead do not come back); goblins notice the convoy
    /// more. Arrived whole: the full reward and +10 reputation; below half its health: +5 and a smaller thanks;
    /// destroyed: -10. The rewards (one to choose): a permanent discount, the merchants' goodwill, a treasure, a rare
    /// find.
    /// </summary>
    public class RoadsideTrust : MonoBehaviour
    {
        [Serializable]
        class State
        {
            public float discount = 1f;
            public int patienceBonus;
            public int bargainBonus;
        }

        const int WindowId = 0x524F41;
        static State st = new State();
        static bool hooked;
        static RoadsideTrust instance;

        /// <summary>A request, an escort or its reward is going on.</summary>
        public static bool Active => instance != null && instance.phase != Phase.None;
        public static int PatienceBonus => st.patienceBonus;
        public static int BargainBonus => st.bargainBonus;
        public static float DiscountFor(Merchant m) => m != null && m.IsRed ? 1f : st.discount;

        enum Phase
        {
            None,
            Offer,
            Underway,
            Reward,
        }

        Phase phase;
        bool caravan;
        float pool, poolMax;
        readonly List<NpcFigure> people = new List<NpcFigure>();
        Vector2 target;
        bool half;
        Rect rect = new Rect(0f, 0f, 460f, 10f);
        string treasureText, rareText;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("roadsideTrust", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("roadsideTrust");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            };
            CharacterSave.NewGameStarted += () => st = new State();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            instance = null;
        }

        /// <summary>The event comes (event calendar): the request is shown; the game pauses until it is answered.</summary>
        public static void Arrive()
        {
            if (instance != null && instance.phase != Phase.None) return;
            if (instance == null) instance = new GameObject("Roadside Trust").AddComponent<RoadsideTrust>();
            instance.caravan = Dice.Chance(0.5f);
            instance.phase = Phase.Offer;
            instance.rect.height = 10f;
            TimeControl.Pause(instance);
        }

        void Accept()
        {
            TimeControl.Resume(this);
            var center = Settlement.Center;
            var start = center + UnityEngine.Random.insideUnitCircle.normalized * 8f;
            var map = MapData.Instance;
            target = start + UnityEngine.Random.insideUnitCircle.normalized * Dice.Roll(10, 10, 35);
            if (map != null)
                for (int i = 0; i < 20; i++)
                {
                    var t = start + UnityEngine.Random.insideUnitCircle.normalized * Dice.Roll(10, 10, 35);
                    var c = MapData.WorldToCell(t);
                    if (!map.InBounds(c) || !map.IsLand(c) || !map.IsWalkable(c)) continue;
                    target = t;
                    break;
                }
            Archive.Mark("Emanetin Varacağı Yer", target);
            people.Clear();
            if (caravan)
            {
                poolMax = pool = Dice.Roll(8, 100, 0);
                int n = Dice.Roll(1, 4, 4);
                for (int i = 0; i < n; i++)
                {
                    var f = NpcFigure.Create("Kervan", PH.Traveller, start + new Vector2(i * 0.7f, 0f), poolMax);
                    f.Speed = 2.4f * 0.6f;
                    f.SharedHealth = () => pool;
                    f.SharedDamage = d => pool = Mathf.Max(0f, pool - d);
                    people.Add(f);
                }
            }
            else
            {
                poolMax = pool = Dice.Roll(10, 6, 15);
                var f = NpcFigure.Create("Önemli Kişi", PH.Traveller, start, poolMax);
                f.Speed = 2.4f * 0.9f;
                f.SharedHealth = () => pool;
                f.SharedDamage = d => pool = Mathf.Max(0f, pool - d);
                people.Add(f);
            }
            phase = Phase.Underway;
        }

        void Decline()
        {
            TimeControl.Resume(this);
            phase = Phase.None;
        }

        void Update()
        {
            if (phase != Phase.Underway) return;
            people.RemoveAll(p => p == null);
            if (pool <= 0f || people.Count == 0)
            {
                foreach (var p in people) if (p != null) p.Leave();
                people.Clear();
                Reputation.Change(-10f, "Yoldaki Emanet korunamadı");
                phase = Phase.None;
                return;
            }
            // they walk on (and stop while goblins are right next to them; they never fight)
            bool arrived = true;
            for (int i = 0; i < people.Count; i++)
            {
                var p = people[i];
                var goal = target + new Vector2(i * 0.7f, 0f);
                if ((p.GroundPoint - goal).sqrMagnitude > 4f)
                {
                    arrived = false;
                    if (!p.IsMoving || (Time.frameCount + i) % 120 == 0)
                    {
                        var step = p.GroundPoint + (goal - p.GroundPoint).normalized * Mathf.Min(6f, Vector2.Distance(p.GroundPoint, goal));
                        p.MoveTo(step);
                    }
                }
            }
            if (!arrived) return;
            half = pool < poolMax * 0.5f;
            Reputation.Change(half ? 5f : 10f, "Yoldaki Emanet ulaştı");
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && (v.GroundPoint - target).sqrMagnitude < 144f) v.AddJournal(JournalLines.EscortThanks);
            foreach (var p in people) if (p != null) p.Leave();
            people.Clear();
            RollRewards();
            phase = Phase.Reward;
            rect.height = 10f;
            TimeControl.Pause(this);
        }

        int treasureKind, treasureAmount, rareKind;

        void RollRewards()
        {
            treasureKind = Dice.Range(0, 2);
            treasureAmount = treasureKind == 0 ? Dice.Roll(3, 100, 150) : treasureKind == 1 ? Dice.Roll(4, 20, 38) : Dice.Roll(6, 20, 57);
            if (half) treasureAmount /= 2;
            treasureText = treasureKind == 0 ? $"{treasureAmount} altın" : treasureKind == 1 ? $"{treasureAmount} yiyecek" : $"{treasureAmount} odun ya da taş";
            rareKind = Dice.Range(0, 2);
            rareText = rareKind == 0 ? "bir Kadim Yazıt" : rareKind == 1 ? "mühürlü bir parşömen" : "yeni bir harabeyi gösteren bir harita";
        }

        void Give(int choice)
        {
            var c = CharacterSettings.Current;
            var gold = MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;
            switch (choice)
            {
                case 0:
                    st.discount *= 1f - Dice.Range(1, 4) * 0.05f * (half ? 0.5f : 1f);
                    break;
                case 1:
                    st.patienceBonus += Mathf.Max(1, Dice.Range(1, 4) / (half ? 2 : 1));
                    st.bargainBonus = 2;
                    break;
                case 2:
                    if (treasureKind == 0 && gold != null) Building.Deposit(gold, treasureAmount);
                    else if (treasureKind == 1 && c.bread != null) Building.Deposit(c.bread, treasureAmount);
                    else if (c.wood != null) Building.Deposit(Dice.Chance(0.5f) ? c.wood : c.stone, treasureAmount);
                    break;
                default:
                    var at = Settlement.Center;
                    if (rareKind == 0)
                    {
                        for (int n = 25; n <= 40; n++)
                            if (!Archive.WasFound(n)) { ScrollDrops.Give(n, at, null); break; }
                    }
                    else if (rareKind == 1)
                    {
                        int n = ScrollDrops.Pick(ScrollSpot.Merchant);
                        if (n > 0) ScrollDrops.Give(n, at, null);
                    }
                    else
                    {
                        var ruin = KingOfNothing.World.Features.WorldFeatures.Find(KingOfNothing.World.Features.FeatureKeys.Ruin);
                        foreach (var p in KingOfNothing.World.Features.WorldFeatures.FindAll(KingOfNothing.World.Features.FeatureKeys.Ruin))
                            if (FogOfWar.IsHidden(p.Center)) { ruin = p; break; }
                        if (ruin != null)
                        {
                            FogOfWar.Reveal(ruin.Center, 15f);
                            Archive.Mark("Harabe", ruin.Center);
                        }
                    }
                    break;
            }
            phase = Phase.None;
            TimeControl.Resume(this);
        }

        void OnGUI()
        {
            if (phase != Phase.Offer && phase != Phase.Reward) return;
            rect.x = (Screen.width - rect.width) * 0.5f;
            rect.y = Screen.height * 0.25f;
            rect = GUILayout.Window(WindowId, rect, Draw, "Yoldaki Emanet", PaperUi.PaperWindow, GUILayout.Width(460f));
            ScreenUi.Block(rect);
        }

        void Draw(int id)
        {
            if (phase == Phase.Offer)
            {
                GUILayout.Label(caravan
                    ? "Bir tüccar kapıya geldi: yükü ağır, yolu uzun bir kervanı korumanızı istiyor. Kervan yavaştır ve kendini savunmaz."
                    : "Bir tüccar kapıya geldi: önemli biri, uzak bir yere ulaşmalı. Kendini savunmaz; ölürse emanet boşa gider.", PaperUi.Ink);
                GUILayout.Label("Muhafızları sen seçersin: seçtiğin köylülere yolcuları izlemelerini emret. Ölenler geri dönmez.", PaperUi.InkSmall);
                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Kabul et", PaperUi.Button)) Accept();
                    if (GUILayout.Button("Reddet", PaperUi.Button)) Decline();
                }
            }
            else
            {
                GUILayout.Label(half ? "Yolcular yaralı da olsa ulaştı. Tüccar teşekkür ediyor:" : "Yolcular sağ salim ulaştı. Tüccar teşekkür ediyor:", PaperUi.Ink);
                if (GUILayout.Button("Kalıcı bir indirim", PaperUi.Button)) Give(0);
                if (GUILayout.Button("Tüccarların gönlü (daha sabırlı, pazarlığa açık)", PaperUi.Button)) Give(1);
                if (GUILayout.Button($"Hazine: {treasureText}", PaperUi.Button)) Give(2);
                if (GUILayout.Button($"Nadir bir şey: {rareText}", PaperUi.Button)) Give(3);
            }
            GUI.DragWindow();
        }

        void OnDestroy() => TimeControl.Resume(this);
    }
}
