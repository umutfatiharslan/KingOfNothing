using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Climate;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// A Night Lantern flower (Gece Kandili; Hayvanlar ve Bitkiler). It blooms in every season and glows at night
    /// (brightest at midnight): 4 cells of light where the night work penalty does not apply, the Night Weight is
    /// halved, the cold gain is halved and sleepers heal +2 HP per hour. The flower stays forever (it cannot be cut or
    /// moved); only its essence is picked ("Çiçek Topla"), never between 06:00 and 12:00, and only by a villager with
    /// Soil Feeder (Farming 10): anyone else shatters it and gains nothing. The essence grows back in 2d6+3 days,
    /// wilts in 12 hours and cannot be stored. Drinking it gives one of five gifts for 3 days.
    /// </summary>
    public class LanternFlower : WorldObject
    {
        [Serializable]
        class State
        {
            public bool picked;
            public int readyDay;
        }

        public static readonly List<LanternFlower> All = new List<LanternFlower>();

        State st = new State();
        LightSource glow;
        HeatSource coldShield;
        PlaceholderVisual look;

        public bool EssenceReady => !st.picked || GameCalendar.Day >= st.readyDay;
        public static float LightRadius = 4f;

        public override void Initialize(SpawnableDefinition source, Vector2Int originCell, Vector2 cellOffset, MapData map)
        {
            base.Initialize(source, originCell, cellOffset, map);
            if (!All.Contains(this)) All.Add(this);
            glow = LightSource.Add(gameObject, LightRadius, 0.85f, true);
            coldShield = HeatSource.Add(gameObject, LightRadius);
            coldShield.onlyColdMultiplier = true;
            coldShield.coldMultiplier = WorldRules.Current.lanternColdMultiplier;
            look = GetComponent<PlaceholderVisual>();
        }

        protected override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }

        void Update()
        {
            bool night = GameCalendar.IsNight;
            if (coldShield != null) coldShield.lit = night;
            if (st.picked && GameCalendar.Day >= st.readyDay)
            {
                st.picked = false;
                RaiseKeptStateChanged();
            }
            // Brightness peaks at midnight; dim by day
            float depth = night ? Mathf.Lerp(0.55f, 1f, GameCalendar.NightDepth) : 0.45f;
            if (!EssenceReady) depth *= 0.6f;
            var c = new Color(depth, depth, depth, 1f);
            if (look != null) look.SetTint(c);
            else foreach (var r in Renderers) if (r != null) r.color = new Color(c.r, c.g, c.b, r.color.a);
            if (glow != null) glow.intensity = EssenceReady ? 0.9f : 0.5f;
        }

        public static bool CanPickNow
        {
            get
            {
                float h = GameCalendar.Hour;
                return h < 6f || h >= 12f;
            }
        }

        /// <summary>Picks the essence. Returns false when nothing was gained (morning, not ready, or it shattered).</summary>
        public bool TryPick(Villager v, out bool shattered)
        {
            shattered = false;
            if (v == null || !EssenceReady || !CanPickNow) return false;
            st.picked = true;
            st.readyDay = GameCalendar.Day + Mathf.Max(1, WorldRules.Current.lanternRegrow.Roll());
            RaiseKeptStateChanged();
            if (!v.Stats.Has(StatType.Farming, 10))
            {
                shattered = true;
                Effects.Puff(GroundPoint + new Vector2(0f, 0.3f), new Color(1f, 0.95f, 0.7f, 0.8f), 0.15f, 0.6f, 0.8f, new Vector2(0f, 0.4f));
                v.Say(PH.SymQuestion, 0.6f);
                return false;
            }
            var item = new InventoryItem { id = ItemIds.Nectar, kind = UnityEngine.Random.Range(0, 5), takenAt = GameClock.Now };
            if (!v.AddItem(item))
            {
                st.picked = false;
                RaiseKeptStateChanged();
                return false;
            }
            v.GainXp(StatType.Farming, StatSettings.Current.harvestXpPerProduct);
            v.Say(PH.SymBulb, 0.5f);
            return true;
        }

        public override string SaveKeptState() => st.picked ? JsonUtility.ToJson(st) : null;

        public override void LoadKeptState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { st = JsonUtility.FromJson<State>(json) ?? new State(); }
            catch (Exception) { st = new State(); }
        }
    }

    /// <summary>Night Lantern helpers for the villagers (sleeping under its light, drinking the essence).</summary>
    public static class NightLantern
    {
        /// <summary>Under the light of a glowing Night Lantern right now.</summary>
        public static bool IsNear(Vector2 p)
        {
            if (!GameCalendar.IsNight) return false;
            float r2 = LanternFlower.LightRadius * LanternFlower.LightRadius;
            foreach (var f in LanternFlower.All)
                if (f != null && (f.GroundPoint - p).sqrMagnitude <= r2) return true;
            return false;
        }

        /// <summary>
        /// Drinks a picked essence: one of five gifts for 3 days (work x1.15, walk +20%, damage taken -20%, damage dealt
        /// +20%, experience x1.5). A second one while the first still works gives nothing but a day of Nectar
        /// Drunkenness (work x0.7).
        /// </summary>
        public static bool Drink(Villager v, InventoryItem item)
        {
            if (v == null || item == null || item.id != ItemIds.Nectar || !v.RemoveItem(item)) return false;
            var c = CharacterSettings.Current;
            var memory = v.Memory;
            float now = GameClock.Now;
            if (now < memory.essenceUntil)
            {
                memory.drunkUntil = now + c.nectarDrunkDays * 24f;
                BodyLanguage.Play(v, BodyCue.Stagger, 1.5f, true);
                return true;
            }
            memory.essenceKind = Mathf.Clamp(item.kind, 0, 4);
            memory.essenceUntil = now + c.nectarDays * 24f;
            v.AddJournal(JournalLines.Lantern);
            v.RefreshStateTints();
            return true;
        }
    }
}
