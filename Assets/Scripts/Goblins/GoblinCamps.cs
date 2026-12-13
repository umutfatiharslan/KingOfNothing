using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Objects;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>A mud-and-bone goblin house or a tree-trunk watchtower of a camp: hit without a hit roll, looted when it falls.</summary>
    public class GoblinStructure : WorldObject, ICombatTarget, IHealthDisplay
    {
        public static readonly List<GoblinStructure> All = new List<GoblinStructure>();

        public int CampId { get; private set; }
        public bool Tower { get; private set; }
        public int Index { get; private set; }
        float health, maxHealth;
        PlaceholderVisual placeholder;
        SpriteRenderer sprite;

        public static GoblinStructure Create(int campId, bool tower, int index, Vector2Int cell, float hp, float maxHp)
        {
            var s = GoblinSettings.Current;
            var def = tower ? s.towerDefinition : s.houseDefinition;
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<SpawnableDefinition>();
                def.hideFlags = HideFlags.DontSave;
                def.RuntimeSetup(tower ? "Gözcü Kulesi" : "Goblin Evi", tower ? new Vector2Int(1, 1) : new Vector2Int(2, 2), tower ? PH.GoblinTower : PH.GoblinHouse, WorldObjectKind.Decoration);
            }
            var go = new GameObject(tower ? "Goblin Tower" : "Goblin House");
            var gs = go.AddComponent<GoblinStructure>();
            gs.CampId = campId;
            gs.Tower = tower;
            gs.Index = index;
            gs.maxHealth = Mathf.Max(1f, maxHp);
            gs.health = Mathf.Clamp(hp, 1f, gs.maxHealth);
            // registered on the map grid (paths go around it) but not part of the edited map file
            gs.Initialize(def, cell, Vector2.zero, MapData.Instance);
            go.transform.position = new Vector3(gs.GroundPoint.x, gs.GroundPoint.y, go.transform.position.z);
            gs.BuildLook(def);
            All.Add(gs);
            return gs;
        }

        void BuildLook(SpawnableDefinition def)
        {
            var frames = def.Frames;
            if (frames != null && frames.Length > 0 && frames[0] != null)
            {
                var child = new GameObject("Sprite");
                child.transform.SetParent(transform, false);
                sprite = child.AddComponent<SpriteRenderer>();
                sprite.sprite = frames[0];
                float sc = def.VisualScale;
                child.transform.localScale = new Vector3(sc, sc, 1f);
                child.transform.localPosition = new Vector3(0f, (frames[0].bounds.extents.y - frames[0].bounds.center.y - def.GroundInset) * sc, 0f);
                sprite.color = GoblinSettings.Current.structureTint;
                sprite.sortingOrder = MapSorting.Order(GroundPoint.x, GroundPoint.y);
            }
            else placeholder = PlaceholderVisual.Attach(gameObject, def.PlaceholderId, 1f);
            InvalidateRenderers();
            if (Tower) Effects.Loop(transform, FxKind.FireSmall, new Vector2(0f, placeholder != null ? 2.5f : 2.2f), 0.3f);
        }

        public float Health => health;
        public override string DisplayName => Tower ? "Gözcü Kulesi" : "Goblin Evi";
        public bool IsAlive => this != null && health > 0f;
        public TargetKind TargetKind => TargetKind.Building;
        public bool Moves => false;
        public float CurrentHealth => health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => (Vector3)GroundPoint + new Vector3(0f, Tower ? 2.6f : 1.8f, 0f);
        public bool BarHidden => FogOfWar.IsHidden(GroundPoint);

        public int ReceiveHit(HitInfo hit)
        {
            if (!IsAlive || hit.Training) return 0;
            float damage = hit.Damage * hit.TotalMultiplier * (hit.BuildingMultiplier > 0f ? hit.BuildingMultiplier : 1f);
            return TakeDamage(damage);
        }

        public int TakeDamage(float amount)
        {
            if (!IsAlive || amount <= 0f) return 0;
            float before = health;
            health = Mathf.Max(0f, health - amount);
            HitShake.Play(this);
            HealthBar.NotifyUnit(this);
            Effects.Play(FxKind.Dust, GroundPoint + new Vector2(0f, 0.5f), 0.6f, new Color(0.45f, 0.4f, 0.35f, 0.8f));
            GoblinCamps.StructureHit(this);
            if (health <= 0f)
            {
                GoblinCamps.StructureFell(this);
                All.Remove(this);
                Destroy(gameObject);
            }
            return Mathf.RoundToInt(before - health);
        }

        protected override void OnDestroy()
        {
            All.Remove(this);
            base.OnDestroy();
        }
    }

    /// <summary>One camp of the world (Kamp, Oba or Büyük Oba by its houses).</summary>
    [Serializable]
    public class CampData
    {
        public int id;
        public string name;
        public float x, y;
        public int houses;
        public int towers;
        public bool awake;
        public bool destroyed;
        public bool populated;
        public int lastGrowthDay;
        public float nextRaidDay = -1f;
        public bool leaderAlive = true;
        public bool scrollRolled;
        public bool scrollInLeaderHouse;
        public int pending;
        public List<float> houseHealth = new List<float>();
        public List<float> towerHealth = new List<float>();
        public List<GoblinSave> sleeping = new List<GoblinSave>();

        public Vector2 Center => new Vector2(x, y);
        public bool IsGreat => houses >= GoblinSettings.Current.greatObaAtHouses;
        public bool IsOba => houses >= GoblinSettings.Current.obaAtHouses;
        public string KindName => IsGreat ? "Büyük Obası" : IsOba ? "Obası" : "Kampı";
        public string FullName => $"{name} {KindName}";
    }

    /// <summary>
    /// The goblin camps (Goblinler 5): fixed places of the world that come alive when a player unit comes within 60
    /// cells (as if time had passed) and sleep again when every unit is 100 cells away (saved, removed). A camp grows a
    /// house every 15 days (Spring 8): at 6 houses it becomes an Oba (Camp Chief, half-transformed slaves, a raid every
    /// 5 days with a quarter of its people), at 12 a Great Oba (Great Chief and two Camp Chiefs, a raid every 4 days).
    /// Watchers on the towers throw dynamite. Every fallen house drops gold; when all are gone a burnt ring remains.
    /// </summary>
    public class GoblinCamps : MonoBehaviour
    {
        [Serializable]
        class SavedState
        {
            public List<CampData> camps = new List<CampData>();
        }

        static GoblinCamps instance;
        static readonly List<CampData> camps = new List<CampData>();
        static readonly Dictionary<int, int> groupOf = new Dictionary<int, int>();
        static readonly List<GameObject> rings = new List<GameObject>();
        float nextCheck;

        static GoblinSettings S => GoblinSettings.Current;
        public static IReadOnlyList<CampData> All => camps;

        static readonly string[] Places =
        {
            "Kara Tepe", "Çürük Dere", "Kemik Yamaç", "Kızıl Sırt", "Sisli Çukur", "Kül Ova", "Dikenli Koru", "Taş Gözü", "Ölü Söğüt",
            "Paslı Kaya", "Kuru Pınar", "Yanık Koru", "Çatlak Yar", "Kurt İni", "Leş Düzü",
        };

        public static GoblinCamps Ensure()
        {
            if (instance != null) return instance;
            var host = GameClock.Ensure().gameObject;
            instance = host.GetComponent<GoblinCamps>();
            if (instance == null) instance = host.AddComponent<GoblinCamps>();
            return instance;
        }

        void OnEnable()
        {
            instance = this;
            GameCalendar.DayStarted += OnDay;
            CharacterSave.Saving += OnSaving;
            CharacterSave.Loaded += OnLoaded;
            CharacterSave.NewGameStarted += Clear;
        }

        void OnDisable()
        {
            GameCalendar.DayStarted -= OnDay;
            CharacterSave.Saving -= OnSaving;
            CharacterSave.Loaded -= OnLoaded;
            CharacterSave.NewGameStarted -= Clear;
            if (instance == this) instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            camps.Clear();
            groupOf.Clear();
            rings.Clear();
            instance = null;
        }

        /// <summary>A new camp of the world (world creation).</summary>
        public static CampData Create(Vector2 at, int houses, System.Random rng = null)
        {
            Ensure();
            var c = new CampData
            {
                id = camps.Count + 1,
                name = Places[Dice.Range(0, Places.Length - 1, rng)],
                x = at.x,
                y = at.y,
                houses = Mathf.Clamp(houses, 1, S.maxHouses),
                lastGrowthDay = GameCalendar.Day,
            };
            c.towers = c.IsGreat ? Dice.Range(1, 3, rng) + 1 : c.IsOba ? Dice.Range(1, 2, rng) : Dice.Chance(0.5f, rng) ? 1 : 0;
            camps.Add(c);
            return c;
        }

        public static CampData Get(int id)
        {
            foreach (var c in camps) if (c.id == id) return c;
            return null;
        }

        void Update()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 2f;
            foreach (var c in camps)
            {
                if (c.destroyed) continue;
                float d = NearestPlayerDistance(c.Center);
                if (!c.awake && d <= S.campMaterializeDistance) Materialize(c);
                else if (c.awake && d > S.campSleepDistance) Sleep(c);
            }
        }

        static float NearestPlayerDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead) best = Mathf.Min(best, Vector2.Distance(v.GroundPoint, p));
            return best;
        }

        // ------------------------------------------------------------------ waking and sleeping

        /// <summary>
        /// Radius of the village circle: grows with the number of houses (a bigger goblin village spreads wider), but
        /// the houses never scatter far.
        /// </summary>
        static float VillageRadius(CampData c) => S.campRadiusBase + S.campRadiusPerHouse * Mathf.Sqrt(Mathf.Max(1, c.houses));

        /// <summary>
        /// A house somewhere inside the village circle around the centre (random but the same for the same camp and
        /// house), on free land, a little apart from the houses already standing.
        /// </summary>
        static Vector2Int HouseCell(CampData c, int i)
        {
            var map = MapData.Instance;
            float radius = VillageRadius(c);
            var rng = new System.Random(c.id * 7919 + i * 104729);
            Vector2Int best = MapData.WorldToCell(c.Center);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                // uniform in the disc, a little denser towards the middle
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float d = radius * Mathf.Pow((float)rng.NextDouble(), 0.6f);
                var p = c.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                var cell = MapData.WorldToCell(p);
                if (attempt == 0) best = cell;
                if (map == null || !map.IsReady) return cell;
                if (!map.InBounds(cell) || !map.IsLand(cell) || map.IsAreaBlocked(new RectInt(cell, new Vector2Int(2, 2)))) continue;
                bool crowded = false;
                foreach (var other in GoblinStructure.All)
                    if (other != null && other.CampId == c.id && (other.GroundPoint - p).sqrMagnitude < S.campHouseGap * S.campHouseGap) { crowded = true; break; }
                if (crowded) continue;
                return cell;
            }
            return best;
        }

        /// <summary>Towers stand on the edge of the village circle, spread around it.</summary>
        static Vector2Int TowerCell(CampData c, int i)
        {
            var rng = new System.Random(c.id * 31337 + i * 13);
            float angle = i * Mathf.PI * 2f / Mathf.Max(1, c.towers) + (float)rng.NextDouble() * 0.8f;
            float r = VillageRadius(c) + 2f;
            return MapData.WorldToCell(c.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
        }

        static void Materialize(CampData c)
        {
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            c.awake = true;
            var s = S;
            while (c.houseHealth.Count < c.houses) c.houseHealth.Add(s.houseHealth.Roll());
            while (c.towerHealth.Count < c.towers) c.towerHealth.Add(s.towerHealth.Roll());
            for (int i = 0; i < c.houseHealth.Count; i++)
            {
                if (c.houseHealth[i] <= 0f) continue;
                var cell = FreeCell(map, HouseCell(c, i), new Vector2Int(2, 2));
                GoblinStructure.Create(c.id, false, i, cell, c.houseHealth[i], Mathf.Max(c.houseHealth[i], s.houseHealth.Average));
            }
            for (int i = 0; i < c.towerHealth.Count; i++)
            {
                if (c.towerHealth[i] <= 0f) continue;
                var cell = FreeCell(map, TowerCell(c, i), Vector2Int.one);
                GoblinStructure.Create(c.id, true, i, cell, c.towerHealth[i], Mathf.Max(c.towerHealth[i], s.towerHealth.Average));
            }
            var grp = GoblinDirector.NewGroup(GroupKind.Camp, c.Center, c.id);
            groupOf[c.id] = grp.id;
            if (c.sleeping.Count > 0)
            {
                foreach (var save in c.sleeping)
                {
                    save.group = grp.id;
                    var g = Goblin.Restore(save);
                    if (g != null) Settle(g, c, g.Watcher ? g.GroundPoint : (Vector2?)null);
                }
                c.sleeping.Clear();
            }
            else if (!c.populated) Populate(c, grp.id);
            // grown while nobody looked
            for (int i = 0; i < c.pending; i++) SpawnHouseGoblins(c, grp.id, 1);
            c.pending = 0;
            c.populated = true;
            if (c.IsGreat && !c.scrollRolled)
            {
                c.scrollRolled = true;
                c.scrollInLeaderHouse = Dice.Chance(0.5f);
            }
            if (c.nextRaidDay < 0f) c.nextRaidDay = GameCalendar.Day + RaidEvery(c);
        }

        static Vector2Int FreeCell(MapData map, Vector2Int want, Vector2Int size)
        {
            if (!map.IsAreaBlocked(new RectInt(want, size)) && map.IsLand(want)) return want;
            return ItemDropper.FindFreeCell(map, new RectInt(want, size), 6, out var cell) ? cell : want;
        }

        static void Populate(CampData c, int group)
        {
            int perHouseBonus = c.IsGreat ? 2 : c.IsOba ? 1 : 0;
            SpawnHouseGoblins(c, group, c.houses, perHouseBonus);
            // watchers on the towers: dynamite throwers (2 a tower, 3 in a Great Oba)
            foreach (var t in GoblinStructure.All)
            {
                if (t == null || t.CampId != c.id || !t.Tower) continue;
                int watchers = c.IsGreat ? 3 : 2;
                for (int i = 0; i < watchers; i++)
                {
                    var w = Goblin.Spawn(GoblinType.Dynamite, t.GroundPoint + new Vector2(i * 0.3f - 0.3f, 0.2f), group, c.id);
                    w.Watcher = true;
                    w.Brain.Bind(w);
                    Settle(w, c, t.GroundPoint);
                }
            }
            if (c.IsGreat)
            {
                Settle(Goblin.Spawn(GoblinType.GreatChief, c.Center, group, c.id), c, null);
                for (int i = 0; i < 2; i++) Settle(Goblin.Spawn(GoblinType.CampChief, c.Center + UnityEngine.Random.insideUnitCircle * 2f, group, c.id), c, null);
            }
            else if (c.IsOba) Settle(Goblin.Spawn(GoblinType.CampChief, c.Center, group, c.id), c, null);
            int slaves = c.IsGreat ? Dice.Roll(2, 4, 0) : c.IsOba ? Dice.Roll(1, 4, 0) : 0;
            for (int i = 0; i < slaves; i++)
            {
                var h = Goblin.Spawn(GoblinType.HalfTransformed, c.Center + UnityEngine.Random.insideUnitCircle * 3f, group, c.id);
                Settle(h, c, null);
                h.Brain.Current = GoblinBrain.Mode.Work;
            }
            var members = GoblinDirector.Members(group);
            GiftEffects.FormBonds(members);
        }

        static void SpawnHouseGoblins(CampData c, int group, int houses, int perHouseBonus = -1)
        {
            if (perHouseBonus < 0) perHouseBonus = c.IsGreat ? 2 : c.IsOba ? 1 : 0;
            var mix = S.campRaidMix;
            for (int h = 0; h < houses; h++)
            {
                int n = Dice.Range(1, 4) + perHouseBonus;
                for (int i = 0; i < n; i++)
                {
                    float d = UnityEngine.Random.Range(0f, 100f);
                    var type = d < mix.x ? GoblinType.Normal : d < mix.x + mix.y ? GoblinType.Torch : d < mix.x + mix.y + mix.z ? GoblinType.Dynamite : GoblinType.TNT;
                    Settle(Goblin.Spawn(type, c.Center + UnityEngine.Random.insideUnitCircle * 4f, group, c.id), c, null);
                }
            }
        }

        static void Settle(Goblin g, CampData c, Vector2? spot)
        {
            if (g == null || g.Brain == null) return;
            g.Camp = c.id;
            g.Brain.Home = spot ?? c.Center + UnityEngine.Random.insideUnitCircle * 3f;
            g.Brain.Leashed = true;
            g.Brain.LeashCells = 25f;
            if (g.Watcher)
            {
                g.Brain.Current = GoblinBrain.Mode.Watch;
                g.Teleport(spot ?? g.GroundPoint);
            }
            else if (g.Brain.Current != GoblinBrain.Mode.Work) g.Brain.Current = GoblinBrain.Mode.Camp;
        }

        static void Sleep(CampData c)
        {
            c.awake = false;
            c.sleeping.Clear();
            foreach (var g in new List<Goblin>(Goblin.All))
            {
                if (g == null || g.IsDead || g.Camp != c.id) continue;
                var grp = GoblinDirector.GroupOf(g);
                if (grp != null && grp.kind != (int)GroupKind.Camp) continue; // raiders out in the world stay
                c.sleeping.Add(g.Capture());
                g.Despawn();
            }
            foreach (var s in new List<GoblinStructure>(GoblinStructure.All))
            {
                if (s == null || s.CampId != c.id) continue;
                if (s.Tower) { if (s.Index < c.towerHealth.Count) c.towerHealth[s.Index] = s.Health; }
                else if (s.Index < c.houseHealth.Count) c.houseHealth[s.Index] = s.Health;
                GoblinStructure.All.Remove(s);
                Destroy(s.gameObject);
            }
        }

        /// <summary>An alarm reaches the camp (its people are already in Camp mode and fight what comes).</summary>
        public static void Wake(int campId) { }

        // ------------------------------------------------------------------ growth, raids, ruin

        static float RaidEvery(CampData c)
        {
            float days = c.IsGreat ? S.greatObaRaidEveryDays : S.obaRaidEveryDays;
            if (GameCalendar.Season == Season.Winter) days *= 2f;
            return days;
        }

        void OnDay(int day)
        {
            var s = S;
            foreach (var c in camps)
            {
                if (c.destroyed) continue;
                float every = GameCalendar.Season == Season.Spring ? s.campHouseEveryDaysSpring : s.campHouseEveryDays;
                if (day - c.lastGrowthDay >= every && c.houses < s.maxHouses)
                {
                    c.lastGrowthDay = day;
                    c.houses++;
                    c.houseHealth.Add(s.houseHealth.Roll());
                    if (c.awake && groupOf.TryGetValue(c.id, out int grp))
                    {
                        var map = MapData.Instance;
                        if (map != null)
                        {
                            int i = c.houseHealth.Count - 1;
                            GoblinStructure.Create(c.id, false, i, FreeCell(map, HouseCell(c, i), new Vector2Int(2, 2)), c.houseHealth[i], c.houseHealth[i]);
                        }
                        SpawnHouseGoblins(c, grp, 1);
                    }
                    else c.pending++;
                }
                // Raids: only an awake Oba or Great Oba, never in the White Winter
                if (!c.awake || !c.IsOba || GameCalendar.Season == Season.WhiteWinter) continue;
                if (c.nextRaidDay < 0f) c.nextRaidDay = day + RaidEvery(c);
                if (day < c.nextRaidDay) continue;
                c.nextRaidDay = day + RaidEvery(c);
                LaunchRaid(c);
            }
        }

        static void LaunchRaid(CampData c)
        {
            var people = new List<Goblin>();
            foreach (var g in Goblin.All)
                if (g != null && !g.IsDead && g.Camp == c.id && !g.Watcher && g.Type != GoblinType.HalfTransformed &&
                    g.Type != GoblinType.CampChief && g.Type != GoblinType.GreatChief) people.Add(g);
            int count = Mathf.Max(2, Mathf.RoundToInt(people.Count * S.raidShare));
            if (people.Count < 2) return;
            var target = GoblinBrain.NearestStructure(c.Center, 999f);
            if (target == null) return;
            var grp = GoblinDirector.NewGroup(GroupKind.CampRaid, c.Center, c.id);
            Dice.Shuffle(people);
            for (int i = 0; i < count && i < people.Count; i++)
            {
                var g = people[i];
                g.Group = grp.id;
                g.Brain.Leashed = false;
                g.Brain.Current = GoblinBrain.Mode.Raid;
            }
            grp.initialCount = Mathf.Min(count, people.Count);
            GoblinDirector.StartRaid(grp.id, target.GroundPoint);
        }

        public static void StructureHit(GoblinStructure s) { }

        /// <summary>A house fell: gold, the leader's wood or stone, sometimes a scroll. No house left: the camp is gone.</summary>
        public static void StructureFell(GoblinStructure s)
        {
            var c = Get(s.CampId);
            if (c == null) return;
            if (s.Tower) { if (s.Index < c.towerHealth.Count) c.towerHealth[s.Index] = 0f; }
            else if (s.Index < c.houseHealth.Count) c.houseHealth[s.Index] = 0f;
            var map = MapData.Instance;
            var cs = CharacterSettings.Current;
            if (!s.Tower && map != null)
            {
                var drops = new List<KingOfNothing.World.DropEntry>();
                var gold = map.Gameplay.goldCoin;
                int coins = (c.IsGreat ? S.goldPerHouseGreat : S.goldPerHouse).Roll();
                if (gold != null && coins > 0) drops.Add(new KingOfNothing.World.DropEntry(gold, coins));
                bool leaderHouse = s.Index == 0;
                if (leaderHouse && c.IsOba)
                {
                    var item = Dice.Chance(0.5f) ? cs.wood : cs.stone;
                    if (item != null) drops.Add(new KingOfNothing.World.DropEntry(item, Dice.Roll(2, 10, 0)));
                }
                if (drops.Count > 0) ItemDropper.Drop(drops, new RectInt(s.Cell, s.Footprint), null, map);
                if (leaderHouse && c.scrollInLeaderHouse)
                {
                    c.scrollInLeaderHouse = false;
                    KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.ChiefHouse, s.GroundPoint, 100f, null);
                }
            }
            bool anyHouse = false;
            foreach (var h in c.houseHealth) if (h > 0f) { anyHouse = true; break; }
            if (anyHouse) return;
            c.destroyed = true;
            c.awake = false;
            Ring(c);
            // the camp's people scatter: they become a wandering group
            foreach (var g in Goblin.All)
                if (g != null && !g.IsDead && g.Camp == c.id)
                {
                    g.Camp = -1;
                    if (g.Brain != null)
                    {
                        g.Brain.Leashed = false;
                        g.Brain.Current = GoblinBrain.Mode.Roam;
                    }
                }
        }

        static void Ring(CampData c)
        {
            var go = new GameObject("Burnt Camp Ring");
            go.transform.position = c.Center;
            var ph = PlaceholderVisual.Attach(go, PH.BurntRing, 1f, Vector2.zero, false, -50);
            ph.SetLabelVisible(true);
            rings.Add(go);
        }

        /// <summary>The leader fell: the half-transformed slaves of the camp come to the kingdom.</summary>
        public static void LeaderDied(int campId)
        {
            var c = Get(campId);
            if (c == null) return;
            c.leaderAlive = false;
            foreach (var g in new List<Goblin>(Goblin.All))
                if (g != null && !g.IsDead && g.Camp == campId && g.Type == GoblinType.HalfTransformed) GoblinConversions.JoinKingdom(g);
        }

        // ------------------------------------------------------------------ save

        void OnSaving(CharacterSave.Data data)
        {
            // awake camps keep the health of their structures
            foreach (var s in GoblinStructure.All)
            {
                var c = s != null ? Get(s.CampId) : null;
                if (c == null) continue;
                if (s.Tower) { if (s.Index < c.towerHealth.Count) c.towerHealth[s.Index] = s.Health; }
                else if (s.Index < c.houseHealth.Count) c.houseHealth[s.Index] = s.Health;
            }
            var st = new SavedState();
            st.camps.AddRange(camps);
            data.Set("camps", JsonUtility.ToJson(st));
        }

        void OnLoaded(CharacterSave.Data data)
        {
            Clear();
            var json = data.Get("camps");
            if (string.IsNullOrEmpty(json)) return;
            SavedState s;
            try { s = JsonUtility.FromJson<SavedState>(json); }
            catch (Exception) { return; }
            if (s == null || s.camps == null) return;
            foreach (var c in s.camps)
            {
                if (c == null) continue;
                // camps wake again when somebody comes near; their goblins were saved by the director
                c.awake = false;
                camps.Add(c);
                if (c.destroyed) Ring(c);
            }
            // camp goblins restored by the director belong to sleeping camps until those wake
            foreach (var g in new List<Goblin>(Goblin.All))
            {
                if (g == null || g.Camp < 0) continue;
                var c = Get(g.Camp);
                var grp = GoblinDirector.GroupOf(g);
                if (c == null || (grp != null && grp.kind != (int)GroupKind.Camp)) continue;
                c.sleeping.Add(g.Capture());
                g.Despawn();
            }
        }

        static void Clear()
        {
            foreach (var s in new List<GoblinStructure>(GoblinStructure.All)) if (s != null) Destroy(s.gameObject);
            GoblinStructure.All.Clear();
            foreach (var r in rings) if (r != null) Destroy(r);
            rings.Clear();
            camps.Clear();
            groupOf.Clear();
        }
    }
}
