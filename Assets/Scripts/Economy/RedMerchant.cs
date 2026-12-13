using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using UnityEngine;

namespace KingOfNothing.Economy
{
    /// <summary>
    /// The Red Merchant (Kızıl Tüccar; Tüccarlar ve Ekonomi 3.7): comes first after 2d6+8 days, then every 2d6+6 days,
    /// with a chained convoy of 1d4+1 slaves (3d20+20 gold each) and scroll No.15 (1.5 x his dearest slave). No
    /// bargaining; his prices ignore the reputation. When he leaves, every unsold slave goes to the Mother of the Red
    /// Lake. Attacking him frees the convoy (they join as free villagers), costs 30 reputation and he never returns.
    /// </summary>
    public static class RedMerchant
    {
        [Serializable]
        class State
        {
            public bool banned;
        }

        static State st = new State();
        static bool hooked;
        static readonly List<CharacterSave.VillagerSave> convoy = new List<CharacterSave.VillagerSave>();
        static readonly List<NpcFigure> figures = new List<NpcFigure>();

        public static bool Banned => st.banned;
        public static IReadOnlyList<CharacterSave.VillagerSave> Convoy => convoy;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("redMerchant", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("redMerchant");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
            };
            CharacterSave.NewGameStarted += () => st = new State();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            convoy.Clear();
            figures.Clear();
        }

        public static Merchant Arrive()
        {
            if (st.banned || Merchant.Current != null) return null;
            var m = Merchant.Spawn(true);
            m.Goods.Clear();
            convoy.Clear();
            figures.Clear();
            var spawner = StartingPartySpawner.Instance;
            int count = Dice.Roll(1, 4, 1);
            var saves = spawner != null ? spawner.RollCandidates(count) : new List<CharacterSave.VillagerSave>();
            float dearest = 0f;
            for (int i = 0; i < saves.Count; i++)
            {
                convoy.Add(saves[i]);
                float price = Dice.Roll(3, 20, 20);
                dearest = Mathf.Max(dearest, price);
                m.Goods.Add(new Goods { kind = GoodsKind.Slave, name = saves[i].name, price = price, stock = 1, slaveIndex = i });
                var f = NpcFigure.Create(saves[i].name, PH.ConvoySlave, m.Figure.GroundPoint + new Vector2(-1f - i * 0.8f, -0.4f), 30f);
                f.Speed = 1.3f;
                f.GoblinPrey = false;
                figures.Add(f);
            }
            if (!Archive.WasFound(15)) m.Goods.Add(new Goods { kind = GoodsKind.Scroll, name = "Kızıl Göl'ün Anası (No.15)", price = Mathf.Round(dearest * 1.5f), stock = 1, scroll = 15 });
            return m;
        }

        /// <summary>The convoy walks behind him, heads down.</summary>
        public static void FollowConvoy(Merchant m)
        {
            if (m == null || !m.IsRed || m.Figure == null) return;
            var lead = m.Figure.GroundPoint;
            for (int i = 0; i < figures.Count; i++)
                if (figures[i] != null) figures[i].MoveTo(lead + new Vector2(-1f - i * 0.8f, -0.3f));
        }

