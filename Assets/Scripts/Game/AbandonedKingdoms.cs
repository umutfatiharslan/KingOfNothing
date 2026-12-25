using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Special;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// The abandoned kingdoms of the world (Harita ve Dünya). Every building of such a place is a real building drawn
    /// in black and nobody can use it while the place is abandoned. Its destroyed buildings can be repaired or torn
    /// down like any other; once none of them is left destroyed, the place becomes the kingdom's: the standing
    /// buildings take the player's colour and can be used. The first villager to walk in writes it in his journal;
    /// the first one at a standing building finds what was left inside: 4d6+6 wood or stone, on 1d20 15+ 3d6+2 gold,
    /// on 1d20 17+ a scroll.
    /// </summary>
    public class AbandonedKingdoms : MonoBehaviour
    {
        [Serializable]
        public class Place
        {
            public float x, y, radius;
            public List<int> buildings = new List<int>();
            public List<int> looted = new List<int>();
            public bool entered;
            public bool claimed;
            /// <summary>The buildings found destroyed when the world was made: the place is won by repairing all of them.</summary>
            public List<int> ruined = new List<int>();
            public bool ruinedKnown;
        }

        [Serializable]
        class State
        {
            public List<Place> places = new List<Place>();
        }

        static AbandonedKingdoms instance;
        static State st = new State();
        static bool hooked;
        float nextCheck;
        float loadedAt;

        static SpecialSettings S => SpecialSettings.Current;

        public static void Ensure()
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<AbandonedKingdoms>();
                if (instance == null) instance = new GameObject("Abandoned Kingdoms").AddComponent<AbandonedKingdoms>();
            }
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("abandonedKingdoms", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("abandonedKingdoms");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                if (instance != null) instance.loadedAt = Time.time;
                ApplyLocks();
            };
            CharacterSave.NewGameStarted += () => st = new State();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            st = new State();
            hooked = false;
        }

        /// <summary>A new abandoned kingdom of the world (its buildings are already on the map).</summary>
        public static Place Add(Vector2 center, float radius, List<Building> buildings)
        {
            Ensure();
            var place = new Place { x = center.x, y = center.y, radius = radius };
            foreach (var b in buildings)
            {
                if (b == null) continue;
                place.buildings.Add(b.Uid);
                if (b.Phase == BuildingPhase.Destroyed) place.ruined.Add(b.Uid);
                b.SetAbandoned(true);
            }
            place.ruinedKnown = true;
            st.places.Add(place);
            return place;
        }

        /// <summary>All the places of this world (developer view, the map).</summary>
        public static IReadOnlyList<Place> Places => st.places;

        static void ApplyLocks()
        {
            var map = MapData.Instance;
            if (map == null) return;
            foreach (var p in st.places)
                foreach (int uid in p.buildings)
                    if (map.FindObject(uid) is Building b) b.SetAbandoned(!p.claimed);
        }

        void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 1f;
            var map = MapData.Instance;
            if (map == null || !map.IsReady || st.places.Count == 0) return;
            // a freshly loaded game: the map objects get a moment to come back
            if (Time.time - loadedAt < 2f) return;
            foreach (var p in st.places) Check(map, p);
        }

        static void Check(MapData map, Place p)
        {
            var center = new Vector2(p.x, p.y);
            bool anyDestroyed = false;
            int found = 0;
            var standing = new List<Building>();
            foreach (int uid in p.buildings)
            {
                if (!(map.FindObject(uid) is Building b)) continue;
                found++;
                if (!p.claimed && !b.IsAbandoned) b.SetAbandoned(true);
                // a building burnt down to nothing or broken to 0 health is still a destroyed one of the place
                if (b.IsDepleted || b.Phase != BuildingPhase.Complete) anyDestroyed = true;
                else standing.Add(b);
            }
            Visit(map, p, center, standing);
            if (p.claimed || anyDestroyed || standing.Count == 0) return;
            // won only by the player's repairs: every building found destroyed at the start must stand again
            // (one that is gone from the map cannot be repaired: the place stays abandoned); an older save without
            // that list needs every building of the place found and standing
            if (p.ruinedKnown)
            {
                if (p.ruined.Count == 0) return;
                foreach (int uid in p.ruined)
                    if (!(map.FindObject(uid) is Building r) || r.IsDepleted || r.Phase != BuildingPhase.Complete) return;
            }
            else if (found < p.buildings.Count) return;
            p.claimed = true;
            foreach (var b in standing) b.SetAbandoned(false);
            Debug.Log($"[AbandonedKingdoms] The abandoned place at {center} is the kingdom's now ({standing.Count} standing buildings).");
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - center).sqrMagnitude <= p.radius * p.radius * 4f)
                {
                    v.AddJournal(JournalLines.RuinsClaimed);
                    v.Say(PH.SymCheck, 1f);
                }
        }

        /// <summary>The first villager in the place (journal) and at each standing building (what was left inside).</summary>
        static void Visit(MapData map, Place p, Vector2 center, List<Building> standing)
        {
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                var at = v.GroundPoint;
                if (!p.entered && (at - center).sqrMagnitude <= p.radius * p.radius)
                {
                    p.entered = true;
                    v.AddJournal(JournalLines.Ruins);
                }
                foreach (var b in standing)
                {
                    if (p.looted.Contains(b.Uid) || (at - b.DoorPoint).sqrMagnitude > 4f) continue;
                    p.looted.Add(b.Uid);
                    Loot(map, b, v);
                }
            }
        }

        static void Loot(MapData map, Building b, Villager v)
        {
            var s = S;
            var c = CharacterSettings.Current;
            var drops = new List<DropEntry>();
            var stuff = Dice.Chance(0.5f) ? c.wood : c.stone;
            if (stuff != null) drops.Add(new DropEntry(stuff, s.ruinResources.Roll()));
            if (Dice.D20() >= s.ruinGoldMin && map.Gameplay.goldCoin != null) drops.Add(new DropEntry(map.Gameplay.goldCoin, s.ruinGold.Roll()));
            var cell = MapData.WorldToCell(b.DoorPoint + Vector2.down * 0.6f);
            if (drops.Count > 0) ItemDropper.Drop(drops, new RectInt(cell, Vector2Int.one), null, map);
            if (Dice.D20() >= s.ruinScrollMin)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Ruin);
                if (n > 0) ScrollDrops.Give(n, b.DoorPoint, v);
            }
            BodyLanguage.Play(v, BodyCue.LookAround, 1.5f);
        }
    }
}
