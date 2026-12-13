using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Climate;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>The weather bar of one villager (Zaman 3.4-3.6): cold, heat, wet / frost.</summary>
    [Serializable]
    public class ClimateState
    {
        [Range(0f, 100f)] public float cold;
        [Range(0f, 100f)] public float heat;
        [Tooltip("Game hours left until the villager is dry (0 = dry).")]
        public float wetHours;
        [Tooltip("Frost (White Winter snowstorm) instead of wet.")]
        public bool frost;
        public bool heatStroke;

        public bool IsWet => wetHours > 0f;
    }

    /// <summary>What other systems add to a villager every game hour (Ozan's melody, places, whispers...).</summary>
    public struct VillagerEffects
    {
        /// <summary>Raw positive mood per hour (multiplied by P).</summary>
        public float MoodUp;
        /// <summary>Raw negative mood per hour as a positive number (multiplied by N).</summary>
        public float MoodDown;
        /// <summary>Multiplier of the natural mood drop of being awake (listeners of Ozan: 0.7).</summary>
        public float NaturalDrop;
        /// <summary>Multiplier of the cold gain (Night Lantern light 0.5).</summary>
        public float ColdGain;
        /// <summary>HP per hour (positive heals, negative hurts).</summary>
        public float HealthPerHour;
        /// <summary>Source speed layer: summed differences (Ozan's area +0.05...).</summary>
        public float WalkSource;
        public float WorkSource;
        /// <summary>Extra environment multiplier (First Death's Scream walking x0.5...).</summary>
        public float WalkEnvironment;

        public static VillagerEffects Neutral => new VillagerEffects { NaturalDrop = 1f, ColdGain = 1f, WalkEnvironment = 1f };
    }

    /// <summary>A system that changes villagers' hourly needs (registered by the world systems).</summary>
    public interface IVillagerInfluence
    {
        void Apply(Villager villager, ref VillagerEffects effects);
    }

    public static class VillagerInfluences
    {
        static readonly List<IVillagerInfluence> list = new List<IVillagerInfluence>();

        public static void Register(IVillagerInfluence influence)
        {
            if (influence != null && !list.Contains(influence)) list.Add(influence);
        }

        public static void Unregister(IVillagerInfluence influence) => list.Remove(influence);

        public static VillagerEffects Collect(Villager v)
        {
            var e = VillagerEffects.Neutral;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null || (list[i] is UnityEngine.Object o && o == null))
                {
                    list.RemoveAt(i);
                    continue;
                }
                list[i].Apply(v, ref e);
            }
            return e;
        }
    }

    public partial class Villager
    {
        // Cached context (recomputed a few times per second)
        float nextContext;
        Warmth warmth;
        float lanternColdMultiplier = 1f;
        bool underLight, inWater, inShade, outdoors;
        VillagerEffects effects = VillagerEffects.Neutral;
        float walkSpeed = 1f, envWork = 1f, sourceWork = 1f;
        float walkedCells;
        Vector2 lastPosition;
        MoodBand lastBand = MoodBand.Golden;
        bool bandKnown;
        float hpCarry;

        static WorldRules W => WorldRules.Current;

        // ------------------------------------------------------------------ mood

        public float MoodCap
        {
            get
            {
                float cap = S.moodCapBase + S.moodCapPerLevel * stats.Base(StatType.MoodCap) + mood.capDelta;
                if (titles.Wears(TitleType.WitnessOfSilence)) cap -= 20f;
                return Mathf.Max(MoodState.MinCap, cap);
            }
        }

        /// <summary>The current mood never stays above a lowered cap.</summary>
        public void ClampMoodToCap() => mood.value = Mathf.Min(mood.value, MoodCap);

        /// <summary>Negative multiplier N = 1.25 - 0.025 x Mood Factor (x1.2 more with the Witness of Silence).</summary>
        public float NegativeMultiplier
        {
            get
            {
                float n = S.negativeBase - S.moodFactorStep * stats.Base(StatType.MoodFactor);
                if (titles.Wears(TitleType.WitnessOfSilence)) n *= 1.2f;
                return Mathf.Max(0.1f, n);
            }
        }

        /// <summary>Positive multiplier P = 0.75 + 0.025 x Mood Factor (x0.8 with the Witness of Silence).</summary>
        public float PositiveMultiplier
        {
            get
            {
                float p = S.positiveBase + S.moodFactorStep * stats.Base(StatType.MoodFactor);
                if (titles.Wears(TitleType.WitnessOfSilence)) p *= 0.8f;
                return Mathf.Max(0.1f, p);
            }
        }

        public float MoodValue => mood.Effective(MoodCap);
        public float MoodShare => MoodValue / Mathf.Max(1f, MoodCap);
        public MoodBand MoodBand => MoodState.BandOf(MoodShare);

        /// <summary>A mood event: negative amounts are multiplied by N, positive ones by P.</summary>
        public void AddMood(float amount)
        {
            if (Mathf.Approximately(amount, 0f) || dead) return;
            float change = amount < 0f ? amount * NegativeMultiplier : amount * PositiveMultiplier;
            mood.value = Mathf.Clamp(mood.value + change, 0f, MoodCap);
        }

        /// <summary>Sets the accumulated mood to a share of the cap (slaves arrive at 25%).</summary>
        public void SetMoodShare(float share) => mood.value = Mathf.Clamp01(share) * MoodCap;

        void TickMood(float hours, bool sleeping, bool resting, bool working)
        {
            float n = NegativeMultiplier, p = PositiveMultiplier;
            float up = effects.MoodUp, down = effects.MoodDown;
            if (sleeping)
            {
                // Sleep gives mood for at most 8 hours a day (not on the Hill of the Living)
                if (mood.sleepHoursToday < C.sleepMoodMaxHours && !memory.sleptOnHill)
                {
                    float h = Mathf.Min(hours, C.sleepMoodMaxHours - mood.sleepHoursToday);
                    up += C.sleepMoodPerHour * h / Mathf.Max(0.0001f, hours);
                }
                mood.sleepHoursToday += hours;
                memory.sleptHours += hours;
            }
            else
            {
                // Patient Rod (Fishing 5): no natural drop while fishing
                float natural = Time.time < memory.patientRodUntil ? 0f : C.awakeMoodPerHour * effects.NaturalDrop;
                if (role == VillagerRole.Bard && !OzanPlaying) natural *= C.ozanSilentDrop;
                if (role == VillagerRole.Bard && OzanPlaying) natural = 0f;
                down += natural;
                if (resting) up += C.freeTimeMoodPerHour;
                if (working && Brain != null && (Brain.CurrentWorkStat == FavouriteWork || (Brain.CurrentWorkStat.HasValue && HasAptitude(Brain.CurrentWorkStat.Value))))
                    up += C.favouriteWorkMoodPerHour;
            }
            if (needs.Satiety.current <= 0f) down += C.starvingMoodPerHour;
            if (climate.heatStroke) down += -W.heatStrokeMoodPerHour;
            // Night Weight: every villager, awake or asleep; half under light
            if (KingOfNothing.Core.GameCalendar.IsNight)
            {
                float weight = W.nightWeightBase + W.nightWeightPeak * KingOfNothing.Core.GameCalendar.NightDepth;
                if (underLight) weight *= W.nightWeightUnderLight;
                down += weight;
            }
            float change = (up * p - down * n) * hours;
            mood.value = Mathf.Clamp(mood.value + change, 0f, MoodCap);
            UpdatePassives();
            CheckMoodBand();
        }

        float nextPassives;

        void UpdatePassives()
        {
            if (Time.time < nextPassives) return;
            nextPassives = Time.time + 2f;
            mood.SetPassive(MoodPassive.Homeless, Housing.BedFor(this) == null && !IsMercenaryOrStray ? C.homelessPassive : 0f);
            var weather = WeatherSystem.Instance;
            mood.SetPassive(MoodPassive.Rain, weather != null ? weather.RainMoodPassive : 0f);
            mood.SetPassive(MoodPassive.Bondage, IsSlave ? C.bondagePassive : 0f);
            mood.SetPassive(MoodPassive.SlavesInVillage, !IsSlave && AnySlave() ? C.slavesPresentPassive : 0f);
            mood.SetPassive(MoodPassive.Prayer, KingOfNothing.World.Buildings.GameClock.Now < memory.prayedUntil ? S.prayerMood : 0f);
        }

        /// <summary>
        /// Hired for a while (mercenaries, stray warriors): rolled and growing like villagers, but not of the kingdom
        /// (no house, no grave, their deaths are no kingdom deaths) and capped (health, damage).
        /// </summary>
        public bool IsHired => origin == VillagerOrigin.Mercenary || origin == VillagerOrigin.StrayWarrior;
        bool IsMercenaryOrStray => IsHired;

        static bool AnySlave()
        {
            foreach (var v in All) if (v != null && v.IsSlave) return true;
            return false;
        }

        void CheckMoodBand()
        {
            var band = MoodBand;
            if (!bandKnown)
            {
                bandKnown = true;
                lastBand = band;
                return;
            }
            if (band == lastBand) return;
            var old = lastBand;
            lastBand = band;
            switch (band)
            {
                case MoodBand.High: AddJournal(JournalLines.MoodHigh); Say(PH.SymSmile, 0.3f); break;
                case MoodBand.Golden: if (old < MoodBand.Golden) AddJournal(JournalLines.MoodGolden); break;
                case MoodBand.Low: if (old > MoodBand.Low) AddJournal(JournalLines.MoodLow); break;
                case MoodBand.Critical: AddJournal(JournalLines.MoodCritical); Say(PH.SymCloud, 0.3f); break;
                case MoodBand.Collapse: AddJournal(JournalLines.MoodCollapse); break;
            }
        }

        // ------------------------------------------------------------------ health

        public int MaxHealth
        {
            get
            {
                float hp = S.healthBase + S.healthPerLevel * stats.Get(StatType.Health) - woundHealth;
                if (IsHired) hp = Mathf.Min(hp, C.hiredHealthCap);
                return Mathf.Max(1, Mathf.RoundToInt(hp));
            }
        }

        public void UpdateMaxHealth(bool keepMissing)
        {
            float max = MaxHealth;
            var h = needs.Health;
            if (Mathf.Approximately(h.max, max)) return;
            float missing = Mathf.Max(0f, h.max - h.current);
            h.max = max;
            h.current = keepMissing ? Mathf.Clamp(max - missing, 1f, max) : Mathf.Clamp(h.current, 1f, max);
        }

        /// <summary>Heals (never above the maximum). Returns how much was healed; a healer learns from it.</summary>
        public float Heal(float amount, Villager healer = null, bool fromHealer = true)
        {
            if (amount <= 0f || dead) return 0f;
            float before = needs.Health.current;
            bool low = needs.Health.Normalized < 0.25f;
            needs.Health.Change(amount);
            float healed = needs.Health.current - before;
            if (healed > 0f && healer != null && fromHealer)
            {
                healer.GainXp(StatType.Healing, healed * S.healXpPerPoint);
                if (low && needs.Health.current >= needs.Health.max - 0.01f) healer.GainXp(StatType.Healing, S.healFullRestoreXp);
            }
            if (healed > 0.5f) DevNumbers.Show(transform, $"+{healed:0} can", new Color(0.5f, 1f, 0.6f));
            HealthBar.NotifyUnit(this);
            return healed;
        }

        /// <summary>Loses health outside combat (starving, freezing, places). Can kill.</summary>
        public void LoseHealth(float amount, string cause = null)
        {
            if (amount <= 0f || dead) return;
            float floor = MinimumHealth;
            float after = needs.Health.current - amount;
            if (after <= 0f && floor <= 0f)
            {
                needs.Health.Set(0f);
                Die(cause ?? "", null);
                return;
            }
            needs.Health.Set(Mathf.Max(floor, after));
            HealthBar.NotifyUnit(this);
        }

        /// <summary>HP that cannot be lost (Ozan while playing never goes below 1).</summary>
        public float MinimumHealth => role == VillagerRole.Bard && OzanPlaying ? 1f : 0f;

        // ------------------------------------------------------------------ satiety and meals

        /// <summary>Hours between two meals: 4 + 0.8 x Hunger (soldiers one hour less, at least 4).</summary>
        public float HungerInterval
        {
            get
            {
                float interval = S.hungerIntervalBase + S.hungerIntervalPerLevel * stats.Base(StatType.Hunger);
                if (IsSoldier || IsHired) interval -= 1f;
                // mercenaries are always hungrier still (the player must feed them)
                if (origin == VillagerOrigin.Mercenary) interval -= C.mercenaryExtraHunger;
                return Mathf.Max(4f, interval);
            }
        }

        public bool IsHungry => needs.Satiety.current < C.eatThreshold;

        void TickSatiety(float hours, bool sleeping)
        {
            float perHour = C.eatThreshold / HungerInterval;
            if (sleeping && stats.Has(StatType.Hunger, 5)) perHour *= S.nightFullness;
            float before = needs.Satiety.current;
            needs.Satiety.Change(-perHour * hours);
            if (before >= C.eatThreshold && needs.Satiety.current < C.eatThreshold) Say(PH.Bread, 0.3f);
            if (stats.Has(StatType.Hunger, 20) && needs.Satiety.Normalized < 0.25f) memory.fullBellyDefense = 0;
            if (needs.Satiety.current <= 0f)
            {
                float loss = MaxHealth * C.starvingHealthShare * hours;
                if (stats.Has(StatType.Hunger, 15)) loss *= 0.5f;
                DrainHealth(loss, "açlık");
                if (before > 0f)
                {
                    AddJournal(JournalLines.Starving);
                    BodyLanguage.Play(this, BodyCue.HandOnBelly);
                }
            }
        }

        /// <summary>
        /// Eats one portion: the satiety of the food (bread 15, cooked meat 25, cooked fish 20, vegetables 10...). Raw
        /// meat and fish cost health (Iron Stomach: none), a rotten portion gives only 5 and costs even more health
        /// (Iron Stomach: half). Hearth Master meat gives 35 and heals 5, and boosts learning.
        /// </summary>
        public void Eat(SpawnableDefinition food, bool rotten = false, float cookBonus = 0f, bool feast = false)
        {
            if (food == null || dead) return;
            var c = C;
            float value = food.FoodValue * (1f + cookBonus);
            bool iron = stats.Has(StatType.Hunger, 10);
            if (rotten)
            {
                value = c.rottenSatiety;
                DrainHealth(c.rottenHealthLoss * (iron ? 0.5f : 1f), "bozuk yemek");
                AddMood(-c.rawFoodMood);
            }
            else if (food.IsRawFood)
            {
                if (!iron)
                {
                    DrainHealth(c.rawFoodHealthLoss, "çiğ yemek");
                    AddMood(-c.rawFoodMood);
                }
            }
            bool wasFull = needs.Satiety.Normalized > S.fullBellyThreshold;
            needs.Satiety.Change(value);
            if (wasFull && stats.Has(StatType.Hunger, 20) && memory.fullBellyDefense < S.fullBellyMax) memory.fullBellyDefense++;
            if (rotten) return;
            if (food == c.cookedMeat || food == c.masterMeat) AddMood(c.cookedMeatMood);
            if (feast) AddMood(S.feastMood);
            if (food == c.masterMeat)
            {
                Heal(c.masterMeatHeal, null, false);
                ApplyHearthMeat();
            }
        }

        void ApplyHearthMeat()
        {
            var candidates = new List<StatType>();
            foreach (var s in StatInfo.Improvable)
                if (stats.CanDo(s) && stats.Base(s) < stats.Cap(s)) candidates.Add(s);
            memory.boostedStats.Clear();
            for (int i = 0; i < S.hearthMeatStats && candidates.Count > 0; i++)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                memory.boostedStats.Add((int)candidates[pick]);
                candidates.RemoveAt(pick);
            }
            memory.boostedUntil = KingOfNothing.World.Buildings.GameClock.Now + S.hearthMeatDays * 24f;
        }

        // ------------------------------------------------------------------ the weather bar

        public Warmth CurrentWarmth => warmth;
        public bool IsUnderLight => underLight;
        public bool IsOutdoors => outdoors;

        void RefreshContext()
        {
            var host = unit != null ? unit.Host as Building : null;
            Vector2 p = GroundPoint;
            warmth = HeatSource.WarmthAt(p, host, out lanternColdMultiplier);
            outdoors = host == null || unit.IsPerched;
            underLight = LightSource.IsLitAt(p, 0f) || (host != null && warmth == Warmth.WarmHouse);
            var map = MapData.Instance;
            var cell = MapData.WorldToCell(p);
            inWater = outdoors && map != null && map.IsReady && map.IsWater(cell) && !map.IsBridge(cell);
            inShade = !outdoors || TreeNear(cell);
            effects = VillagerInfluences.Collect(this);
            ComputeSpeeds();
        }

        static bool TreeNear(Vector2Int cell)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return false;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var o = map.GetObjectAt(cell + new Vector2Int(dx, dy));
                if (o != null && o.Definition != null && o.Definition.Kind == WorldObjectKind.Tree) return true;
            }
            return false;
        }

        float DefenseShare => Mathf.Clamp01(1f - W.defenseWeatherReduction * stats.Get(StatType.Defense));

        void TickClimate(float hours)
        {
            var w = W;
            var season = KingOfNothing.Core.GameCalendar.Season;
            var weather = WeatherSystem.Instance;
            bool winter = season == Season.Winter || season == Season.WhiteWinter;
            float defense = DefenseShare;
            float prevented = 0f;

            // Wet / Frost
            bool exposedToRain = outdoors && warmth != Warmth.WarmHouse && weather != null && weather.IsRaining;
            bool exposedToStorm = outdoors && weather != null && weather.IsSnowing && season == Season.WhiteWinter;
            if (inWater || exposedToRain || exposedToStorm)
            {
                float dry = w.wetDryHours * defense;
                if (climate.wetHours < dry) prevented += (w.wetDryHours - dry);
                climate.wetHours = Mathf.Max(climate.wetHours, dry);
                climate.frost = exposedToStorm && !inWater && !exposedToRain;
            }
            else if (climate.wetHours > 0f)
            {
                bool drying = !outdoors || warmth == Warmth.NextToHeat || warmth == Warmth.WarmHouse;
                climate.wetHours = Mathf.Max(0f, climate.wetHours - hours * (drying ? 1f : 0.5f));
            }

            // Cold
            if (winter)
            {
                var r = season == Season.WhiteWinter ? w.whiteWinterCold : w.winterCold;
                float rate;
                switch (warmth)
                {
                    case Warmth.WarmHouse: rate = r.warmHouse; break;
                    case Warmth.NextToHeat: rate = r.nextToHeat; break;
                    case Warmth.Indoors: rate = r.indoorsNoFire; break;
                    default:
                        var phase = KingOfNothing.Core.GameCalendar.Phase;
                        rate = phase == DayPhase.Night ? r.openNight : phase == DayPhase.Dusk ? r.openDusk : r.openDawnDay;
                        if (season == Season.Winter && weather != null && weather.IsSnowyDay) rate += r.snowyDayExtra;
                        if (season == Season.WhiteWinter)
                        {
                            float loss = phase == DayPhase.Night ? r.nightHealthLoss : phase == DayPhase.Dusk ? r.duskHealthLoss : 0f;
                            if (loss > 0f) DrainHealth(MaxHealth * loss * hours, "soğuk");
                        }
                        break;
                }
                if (rate > 0f)
                {
                    if (climate.IsWet) rate *= w.wetColdMultiplier;
                    rate *= lanternColdMultiplier * effects.ColdGain;
                    // the Yeti's reader keeps watch with fear through the White Winter (Scroll No.21)
                    if (memory.yetiRead && season == Season.WhiteWinter) rate *= 0.9f;
                    float raw = rate;
                    rate *= defense;
                    prevented += (raw - rate) * hours;
                }
                climate.cold = Mathf.Clamp(climate.cold + rate * hours, 0f, 100f);
            }
            else climate.cold = Mathf.Max(0f, climate.cold + w.offSeasonFall * hours);

            if (climate.cold >= w.freezingAt)
            {
                float share = (season == Season.WhiteWinter ? w.whiteWinterCold : w.winterCold).freezingHealthLoss;
                if (climate.cold >= w.iceColdAt) share *= w.iceColdHealthMultiplier;
                DrainHealth(MaxHealth * share * hours, "soğuk");
            }

            // Heat
            if (season == Season.Summer)
            {
                float hour = KingOfNothing.Core.GameCalendar.Hour;
                var phase = KingOfNothing.Core.GameCalendar.Phase;
                float rate;
                if (inWater) rate = w.heatInWater;
                else if (phase == DayPhase.Night) rate = w.heatNight;
                else if (inShade) rate = w.heatShade;
                else rate = hour >= w.heatPeakStart && hour < w.heatPeakEnd ? w.heatPeakOpen : w.heatDayOpen;
                if (climate.IsWet && rate > w.heatWet) rate = Mathf.Min(rate, w.heatWet);
                if (rate > 0f)
                {
                    float raw = rate;
                    rate *= defense;
                    prevented += (raw - rate) * hours;
                }
                climate.heat = Mathf.Clamp(climate.heat + rate * hours, 0f, 100f);
            }
            else climate.heat = Mathf.Max(0f, climate.heat + w.offSeasonFall * hours);
            if (climate.heat >= w.heatStrokeAt && !climate.heatStroke)
            {
                climate.heatStroke = true;
                AddJournal(JournalLines.HeatStroke);
            }
            else if (climate.heatStroke && climate.heat < w.swelteringAt) climate.heatStroke = false;

            if (prevented > 0f) GainXp(StatType.Defense, prevented * S.defenseWeatherXp);
        }

        /// <summary>Health lost from the body's state (starving, freezing, places). Never during an equipping.</summary>
        void DrainHealth(float amount, string cause)
        {
            if (amount <= 0f) return;
            hpCarry += amount;
            if (hpCarry < 1f) return;
            float whole = Mathf.Floor(hpCarry);
            hpCarry -= whole;
            LoseHealth(whole, cause);
        }

        void TickPlaces(float hours, bool sleeping, bool inChurch)
        {
            if (effects.HealthPerHour > 0f) Heal(effects.HealthPerHour * hours, null, false);
            else if (effects.HealthPerHour < 0f) DrainHealth(-effects.HealthPerHour * hours, "yer");
            // Resting in the church (also priests: after Sacrifice only another priest or the church heals them)
            if (inChurch) Heal(S.churchRestPerHour * hours, null, false);
            // Sleeping under a Night Lantern's light
            if (sleeping && memory.sleptUnderLantern) Heal(C.lanternSleepHeal * hours, null, false);
        }

        // ------------------------------------------------------------------ speed layers

        void ComputeSpeeds()
        {
            var w = W;
            float now = KingOfNothing.World.Buildings.GameClock.Now;
            // Layer 1: sources (summed differences, clamped x0.3 .. x1.6)
            float walkSrc = effects.WalkSource, workSrc = effects.WorkSource;
            if (now < memory.essenceUntil)
            {
                if (memory.essenceKind == (int)NectarKind.Step) walkSrc += C.stepNectarWalk;
                if (memory.essenceKind == (int)NectarKind.Work) workSrc += C.workNectarWork - 1f;
            }
            if (now < memory.drunkUntil) workSrc += C.nectarDrunkWork - 1f;
            if (wound)
            {
                walkSrc += C.woundSpeed - 1f;
                workSrc += C.woundSpeed - 1f;
            }
            float slow = Status != null ? Status.SlowMultiplier : 1f;
            walkSrc += slow - 1f;
            workSrc += slow - 1f;
            float layer1Walk = Mathf.Clamp(1f + walkSrc, 0.3f, 1.6f);
            sourceWork = Mathf.Clamp(1f + workSrc, 0.3f, 1.6f);

            // Layer 2: stat and milestones (walk)
            float walk = S.Speed(stats.Get(StatType.WalkSpeed));
            if (stats.Has(StatType.WalkSpeed, 5) && Time.time < memory.commandBoostUntil) walk *= 1f + S.agileBonus;
            if (stats.Has(StatType.WalkSpeed, 10) && needs.Health.Normalized < S.messengerThreshold) walk *= 1f + S.messengerBonus;

            // Layer 3: environment (multiplied, never below x0.5)
            float envWalk = effects.WalkEnvironment;
            float work = 1f;
            var weather = WeatherSystem.Instance;
            var season = KingOfNothing.Core.GameCalendar.Season;
            var phase = KingOfNothing.Core.GameCalendar.Phase;
            if (outdoors)
            {
                if (weather != null && weather.IsRaining)
                {
                    envWalk *= w.rainWalk;
                    if (!stats.Has(StatType.Farming, 15)) work *= w.rainWork;
                }
                if (weather != null && weather.IsSnowyDay && season == Season.Winter) envWalk *= w.snowWalk;
                if (season == Season.Winter || season == Season.WhiteWinter)
                {
                    var table = season == Season.WhiteWinter ? w.whiteWinterSlowness : w.winterSlowness;
                    float m = phase == DayPhase.Dawn ? table.x : phase == DayPhase.Day ? table.y : phase == DayPhase.Dusk ? table.z : table.w;
                    envWalk *= m;
                    work *= m;
                }
                if (phase == DayPhase.Night && !underLight && season != Season.WhiteWinter) work *= w.darkWorkMultiplier;
                if (climate.cold >= w.shiveringAt) work *= w.shiveringWork;
                if (climate.heat >= w.swelteringAt) work *= w.swelteringWork;
            }
            if (climate.heatStroke)
            {
                envWalk *= w.heatStrokeSpeed;
                work *= w.heatStrokeSpeed;
            }
            if (climate.cold >= w.iceColdAt)
            {
                envWalk *= w.iceColdSpeed;
                work *= w.iceColdSpeed;
            }
            if (needs.Health.Normalized < 0.25f) envWalk *= C.limpSpeed;
            if (memory.sleepDay == KingOfNothing.Core.GameCalendar.Day && memory.sleptHours < C.restedHours && KingOfNothing.Core.GameCalendar.Hour >= W.morningHour)
                work *= C.fatigueWork;
            if (now < memory.deepSleepUntil) work *= C.fatigueWork;
            if (MoodBand <= MoodBand.Critical) work *= C.criticalMoodWork;
            envWork = Mathf.Max(0.5f, work);
            walkSpeed = layer1Walk * walk * Mathf.Max(0.5f, envWalk);
        }

        /// <summary>Walk speed multiplier after the three speed layers.</summary>
        public float WalkMultiplier => walkSpeed;

        /// <summary>Work speed of a work stat: sources x H(stat) and milestones x environment.</summary>
        public float WorkSpeed(StatType stat)
        {
            float s = sourceWork * S.Speed(Mathf.Max(1, stats.Get(stat))) * envWork;
            if (stats.Has(StatType.Hunger, 15) && needs.Satiety.Normalized < S.hungryWolfThreshold) s *= 1f + S.hungryWolfBonus;
            if (IsSlave && StatInfo.IsHeavyWork(stat)) s *= C.slaveHeavyWork;
            if (training.carefulUntil > KingOfNothing.World.Buildings.GameClock.Now) s *= C.carefulWork;
            return s;
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (dead || unit == null) return;
            FlushXpPopups();
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float hours = KingOfNothing.World.Buildings.GameClock.HoursFromSeconds(dt);
            if (Time.time >= nextContext)
            {
                nextContext = Time.time + 0.5f + UnityEngine.Random.value * 0.1f;
                RefreshContext();
                UpdateFeedbackStates();
            }
            bool sleeping = Brain != null && Brain.IsSleeping;
            bool resting = Brain != null && Brain.Activity == Activity.Recreation;
            bool working = Brain != null && (Brain.Activity == Activity.Working || Brain.Activity == Activity.Healing);
            bool inChurch = unit.Host is Building b && b.Type == BuildingType.Church && !working;
            UpdateMaxHealth(true);
            TickSatiety(hours, sleeping);
            TickMood(hours, sleeping, resting, working);
            TickClimate(hours);
            TickPlaces(hours, sleeping, inChurch);
            TickHealthMilestones();
            TickWalking();
            TickEssence();
            unit.SpeedModifier = walkSpeed;
            if (sleeping) memory.sleepDay = KingOfNothing.Core.GameCalendar.Day;
        }

        void TickWalking()
        {
            Vector2 p = transform.position;
            if (unit.IsMoving && !unit.IsHidden)
            {
                float step = (p - lastPosition).magnitude;
                if (step < 2f)
                {
                    walkedCells += step;
                    if (walkedCells >= 1f)
                    {
                        float whole = Mathf.Floor(walkedCells);
                        walkedCells -= whole;
                        GainXp(StatType.WalkSpeed, whole * S.walkXpPerCell);
                    }
                }
            }
            lastPosition = p;
        }

        void TickEssence()
        {
            float now = KingOfNothing.World.Buildings.GameClock.Now;
            // Picked Night Lantern essence wilts in 12 hours and cannot be stored
            for (int i = inventory.Count - 1; i >= 0; i--)
            {
                var item = inventory[i];
                if (item != null && item.id == ItemIds.Nectar && now - item.takenAt >= C.nectarWiltHours) inventory.RemoveAt(i);
            }
        }

        void TickHealthMilestones()
        {
            int today = KingOfNothing.Core.GameCalendar.Day;
            // Second Wind (Health 5): once a day below 30%
            if (stats.Has(StatType.Health, 5) && memory.secondWindDay != today && needs.Health.Normalized < S.secondWindThreshold && needs.Health.current > 0f)
            {
                memory.secondWindDay = today;
                AddHealOverTime(MaxHealth * S.secondWindHeal, S.secondWindSeconds);
            }
            if (memory.shieldAmount > 0f && Time.time > memory.shieldUntil) memory.shieldAmount = 0f;
            TickHealOverTime();
            // A fight ends 10 seconds after the last hit
            if (memory.inFight && Time.time - memory.lastCombatTime > 10f)
            {
                memory.inFight = false;
                memory.firstHitTaken = false;
                memory.firstStrikeDone = false;
            }
        }

        readonly List<Vector2> hots = new List<Vector2>();

        public void AddHealOverTime(float amount, float seconds)
        {
            if (amount <= 0f) return;
            hots.Add(new Vector2(amount, amount / Mathf.Max(0.1f, seconds)));
        }

        void TickHealOverTime()
        {
            float dt = Time.deltaTime;
            for (int i = hots.Count - 1; i >= 0; i--)
            {
                var h = hots[i];
                float step = Mathf.Min(h.x, h.y * dt);
                h.x -= step;
                needs.Health.Change(step);
                if (h.x <= 0.001f) hots.RemoveAt(i);
                else hots[i] = h;
            }
        }

        // ------------------------------------------------------------------ day counters

        void OnDayPassed(int day)
        {
            mood.sleepHoursToday = 0f;
        }

        void OnMorning(int day)
        {
            if (dead) return;
            // Unrested: less than 4 hours of sleep
            if (memory.sleptHours > 0.01f && memory.sleptHours < C.restedHours)
            {
                AddMood(-C.unrestedMood);
                AddJournal(JournalLines.Unrested);
            }
            if (memory.sleptOnHill) memory.hillBonusUntil = KingOfNothing.World.Buildings.GameClock.Now + 24f - W.morningHour;
            if (memory.sleptInPlain && Dice.Chance(C.plainDeepSleepChance)) memory.deepSleepUntil = KingOfNothing.World.Buildings.GameClock.Now + 18f;
            memory.sleptHours = 0f;
            memory.sleptUnderLantern = false;
            memory.sleptOnHill = false;
            memory.sleptInPlain = false;
            // Fresh Awakening (Health 10), Born from Ashes title
            if (stats.Has(StatType.Health, 10)) Heal(S.freshAwakening, null, false);
            if (titles.Wears(TitleType.BornFromAshes)) Heal(C.bornFromAshesHeal, null, false);
            CheckSlaveRights();
        }

        void CheckSlaveRights() { }

        // ------------------------------------------------------------------ death

        /// <summary>Kingdom death: the village mourns, the inscription falls where the villager died.</summary>
        public void Die(string cause, Unit killer)
        {
            if (dead) return;
            dead = true;
            needs.Health.Set(0f);
            Vector2 spot = GroundPoint;
            var killerVillager = killer != null ? killer.Villager : null;
            if (killerVillager != null && killerVillager != this)
            {
                // Killing a villager
                if (killerVillager.titles.Earn(TitleType.Kinslayer)) killerVillager.OnTitleEarned(TitleType.Kinslayer);
            }
            if (unit != null && unit.Carrier != null && unit.Carrier.IsHolding) unit.Carrier.DropHere();
            if (unit != null && unit.Host is Building host) host.Release(unit);
            DropInventory(spot);
            DropRemains(spot);
            // Hired warriors are not of the kingdom: no grave, no grief, no kingdom death; the merchants remember a mercenary
            if (IsHired)
            {
                if (origin == VillagerOrigin.Mercenary) KingOfNothing.Economy.Reputation.Change(-2f, "Paralı asker öldü");
                if (memory.carriedGold > 0 && C.goldCoin != null && KingOfNothing.World.MapData.Instance != null)
                    KingOfNothing.World.Objects.ItemDropper.Drop(new List<KingOfNothing.World.DropEntry> { new KingOfNothing.World.DropEntry(C.goldCoin, memory.carriedGold) },
                        new RectInt(KingOfNothing.World.MapData.WorldToCell(spot), Vector2Int.one), null, KingOfNothing.World.MapData.Instance);
                memory.carriedGold = 0;
                Died?.Invoke(this);
                Destroy(gameObject);
                return;
            }
            Graveyard.Record(this);
            foreach (var other in All.ToArray())
            {
                if (other == null || other == this || other.dead) continue;
                float d2 = (other.GroundPoint - spot).sqrMagnitude;
                bool near = d2 <= 9f;
                other.AddMood(near ? -C.deathNearMood : -C.deathMood);
                if (other.role == VillagerRole.Bard) other.AddJournal(JournalLines.OzanDeath);
                else other.AddJournal(JournalLines.Format(near ? JournalLines.DeathNear : JournalLines.Death, DisplayName));
                // All villagers stop a moment and look that way
                if (other.unit != null) other.unit.Face(spot - other.GroundPoint);
                BodyLanguage.Play(other, BodyCue.Bow, 1.5f, true);
                if (near) other.Say(PH.SymBrokenHeart, 0.5f);
            }
            Died?.Invoke(this);
            Debug.Log($"[Villager] {DisplayName} died ({cause}).", this);
            Destroy(gameObject);
        }
    }

    public partial class Villager
    {
        /// <summary>Raised when a villager leaves the kingdom alive (freed, contract over, run away).</summary>
        public static event Action<Villager> Left;

        /// <summary>Walks out of the kingdom for good (not a death).</summary>
        public void Leave()
        {
            if (dead) return;
            dead = true;
            if (unit != null && unit.Carrier != null && unit.Carrier.IsHolding) unit.Carrier.DropHere();
            if (unit != null && unit.Host is Building host) host.Release(unit);
            DropInventory(GroundPoint);
            Left?.Invoke(this);
            Destroy(gameObject);
        }

        /// <summary>Where one of the player's characters dies, a skull and bones always stay behind.</summary>
        void DropRemains(Vector2 spot)
        {
            var map = KingOfNothing.World.MapData.Instance;
            if (map == null) return;
            var remains = new List<KingOfNothing.World.DropEntry>();
            if (C.skull != null) remains.Add(new KingOfNothing.World.DropEntry(C.skull, 1));
            if (C.smallBone != null) remains.Add(new KingOfNothing.World.DropEntry(C.smallBone, 2));
            if (remains.Count == 0) return;
            KingOfNothing.World.Objects.ItemDropper.Drop(remains, new RectInt(KingOfNothing.World.MapData.WorldToCell(spot), Vector2Int.one), null, map);
        }

        /// <summary>The small things he carried stay where he fell or left (an Ancient Inscription too).</summary>
        void DropInventory(Vector2 spot)
        {
            var map = KingOfNothing.World.MapData.Instance;
            foreach (var item in inventory.ToArray())
            {
                if (item == null) continue;
                if (item.id == ItemIds.Scroll || item.id == ItemIds.Inscription) KingOfNothing.Lore.ScrollObject.Spawn(item.scroll, spot);
                else
                {
                    var def = ItemNames.Definition(item.id);
                    if (def != null && map != null)
                        KingOfNothing.World.Objects.ItemDropper.Drop(new List<KingOfNothing.World.DropEntry> { new KingOfNothing.World.DropEntry(def, item.Count) },
                            new RectInt(KingOfNothing.World.MapData.WorldToCell(spot), Vector2Int.one), null, map);
                }
            }
            inventory.Clear();
            RefreshInventoryCarry();
        }
    }

    /// <summary>Special inventory ids (items that are not map objects).</summary>
    public static class ItemIds
    {
        public const string Scroll = "scroll";
        public const string Inscription = "inscription";
        public const string Nectar = "nectar";
        public const string WaterBucket = "water_bucket";
    }

    /// <summary>The five Night Lantern essences.</summary>
    public enum NectarKind
    {
        Work = 0,
        Step = 1,
        Defense = 2,
        Attack = 3,
        Knowledge = 4,
    }
}
