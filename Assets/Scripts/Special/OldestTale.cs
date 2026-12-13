using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// The Oldest Tale (En Eski Masal; Özel Karakterler 3.2): from day 21 every morning a d20 of 20 brings it, once a
    /// world, at the farthest point from the kingdom: a pure white warrior, utterly still until someone comes. All its
    /// stats are 1 (max HP 50, sword 1d8+1, AC 10). Owner of All Lives: every villager who dies anywhere adds a tenth of
    /// each of his stats to it for good (it may pass 20); every goblin, animal or special being adds 5% of its health
    /// and damage. It glows a moment whenever something dies. Attacked, it hits back without moving. Killed, it never
    /// returns.
    /// </summary>
    public class OldestTale : SpecialBeing
    {
        [Serializable]
        class State
        {
            public bool born;
            public bool gone;
            public bool met;
            public float x, y;
            public float maxHealth = 50f, health = 50f;
            public float damageBonus;
            public List<int> stats = new List<int>();
            public List<float> bonus = new List<float>();
        }

        static State st = new State();
        static OldestTale instance;
        static bool hooked;
        float glowUntil;

        public override string BeingName => "En Eski Masal";
        /// <summary>A villager must walk up to it before its book opens.</summary>
        public override bool NeedsVisitor => true;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += MorningCheck;
            Villager.Died += OnVillagerDied;
            CharacterSave.Saving += data =>
            {
                if (instance != null)
                {
                    st.x = instance.transform.position.x;
                    st.y = instance.transform.position.y;
                    st.health = instance.health;
                    st.maxHealth = instance.maxHealth;
                }
                data.Set("oldestTale", JsonUtility.ToJson(st));
            };
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("oldestTale");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                if (instance != null) Destroy(instance.gameObject);
                if (st.born && !st.gone) Create(new Vector2(st.x, st.y));
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                if (instance != null) Destroy(instance.gameObject);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            instance = null;
            hooked = false;
        }

        static void MorningCheck(int day)
        {
            if (st.born || st.gone || day < WorldRules.Current.oldestTaleFromDay || Dice.D20() < 20) return;
            st.born = true;
            st.maxHealth = st.health = 50f;
            Create(FarthestPoint());
        }

        static Vector2 FarthestPoint()
        {
            var map = MapData.Instance;
            var center = KingOfNothing.Characters.Settlement.Center;
            Vector2 best = center;
            float bestD = 0f;
            if (map == null) return best;
            for (int i = 0; i < 300; i++)
            {
                var c = new Vector2Int(UnityEngine.Random.Range(2, map.Width - 2), UnityEngine.Random.Range(2, map.Height - 2));
                if (!map.IsLand(c) || !map.IsWalkable(c)) continue;
                float d = (MapData.CellCenter(c) - center).sqrMagnitude;
                if (d <= bestD) continue;
                bestD = d;
                best = MapData.CellCenter(c);
            }
            return best;
        }

        static void Create(Vector2 at)
        {
            var go = new GameObject("The Oldest Tale");
            go.transform.position = at;
            var t = go.AddComponent<OldestTale>();
            instance = t;
            t.maxHealth = st.maxHealth;
            t.health = Mathf.Clamp(st.health, 1f, st.maxHealth);
            t.armor = 10;
            t.hit = 0;
            t.damage = new DiceSpec(1, 8, 1 + Mathf.RoundToInt(st.damageBonus));
            t.Build(PH.OldestTale, 1f);
        }

        int Stat(StatType s)
        {
            int i = st.stats.IndexOf((int)s);
            return 1 + (i >= 0 ? Mathf.FloorToInt(st.bonus[i]) : 0);
        }

        /// <summary>Something died anywhere (Mercy beings give nothing).</summary>
        public static void NotifyDeath(float maxHealth, float damage, Component source = null)
        {
            var t = instance;
            if (t == null || t.dead || source is MercyBeing || source == t) return;
            st.maxHealth += maxHealth * 0.05f;
            st.damageBonus += damage * 0.05f;
            t.maxHealth = st.maxHealth;
            t.health = Mathf.Min(t.maxHealth, t.health + maxHealth * 0.05f);
            t.damage = new DiceSpec(1, 8, 1 + Mathf.RoundToInt(st.damageBonus));
            t.Glow();
        }

        static void OnVillagerDied(Villager v)
        {
            var t = instance;
            if (t == null || t.dead || v == null) return;
            foreach (var s in StatInfo.All)
            {
                int i = st.stats.IndexOf((int)s);
                if (i < 0)
                {
                    st.stats.Add((int)s);
                    st.bonus.Add(0f);
                    i = st.stats.Count - 1;
                }
                st.bonus[i] += v.Stats.Base(s) * 0.1f;
            }
            t.hit = Mathf.FloorToInt(t.Stat(StatType.Sword) / 2f);
            t.armor = 10 + Mathf.FloorToInt(t.Stat(StatType.Defense) / 2f);
            t.Glow();
        }

        void Glow() => glowUntil = Time.time + 0.6f;

        protected override void Update()
        {
            base.Update();
            if (look != null) look.SetTint(Time.time < glowUntil ? new Color(1f, 1f, 0.85f) : Color.white);
            // perfectly still; struck, it hits back where it stands
            FightFoe(false);
        }

        public override void OnBookOpened()
        {
            if (st.met) return;
            st.met = true;
            Archive.Meet("En Eski Masal");
            Archive.UnlockLore("The Oldest Tale");
            KingOfNothing.Goblins.GoblinKnowledge.Learn(KingOfNothing.Goblins.Gift.OwnerOfAllLives);
        }

        public override List<string> BookLines()
        {
            var lines = new List<string> { "Saf beyaz bir savaşçı. Kıpırdamıyor.", $"Can {Mathf.CeilToInt(health)} / {Mathf.RoundToInt(maxHealth)} · ZS {ArmorClass}" };
            var parts = new List<string>();
            foreach (var s in StatInfo.All) parts.Add($"{StatInfo.Name(s)} {Stat(s)}");
            lines.Add(string.Join(", ", parts));
            return lines;
        }

        protected override void OnDied(Component killer)
        {
            st.gone = true;
            instance = null;
        }
    }
}