        public static void BuySlave(Merchant m, Goods g, Vector2 at)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null || g.slaveIndex < 0 || g.slaveIndex >= convoy.Count || convoy[g.slaveIndex] == null) return;
            var save = convoy[g.slaveIndex];
            convoy[g.slaveIndex] = null;
            if (g.slaveIndex < figures.Count && figures[g.slaveIndex] != null)
            {
                at = figures[g.slaveIndex].GroundPoint;
                figures[g.slaveIndex].Leave();
                figures[g.slaveIndex] = null;
            }
            var v = spawner.SpawnFromCandidate(save, at, VillagerOrigin.Slave);
            if (v != null) v.AddJournal(JournalLines.JoinedSlave);
            Reputation.Change(-2f, "Köle satın alındı");
        }

        /// <summary>He leaves: every unsold slave goes into the Red Lake.</summary>
        public static void OnLeaving(Merchant m)
        {
            int unsold = 0;
            foreach (var s in convoy) if (s != null) unsold++;
            foreach (var f in figures) if (f != null) f.Leave();
            figures.Clear();
            convoy.Clear();
            if (unsold > 0) MotherOfRedLake.Feed(unsold);
        }

        /// <summary>The kingdom attacked him: the convoy is free and joins, he never returns.</summary>
        public static void Attacked(Merchant m)
        {
            if (st.banned) return;
            st.banned = true;
            Reputation.Change(-30f, "Kızıl Tüccar'a saldırıldı");
            var spawner = StartingPartySpawner.Instance;
            for (int i = 0; i < convoy.Count; i++)
            {
                var save = convoy[i];
                if (save == null || spawner == null) continue;
                var at = i < figures.Count && figures[i] != null ? figures[i].GroundPoint : m.Figure != null ? m.Figure.GroundPoint : Settlement.Center;
                var v = spawner.SpawnFromCandidate(save, at, VillagerOrigin.Free);
                if (v != null) v.AddJournal(JournalLines.Freed);
                convoy[i] = null;
            }
            foreach (var f in figures) if (f != null) f.Leave();
            figures.Clear();
        }

        // ------------------------------------------------------------------ slaves

        /// <summary>Azat Et: bondage ends, +10 mood, a free villager; then d20 16+ and he leaves the village.</summary>
        public static void Free(Villager v)
        {
            if (v == null || !v.IsSlave) return;
            v.SetOrigin(VillagerOrigin.Free);
            v.AddMood(10f * v.PositiveMultiplier);
            v.AddJournal(JournalLines.Freed);
            v.RefreshStateTints();
            Reputation.Change(3f, "Köle azat edildi");
            if (Dice.D20() >= 16) GoblinDirector.Delayed(3f, () => LeaveVillage(v));
        }

        /// <summary>A villager walks out of the kingdom (freed slave, a contract that ended).</summary>
        public static void LeaveVillage(Villager v)
        {
            if (v == null || v.IsDead) return;
            Effects.Play(FxKind.Dust, v.GroundPoint, 0.8f);
            v.Leave();
        }

        /// <summary>
        /// Slave revolt (each morning): when slaves are at least a third of the people and their mood is below a
        /// quarter of their caps, d20 18+: they stop working, 1d3 buildings catch fire, they run for the map's edge
        /// (those who get out are lost); the whole village loses 5 mood. It lasts a day.
        /// </summary>
        public static void MorningCheck()
        {
            var slaves = new List<Villager>();
            int people = 0;
            float moodSum = 0f;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead) continue;
                people++;
                if (!v.IsSlave) continue;
                slaves.Add(v);
                moodSum += v.MoodShare;
            }
            if (slaves.Count == 0 || slaves.Count * 3 < people || moodSum / slaves.Count >= 0.25f) return;
            if (Dice.D20() < 18) return;
            var buildings = new List<Building>();
            foreach (var b in Building.All) if (b != null && FireSystem.IsFlammable(b)) buildings.Add(b);
            Dice.Shuffle(buildings);
            int fires = Dice.Range(1, 3);
            for (int i = 0; i < fires && i < buildings.Count; i++) FireSystem.Ignite(buildings[i], false);
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead) v.AddMood(-5f * v.NegativeMultiplier);
            foreach (var s in slaves) Revolt.Start(s);
        }
    }

    /// <summary>A revolting slave runs for the nearest map edge; caught (stopped by the player) he does not work that day.</summary>
    public class Revolt : MonoBehaviour
    {
        Villager v;
        int day;
        Vector2 edge;

        public static void Start(Villager slave)
        {
            if (slave == null) return;
            var r = slave.gameObject.AddComponent<Revolt>();
            r.v = slave;
            r.day = GameCalendar.Day;
            var map = MapData.Instance;
            Vector2 p = slave.GroundPoint;
            if (map != null)
            {
                float left = p.x, right = map.Width - p.x, bottom = p.y, top = map.Height - p.y;
                float min = Mathf.Min(left, right, bottom, top);
                r.edge = min == left ? new Vector2(1f, p.y) : min == right ? new Vector2(map.Width - 2f, p.y) : min == bottom ? new Vector2(p.x, 1f) : new Vector2(p.x, map.Height - 2f);
            }
            slave.Memory.revoltDay = GameCalendar.Day;
            slave.Brain?.RunTo(r.edge);
        }

        void Update()
        {
            if (v == null || v.IsDead || GameCalendar.Day != day)
            {
                Destroy(this);
                return;
            }
            // reached the edge: gone for good
            if ((v.GroundPoint - edge).sqrMagnitude < 4f) RedMerchant.LeaveVillage(v);
        }
    }
}
