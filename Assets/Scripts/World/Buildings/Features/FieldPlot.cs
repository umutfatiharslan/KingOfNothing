using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.World.Buildings
{
    public enum CropKind
    {
        Grain = 0,
        Vegetable = 1,
    }

    public enum FieldStage
    {
        /// <summary>Not tilled yet (or the snow of a White Winter took the crop).</summary>
        Untilled = 0,
        /// <summary>Ready for a seed.</summary>
        Tilled = 1,
        Growing = 2,
        Ripe = 3,
    }

    /// <summary>
    /// A field (Tarla; Zaman: crops, Stat Tablosu: Farming). Chosen per field: GRAIN (bread in the bakery) or
    /// VEGETABLE. Farmers till it (work points), sow one seed from the stores (not in Winter), water it if the sower
    /// is below Farming 10 (every 48 hours, 24 in Summer; an unwatered crop does not grow but does not die), and
    /// harvest it when ripe. Growth: 48 hours x the sower's growth multiplier x the season (Autumn x1, Winter x0,
    /// Spring x1.5, Summer x1.1); a White Winter takes the crop. In a Summer drought of 5+ an unwatered field withers
    /// (no growth until watered).
    /// </summary>
    public class FieldPlot : BuildingFeature
    {
        [Serializable]
        class State
        {
            public int crop;
            public int stage;
            public float points;
            public float growth;
            public float needHours = 48f;
            public float lastWatered = -1000f;
            public bool needsWater;
            public bool abundant;
            public bool soilBonus;
            public bool fertile;
            public bool withered;
            public int wateredDay = -10;
        }

        State st = new State();
        PlaceholderVisual cropVisual;
        SpriteRenderer barBack, barFill;
        float lastSaved;

        public override string Key => "field";
        public CropKind Crop => (CropKind)st.crop;
        public FieldStage Stage => (FieldStage)st.stage;
        public bool Withered => st.withered;
        public bool Fertile => st.fertile;
        public float Ripeness => st.stage == (int)FieldStage.Ripe ? 1f : st.stage == (int)FieldStage.Growing ? Mathf.Clamp01(st.growth / Mathf.Max(1f, st.needHours)) : 0f;
        static WorldRules R => WorldRules.Current;

        public SpawnableDefinition Product => Crop == CropKind.Grain ? CharacterSettings.Current.grain : CharacterSettings.Current.vegetable;

        /// <summary>The crop needs water now (an unwatered crop does not grow).</summary>
        public bool Thirsty
        {
            get
            {
                if (st.withered) return true;
                if (Stage != FieldStage.Growing || !st.needsWater) return false;
                float every = GameCalendar.Season == Season.Summer ? R.waterEveryHoursSummer : R.waterEveryHours;
                return GameClock.Now - st.lastWatered >= every;
            }
        }

        public bool CanPlantNow => Stage == FieldStage.Tilled && !GameCalendar.IsWinterLike;
        public bool NeedsTilling => Stage == FieldStage.Untilled;
        public bool IsRipe => Stage == FieldStage.Ripe;
        public bool Usable => Host != null && Host.IsUsable;

        protected override void OnAttached()
        {
            GameCalendar.DayStarted += OnDayStarted;
            GameCalendar.SeasonStarted += OnSeasonStarted;
            RefreshVisual();
        }

        void OnDestroy()
        {
            GameCalendar.DayStarted -= OnDayStarted;
            GameCalendar.SeasonStarted -= OnSeasonStarted;
        }

        // ------------------------------------------------------------------ work

        public void SetCrop(CropKind kind)
        {
            if (Stage == FieldStage.Growing || Stage == FieldStage.Ripe) return;
            st.crop = (int)kind;
            Touch(true);
        }

        /// <summary>A tilling swing. True when the field is tilled.</summary>
        public bool Till(int power)
        {
            if (Stage != FieldStage.Untilled) return true;
            st.points += power;
            if (st.points >= R.fieldTillPoints)
            {
                st.points = 0f;
                st.stage = (int)FieldStage.Tilled;
                Effects.Play(FxKind.Dust, Host.GroundPoint, 0.8f, new Color(0.55f, 0.42f, 0.28f, 0.9f));
            }
            Touch(true);
            return Stage != FieldStage.Untilled;
        }

        /// <summary>The seed goes in: the sower decides the growth speed and whether the crop needs watering.</summary>
        public bool Plant(Villager sower)
        {
            if (!CanPlantNow) return false;
            int farming = sower != null ? sower.Stats.Get(StatType.Farming) : 1;
            float mult = StatEffects.GrowthMultiplier(farming);
            if (st.soilBonus) mult *= 1f + R.soilFeederBonus;
            if (st.fertile) mult *= 1f + R.fertileBonus;
            st.needHours = R.cropGrowthHours / Mathf.Max(0.1f, mult);
            st.growth = 0f;
            st.soilBonus = false;
            st.stage = (int)FieldStage.Growing;
            // Soil Feeder (Farming 10): watered once at planting, never again
            st.needsWater = sower == null || !sower.Stats.Has(StatType.Farming, 10);
            st.lastWatered = GameClock.Now;
            st.abundant = sower != null && sower.Stats.Has(StatType.Farming, 15);
            sower?.GainXp(StatType.Farming, StatSettings.Current.harvestXpPerProduct);
            Touch(true);
            return true;
        }

        public void Water(Villager by)
        {
            st.lastWatered = GameClock.Now;
            st.wateredDay = GameCalendar.Day;
            st.withered = false;
            Effects.Play(FxKind.WaterSplash, Host.GroundPoint + new Vector2(0f, 0.4f), 0.7f);
            by?.GainXp(StatType.Farming, 10f);
            Touch(true);
        }

        /// <summary>A harvesting swing. Returns true when the harvest is done (products dropped next to the field).</summary>
        public bool Harvest(int power, Villager harvester)
        {
            if (Stage != FieldStage.Ripe) return true;
            st.points += power;
            if (st.points < R.fieldHarvestPoints)
            {
                Touch(false);
                return false;
            }
            st.points = 0f;
            var product = Product;
            float amount = R.fieldProducts * (1f + StatEffects.HarvestBonus(harvester));
            int products = Dice.RoundByChance(amount);
            var drops = new List<DropEntry>();
            bool doubled = harvester != null && harvester.Stats.Has(StatType.Farming, 15) && Dice.Chance(0.2f);
            if (product != null && products > 0)
            {
                drops.Add(new DropEntry(product, products));
                // Abundant Ear (Farming 15): sometimes twice the products (two piles)
                if (doubled) drops.Add(new DropEntry(product, products));
            }
            // Harvest Calendar (Farming 5): sometimes the seed comes back
            var seed = CharacterSettings.Current.seed;
            if (seed != null && harvester != null && harvester.Stats.Has(StatType.Farming, 5) && Dice.Chance(R.seedRecoveryChance)) drops.Add(new DropEntry(seed, 1));
            var map = MapData.Instance;
            if (map != null && drops.Count > 0) ItemDropper.Drop(drops, Host.Area, Host.transform.parent, map);
            if (harvester != null)
            {
                harvester.GainXp(StatType.Farming, StatSettings.Current.harvestXpPerProduct * Mathf.Max(1, products * (doubled ? 2 : 1)));
                harvester.CountTitle(TitleCounter.Harvests);
                // Soil Feeder (Farming 10): the next crop of this field grows faster
                if (harvester.Stats.Has(StatType.Farming, 10)) st.soilBonus = true;
            }
            st.stage = (int)FieldStage.Tilled;
            st.growth = 0f;
            st.withered = false;
            Touch(true);
            return true;
        }

        /// <summary>Mother Earth (Farming 20): fertile soil for good, or a crop ripened at once.</summary>
        public void MakeFertile()
        {
            st.fertile = true;
            Touch(true);
        }

        public void RipenNow()
        {
            if (Stage != FieldStage.Growing) return;
            st.growth = st.needHours;
            st.stage = (int)FieldStage.Ripe;
            Effects.Play(FxKind.Heal, Host.GroundPoint + new Vector2(0f, 0.5f), 1f);
            Touch(true);
        }

        /// <summary>Fire: a withered or ripe field burns; the crop is lost.</summary>
        public void Burn()
        {
            if (Stage == FieldStage.Growing || Stage == FieldStage.Ripe)
            {
                st.stage = (int)FieldStage.Untilled;
                st.growth = 0f;
                st.withered = false;
                Touch(true);
            }
        }

        public bool Flammable => st.withered || Stage == FieldStage.Ripe;

        // ------------------------------------------------------------------ time

        void Update()
        {
            if (Host == null) return;
            if (Usable && Stage == FieldStage.Growing && !Thirsty)
            {
                float season = R.CropGrowth(GameCalendar.Season, st.abundant);
                st.growth += GameClock.HoursFromSeconds(Time.deltaTime) * season;
                if (st.growth >= st.needHours)
                {
                    st.stage = (int)FieldStage.Ripe;
                    Touch(true);
                }
                else if (st.growth - lastSaved >= 1f)
                {
                    lastSaved = st.growth;
                    Touch(false);
                }
            }
            RefreshVisual();
        }

        void OnDayStarted(int day)
        {
            // Summer drought: an unwatered field withers (one watering protects a day)
            if (GameCalendar.Season == Season.Summer && WeatherSystem.CurrentDrought >= R.witherDrought && (Stage == FieldStage.Growing || Stage == FieldStage.Ripe))
            {
                if (st.wateredDay < day - Mathf.CeilToInt(R.wateredDays) && !st.withered)
                {
                    st.withered = true;
                    Touch(true);
                }
            }
        }

        void OnSeasonStarted(Season season)
        {
            // The White Winter takes every crop: the fields lie flat under the snow
            if (season != Season.WhiteWinter) return;
            st.stage = (int)FieldStage.Untilled;
            st.growth = 0f;
            st.points = 0f;
            st.withered = false;
            Touch(true);
        }

        void Touch(bool now)
        {
            if (now) lastSaved = st.growth;
            Changed();
        }

        // ------------------------------------------------------------------ look

        static readonly Color Soil = new Color(0.545f, 0.42f, 0.243f);
        static readonly Color TilledSoil = new Color(0.42f, 0.31f, 0.18f);
        static readonly Color SnowCover = new Color(0.93f, 0.95f, 0.96f);
        static readonly Color Young = new Color(0.45f, 0.68f, 0.35f);
        static readonly Color RipeGrain = new Color(0.91f, 0.79f, 0.35f);
        static readonly Color RipeVegetable = new Color(0.38f, 0.62f, 0.25f);
        static readonly Color WitheredColor = new Color(0.79f, 0.71f, 0.42f);

        void RefreshVisual()
        {
            if (Host == null) return;
            var basePh = Host.Placeholder;
            bool snowy = GameCalendar.IsWinterLike && WeatherSystem.Instance != null && WeatherSystem.Instance.IsSnowyDay;
            if (basePh != null)
            {
                basePh.SetColor(snowy || GameCalendar.Season == Season.WhiteWinter ? SnowCover : Stage == FieldStage.Untilled ? Soil : TilledSoil);
                basePh.SetLabelText(LabelText);
            }
            bool showCrop = Stage == FieldStage.Growing || Stage == FieldStage.Ripe;
            if (showCrop && cropVisual == null)
            {
                var go = new GameObject("Crop");
                go.transform.SetParent(transform, false);
                cropVisual = PlaceholderVisual.Attach(go, Crop == CropKind.Grain ? PH.CropGrain : PH.CropVegetable, 1f, new Vector2(0f, 0.25f), false, 1);
                cropVisual.SetLabelVisible(false);
            }
            if (cropVisual != null)
            {
                cropVisual.SetVisible(showCrop);
                if (showCrop)
                {
                    cropVisual.SetId(Crop == CropKind.Grain ? PH.CropGrain : PH.CropVegetable);
                    cropVisual.SetLabelVisible(false);
                    float grow = Stage == FieldStage.Ripe ? 1f : Mathf.Lerp(0.25f, 0.95f, Ripeness);
                    cropVisual.SetScale(grow);
                    cropVisual.SetColor(st.withered ? WitheredColor : Stage == FieldStage.Ripe ? (Crop == CropKind.Grain ? RipeGrain : RipeVegetable) : Young);
                    cropVisual.UpdateSorting();
                }
            }
            UpdateRipenessBar(showCrop && Stage == FieldStage.Growing && SomeoneKnowsRipeness());
        }

        /// <summary>Harvest Calendar (Farming 5): a small ripeness bar over the field.</summary>
        void UpdateRipenessBar(bool show)
        {
            if (!show)
            {
                if (barBack != null) barBack.enabled = barFill.enabled = false;
                return;
            }
            if (barBack == null)
            {
                barBack = MakeBar("Ripeness Back", new Color(0.15f, 0.12f, 0.1f, 0.8f), 0);
                barFill = MakeBar("Ripeness Fill", new Color(0.9f, 0.78f, 0.3f, 1f), 1);
            }
            barBack.enabled = barFill.enabled = true;
            float w = Mathf.Max(1f, Host.Footprint.x * 0.6f);
            var top = Host.GroundPoint + new Vector2(0f, Host.Footprint.y * 0.9f);
            barBack.transform.position = new Vector3(top.x, top.y, 0f);
            barBack.transform.localScale = new Vector3(w, 0.08f, 1f);
            float share = Ripeness;
            barFill.transform.position = new Vector3(top.x - w * 0.5f + w * share * 0.5f, top.y, 0f);
            barFill.transform.localScale = new Vector3(w * share, 0.06f, 1f);
        }

        SpriteRenderer MakeBar(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = KingOfNothing.Utilities.ProceduralSprites.Square;
            r.color = color;
            r.sortingOrder = short.MaxValue - 40 + order;
            return r;
        }

        static float knowsCheckAt;
        static bool knows;

        static bool SomeoneKnowsRipeness()
        {
            if (Time.time < knowsCheckAt) return knows;
            knowsCheckAt = Time.time + 2f;
            knows = false;
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && v.Stats.Has(StatType.Farming, 5)) { knows = true; break; }
            return knows;
        }

        string LabelText
        {
            get
            {
                string crop = Crop == CropKind.Grain ? "Tahıl" : "Sebze";
                switch (Stage)
                {
                    case FieldStage.Untilled: return $"Tarla ({crop}) · sürülmedi";
                    case FieldStage.Tilled: return $"Tarla ({crop}) · tohum bekliyor";
                    case FieldStage.Ripe: return st.withered ? $"Tarla ({crop}) · kurudu" : $"Tarla ({crop}) · olgun";
                    default: return st.withered ? $"Tarla ({crop}) · kurudu" : Thirsty ? $"Tarla ({crop}) · susuz" : $"Tarla ({crop}) · büyüyor";
                }
            }
        }

        public override string Save() => JsonUtility.ToJson(st);

        public override void Load(string json)
        {
            var s = FromJson<State>(json);
            if (s != null) st = s;
            RefreshVisual();
        }

        public override void Describe(List<string> lines)
        {
            lines.Add(LabelText);
            if (st.fertile) lines.Add("Toprak Ana'nın bereketli toprağı.");
            if (Stage == FieldStage.Tilled && GameCalendar.IsWinterLike) lines.Add("Kışın ekilmez.");
            if (GameModeManager.IsDeveloperMode && Stage == FieldStage.Growing)
                lines.Add($"Büyüme: {st.growth:0.#} / {st.needHours:0.#} saat" + (st.needsWater ? " · sulanmalı" : ""));
        }
    }
}
