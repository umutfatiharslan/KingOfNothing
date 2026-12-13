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
using KingOfNothing.World.Features;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// A thing of the world that can be hit but is not a map object (a Sealed Jar, the Hill of the Living). Clicking it
    /// opens a small book with one order for the selected units.
    /// </summary>
    public class FeatureObject : MonoBehaviour, ICombatTarget, IHealthDisplay, IBookSubject
    {
        public string Name = "?";
        public string Picture;
        public bool Indestructible;
        public string HitLabel = "Kır";
        public readonly List<string> Lines = new List<string>();
        public event Action<FeatureObject, Component> Broken;
        public event Action<FeatureObject, HitInfo> Struck;
        float health = 1f, maxHealth = 1f;
        bool broken;
        PlaceholderVisual look;

        public static FeatureObject Create(string name, string placeholderId, Vector2 at, float hp, bool indestructible, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var f = go.AddComponent<FeatureObject>();
            f.Name = name;
            f.Picture = placeholderId;
            f.Indestructible = indestructible;
            f.maxHealth = f.health = Mathf.Max(1f, hp);
            f.look = PlaceholderVisual.Attach(go, placeholderId, scale, Vector2.zero, false);
            f.look.SetLabelText(name);
            f.look.UpdateSorting();
            BookSubjects.Add(f);
            return f;
        }

        /// <summary>A place drawn with an existing sprite of the packs (a rock, a tree...), tinted.</summary>
        public static FeatureObject CreateSprite(string name, Sprite sprite, Vector2 at, float hp, bool indestructible, float scale, Color tint)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var f = go.AddComponent<FeatureObject>();
            f.Name = name;
            f.Indestructible = indestructible;
            f.maxHealth = f.health = Mathf.Max(1f, hp);
            f.spriteLook = go.AddComponent<SpriteRenderer>();
            f.spriteLook.sprite = sprite;
            f.spriteLook.color = tint;
            f.spriteLook.sortingOrder = MapSorting.Order(at.x, at.y);
            go.transform.localScale = new Vector3(scale, scale, 1f);
            BookSubjects.Add(f);
            return f;
        }

        SpriteRenderer spriteLook;

        public void SetHealth(float hp) => health = Mathf.Clamp(hp, 1f, maxHealth);
        public float Health => health;

        void OnDestroy() => BookSubjects.Remove(this);

        public bool IsAlive => this != null && !broken;
        public string DisplayName => Name;
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                if (spriteLook != null && spriteLook.sprite != null)
                {
                    var b = spriteLook.bounds;
                    return new Rect(b.min.x, b.min.y, b.size.x, Mathf.Max(0.5f, b.size.y));
                }
                var size = look != null && look.Entry != null ? look.Entry.size * Mathf.Max(0.01f, transform.localScale.x) : Vector2.one;
                return new Rect(p.x - size.x * 0.5f, p.y, size.x, Mathf.Max(0.5f, size.y));
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Object;
        public bool Moves => false;
        public float CurrentHealth => health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, Hitbox.height + 0.1f, 0f);
        public bool BarHidden => Indestructible || FogOfWar.IsHidden(transform.position);

        public int ReceiveHit(HitInfo hit)
        {
            if (broken || hit.Training) return 0;
            Struck?.Invoke(this, hit);
            if (Indestructible) return 0;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(hit.Damage * hit.TotalMultiplier));
            health = Mathf.Max(0f, health - dmg);
            HealthBar.NotifyUnit(this);
            Effects.Play(FxKind.Dust, Hitbox.center, 0.6f);
            if (health <= 0f)
            {
                broken = true;
                Broken?.Invoke(this, hit.Attacker != null ? (Component)hit.Attacker : hit.Source);
                Destroy(gameObject);
            }
            return dmg;
        }

        // ------------------------------------------------------------------ book
        public string BookTitle => Name;
        public bool NeedsVisitor => false;
        public Vector2 BookAnchor => GroundPoint;
        public string BookPicture => Picture;
        public bool BookHit(Vector2 world) => !broken && Hitbox.Contains(world);
        public void OnBookOpened() { }
        public List<string> BookLines() => new List<string>(Lines);

        public List<(string label, Action action)> BookActions()
        {
            var list = new List<(string, Action)>();
            list.Add((HitLabel, () =>
            {
                var sel = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
                if (sel == null) return;
                foreach (var u in sel)
                    if (u != null && AttackJob.CanAttack(u)) u.Worker?.Assign(new AttackJob(new List<ICombatTarget> { this }));
            }));
            return list;
        }
    }

    /// <summary>
    /// The places of the world that act on villagers (Harita ve Dünya): Silver Willow Spring (an hour of rest: +5 mood
    /// once a day; goblins never come in), Purple Crowned Plain (sight 4 cells, the fog closes behind; sleeping there 25%: next day
    /// work x0.9), Sealed Jars Valley (jars give a scroll on 16+, else grave soil; a night there
    /// doubles the goblins of that night), Hill of the Living (sleeping there: no sleep mood, next day XP +0.10;
    /// striking it stuns every villager 5 s), the First Death's Scream (walk x0.5, -15 mood an hour, over 3 hours the
    /// mood cap drops by 10 for good, at mood 0 the villager collapses and must be led out by another within 12 hours or
    /// stays for ever; the First Silence parchment lies in its centre (see the scrolls); survivors earn Witness of
    /// Silence; a priest with Healing 15 at his side cuts the loss by 25%), the Forest Piper's woods (improvable stats
    /// summing under 40: the villager freezes, captured by the flute; pain wakes him and he is immune for a day; not
    /// woken in 6 hours he dies; others lose 5 mood an hour there; Ozan's melody and scroll No.23 protect).
    /// </summary>
    public class ZoneSystem : MonoBehaviour, IVillagerInfluence
    {
        [Serializable]
        class State
        {
            public List<float> jarHealth = new List<float>();
            public bool screamFound;
            public int jarNightDay = -99;
            public int extraGoblinsDay = -99;
        }

        static ZoneSystem instance;
        static State st = new State();
        static bool hooked;
        readonly List<GameObject> visuals = new List<GameObject>();
        readonly HashSet<string> edgeNoted = new HashSet<string>();
        readonly HashSet<string> wasInScream = new HashSet<string>();
        float nextTick;
        bool screamOccupied;
        static SpecialSettings S => SpecialSettings.Current;

        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("Zones");
            instance = go.AddComponent<ZoneSystem>();
            VillagerInfluences.Register(instance);
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += d => instance?.OnMorning(d);
            GameCalendar.HourStarted += h => instance?.OnHour(h);
            Villager.Damaged += (v, amount) => instance?.OnDamaged(v);
            FogOfWar.SightLimit = PlainLimit;
            GoblinNoGo.Rules.Add(WillowNoGo);
            WorldFeatures.Loaded += () => instance?.Build();
            CharacterSave.Saving += data => data.Set("zones", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("zones");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                instance?.Build();
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                instance?.ClearVisuals();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            st = new State();
            hooked = false;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            VillagerInfluences.Unregister(this);
        }

        // ------------------------------------------------------------------ places

        static FeaturePlace Zone(string key, Vector2 p) => WorldFeatures.ZoneAt(p, key);

        static float? PlainLimit(Vector2 p) => Zone(FeatureKeys.PurplePlain, p) != null ? S.plainVision : (float?)null;

        static Vector2? WillowNoGo(Vector2 p)
        {
            var z = Zone(FeatureKeys.SilverWillow, p);
            return z != null ? z.Center : (Vector2?)null;
        }

        static bool InScream(Vector2 p) => Zone(FeatureKeys.FirstDeathScream, p) != null;

        static FeaturePlace PiperAt(Vector2 p)
        {
            float r = S.piperHearing;
            foreach (var z in WorldFeatures.FindAll(FeatureKeys.ForestPiper))
                if ((z.Center - p).sqrMagnitude <= r * r) return z;
            return null;
        }

        static int ImprovableSum(Villager v)
        {
            int sum = 0;
            foreach (var s in StatInfo.Improvable) sum += v.Stats.Base(s);
            return sum;
        }

        static bool FluteProtected(Villager v)
        {
            var m = v.Memory;
            return m.fluteImmune || GameClock.Now < m.pipedImmuneUntil || Ozan.Protects(v.GroundPoint);
        }

        // ------------------------------------------------------------------ visuals of the places

        void ClearVisuals()
        {
            foreach (var g in visuals) if (g != null) Destroy(g);
            visuals.Clear();
            FogOfWar.ClearClosingAreas();
        }

        void Build()
        {
            ClearVisuals();
            var s = S;
            foreach (var z in WorldFeatures.All)
            {
                switch (z.key)
                {
                    case FeatureKeys.SilverWillow:
                    {
                        // the spring: stones in water in the middle, pale silver willows around it
                        var rng = new System.Random(KingOfNothing.Game.GameSession.WorldSeed + 61);
                        var water = Pick(s.zoneWaterRocks, rng);
                        if (water != null)
                        {
                            var spring = SpriteDecor(water, z.Center, 1.4f, Color.white);
                            Effects.Loop(spring.transform, FxKind.WaterSplash, new Vector2(0f, 0.3f), 0.6f);
                        }
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * Mathf.PI * 2f / 6f + (float)rng.NextDouble() * 0.4f;
                            var tree = Pick(s.zoneTrees, rng);
                            if (tree != null) SpriteDecor(tree, z.Center + new Vector2(Mathf.Cos(a) * 4.5f, Mathf.Sin(a) * 3.2f), 1f, s.willowTint);
                        }
                        break;
                    }
                    case FeatureKeys.PurplePlain:
                    {
                        float r = z.radius;
                        FogOfWar.AddClosingArea(new RectInt(Mathf.FloorToInt(z.x - r), Mathf.FloorToInt(z.y - r), Mathf.CeilToInt(r * 2f), Mathf.CeilToInt(r * 2f)));
                        var rng = new System.Random(KingOfNothing.Game.GameSession.WorldSeed + 77);
                        // lavender mist (the cloud sprites, low and thin) and bushes with purple crowns
                        var clouds = EffectLibrary.Current.clouds;
                        for (int i = 0; i < 6; i++)
                        {
                            var cloud = Pick(clouds, rng);
                            if (cloud == null) break;
                            var a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                            var d = (float)(rng.NextDouble() * r * 0.7);
                            float w = Mathf.Max(0.01f, cloud.bounds.size.x);
                            var mist = SpriteDecor(cloud, z.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, r * 0.9f / w, s.purpleMistTint);
                            mist.GetComponent<SpriteRenderer>().sortingOrder = FogOfWar.SortingOrder - 10;
                        }
                        for (int i = 0; i < 14; i++)
                        {
                            var bush = Pick(s.zoneBushes, rng);
                            if (bush == null) break;
                            var a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                            var d = (float)(rng.NextDouble() * r * 0.85);
                            SpriteDecor(bush, z.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, 1f, s.purpleCrownTint);
                        }
                        break;
                    }
                    case FeatureKeys.HillOfTheLiving:
                    {
                        // a big mossy rock that breathes, bushes for its vines
                        var rng = new System.Random(KingOfNothing.Game.GameSession.WorldSeed + 91);
                        var rock = Pick(s.zoneRocks, rng);
                        FeatureObject hill = rock != null
                            ? FeatureObject.CreateSprite("Yaşayanların Tepesi", rock, z.Center, 1f, true, 3.5f, s.hillTint)
                            : FeatureObject.Create("Yaşayanların Tepesi", PH.HillOfTheLiving, z.Center, 1f, true);
                        hill.HitLabel = "Vur";
                        hill.Lines.Add("Sarmaşıklarla kaplı tepe ağır ağır nefes alıyor.");
                        hill.Struck += (h, hit) => HillStruck(h, hit);
                        hill.gameObject.AddComponent<Breathing>();
                        visuals.Add(hill.gameObject);
                        for (int i = 0; i < 6; i++)
                        {
                            var bush = Pick(s.zoneBushes, rng);
                            if (bush == null) break;
                            SpriteDecor(bush, z.Center + new Vector2((float)(rng.NextDouble() * 6.0 - 3.0), (float)(rng.NextDouble() * 1.5 - 0.5)), 0.9f, s.hillTint);
                        }
                        break;
                    }
                    case FeatureKeys.Jar:
                    {
                        int i = z.index;
                        while (st.jarHealth.Count <= i) st.jarHealth.Add(-1f);
                        if (st.jarHealth[i] == 0f) break;
                        if (st.jarHealth[i] < 0f) st.jarHealth[i] = s.jarHealth.Roll();
                        var jar = FeatureObject.Create("Mühürlü Küp", PH.SealedJar, z.Center, st.jarHealth[i], false);
                        jar.Lines.Add("Ağzı katranla mühürlenmiş koyu toprak küp.");
                        jar.SetHealth(st.jarHealth[i]);
                        int index = i;
                        jar.Broken += (j, by) => JarBroken(index, j, by);
                        visuals.Add(jar.gameObject);
                        break;
                    }
                    case FeatureKeys.FirstDeathScream:
                    {
                        // dead grey woods: stumps and grey stones around the silent middle
                        var rng = new System.Random(KingOfNothing.Game.GameSession.WorldSeed + 103);
                        for (int i = 0; i < 18; i++)
                        {
                            var a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                            var d = (float)(3.0 + rng.NextDouble() * z.radius * 0.8);
                            var sprite = i % 3 == 0 ? Pick(s.zoneRocks, rng) : Pick(s.zoneStumps, rng);
                            if (sprite != null) SpriteDecor(sprite, z.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, 0.9f, s.screamTint);
                        }
                        break;
                    }
                }
            }
        }

        static Sprite Pick(Sprite[] list, System.Random rng)
        {
            if (list == null || list.Length == 0) return null;
            for (int tries = 0; tries < 4; tries++)
            {
                var sp = list[rng.Next(list.Length)];
                if (sp != null) return sp;
            }
            return null;
        }

        /// <summary>A decoration drawn with an existing pack sprite (no gameplay), tinted.</summary>
        GameObject SpriteDecor(Sprite sprite, Vector2 at, float scale, Color tint)
        {
            var go = new GameObject(sprite.name);
            go.transform.position = at;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.color = tint;
            r.sortingOrder = MapSorting.Order(at.x, at.y);
            visuals.Add(go);
            return go;
        }

        /// <summary>The hill rises and sinks slowly, as if breathing.</summary>
        sealed class Breathing : MonoBehaviour
        {
            Vector3 baseScale;
            void Start() => baseScale = transform.localScale;
            void Update()
            {
                float k = 1f + Mathf.Sin(Time.time * 0.8f) * 0.025f;
                transform.localScale = new Vector3(baseScale.x, baseScale.y * k, baseScale.z);
            }
        }

        GameObject Decor(string id, Vector2 at, float scale)
        {
            var go = new GameObject(id);
            go.transform.position = at;
            PlaceholderVisual.Attach(go, id, scale, Vector2.zero, false).UpdateSorting();
            visuals.Add(go);
            return go;
        }

        void HillStruck(FeatureObject hill, HitInfo hit)
        {
            // The hill twitches: every villager is stunned (the thing never wakes)
            ScreenShake.Shake(0.15f, 0.6f);
            Effects.Play(FxKind.DustBig, hill.GroundPoint, 2f);
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive) continue;
                v.Status?.Stun(S.hillStunSeconds);
                // nobody keeps striking it: the order ends with the twitch
                var w = v.Movement != null ? v.Movement.Worker : null;
                if (w != null && w.Current is AttackJob aj && ReferenceEquals(aj.TargetObject, hill)) w.ClearJobs();
            }
        }

        void JarBroken(int index, FeatureObject jar, Component by)
        {
            while (st.jarHealth.Count <= index) st.jarHealth.Add(-1f);
            st.jarHealth[index] = 0f;
            var finder = by is Unit u ? u.Villager : null;
            if (Dice.D20() >= S.jarScrollMin)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Jar);
                if (n > 0) ScrollDrops.Give(n, jar.GroundPoint, finder);
            }
            else Decor(PH.GraveSoil, jar.GroundPoint, 1f);
        }

        // ------------------------------------------------------------------ every half second

        void Update()
        {
            if (screamOccupied) LightingOverlay.AddDarkness(0.3f);
            if (Time.time < nextTick) return;
            nextTick = Time.time + 0.5f;
            Tick(GameClock.HoursFromSeconds(0.5f * Mathf.Max(0f, Time.timeScale)));
        }

        void Tick(float hours)
        {
            var s = S;
            var scream = WorldFeatures.Find(FeatureKeys.FirstDeathScream);
            int today = GameCalendar.Day;
            bool occupied = false;
            foreach (var v in new List<Villager>(Villager.All))
            {
                if (v == null || v.IsDead || v.Movement == null) continue;
                var p = v.GroundPoint;
                var m = v.Memory;
                bool sleeping = v.Brain != null && v.Brain.IsSleeping;

                // Sleeping places
                if (sleeping)
                {
                    if (Zone(FeatureKeys.PurplePlain, p) != null) m.sleptInPlain = true;
                    if (Zone(FeatureKeys.HillOfTheLiving, p) != null) m.sleptOnHill = true;
                    if (NightLantern.IsNear(p)) m.sleptUnderLantern = true;
                }
                if (GameCalendar.IsNight && Zone(FeatureKeys.SealedJars, p) != null) st.jarNightDay = today;

                // Silver Willow Spring: an hour of rest gives the mood once a day
                if (Zone(FeatureKeys.SilverWillow, p) != null && v.Brain != null && IsResting(v.Brain.Activity))
                {
                    m.springRestHours += hours;
                    if (m.springRestHours >= s.springRestHours && m.springRestDay != today)
                    {
                        m.springRestDay = today;
                        v.AddMood(s.springMood);
                        v.AddJournal(JournalLines.Spring);
                        v.Say(PH.SymSmile, 0.6f);
                    }
                }

                // The First Death's Scream
                if (scream != null) TickScream(v, scream, hours, ref occupied);

                // The Forest Piper
                TickPiper(v);
            }
            screamOccupied = occupied;
        }

        static bool IsResting(Activity a) => a == Activity.Recreation || a == Activity.Resting || a == Activity.Holding || a == Activity.Idle || a == Activity.Sleeping;

        void TickScream(Villager v, FeaturePlace scream, float hours, ref bool occupied)
        {
            var s = S;
            var p = v.GroundPoint;
            var m = v.Memory;
            bool inside = scream.Contains(p);
            float d = Vector2.Distance(p, scream.Center);
            if (!inside)
            {
                // the edge: he covers his ears
                if (d <= scream.radius + s.screamEdge)
                {
                    if (UnityEngine.Random.value < 0.15f) BodyLanguage.Play(v, BodyCue.CoverEars, 1.2f);
                    if (edgeNoted.Add(v.Id)) v.AddJournal(JournalLines.ScreamEdge);
                }
                // led out: the captive is free; whoever came back alive is a Witness of Silence
                if (wasInScream.Remove(v.Id))
                {
                    if (v.IsCaptive && m.captiveKind == 1)
                    {
                        m.captiveSince = -1f;
                        m.captiveKind = 0;
                    }
                    if (m.screamHours >= 1f) v.EarnTitle(TitleType.WitnessOfSilence);
                    v.AddJournal(JournalLines.Scream);
                }
                return;
            }
            occupied = true;
            if (wasInScream.Add(v.Id) && !st.screamFound)
            {
                st.screamFound = true;
                Archive.Mark("Yankı", scream.Center);
                ScreenShake.Shake(0.06f, 0.6f);
            }
            m.screamHours += hours;
            if (m.screamHours > s.screamCapHours && !m.screamCapPenalty)
            {
                m.screamCapPenalty = true;
                v.Mood.capDelta -= s.screamCapLoss;
            }
            // Collapsed: the Captive of the Scream
            if (!v.IsCaptive && v.MoodValue <= 0.01f)
            {
                m.captiveSince = GameClock.Now;
                m.captiveKind = 1;
                v.AddJournal(JournalLines.Captive);
            }
            if (v.IsCaptive && m.captiveKind == 1)
            {
                if (GameClock.Now - m.captiveSince > s.screamLostHours)
                {
                    // he stays there for ever
                    m.captiveKind = 3;
                    return;
                }
                // another villager at his side leads him out
                foreach (var o in Villager.All)
                {
                    if (o == null || o == v || !o.IsAlive || o.IsCaptive) continue;
                    if ((o.GroundPoint - p).sqrMagnitude > 1.44f) continue;
                    v.Movement.MoveTo(o.GroundPoint + (p - o.GroundPoint).normalized * 0.6f);
                    break;
                }
            }
        }

        void TickPiper(Villager v)
        {
            var s = S;
            var m = v.Memory;
            if (v.IsCaptive)
            {
                if (m.captiveKind == 2 && GameClock.Now - m.captiveSince > s.piperDeathHours) v.Die("kaval", null);
                return;
            }
            var zone = PiperAt(v.GroundPoint);
            if (zone == null || FluteProtected(v) || ImprovableSum(v) >= s.piperStatSum) return;
            m.captiveSince = GameClock.Now;
            m.captiveKind = 2;
            v.Movement.Stop();
            v.AddJournal(JournalLines.Captive);
        }

        /// <summary>Pain wakes the Forest Piper's captive; he is immune for a day.</summary>
        void OnDamaged(Villager v)
        {
            if (v == null || v.IsDead || !v.IsCaptive || v.Memory.captiveKind != 2) return;
            var m = v.Memory;
            m.captiveSince = -1f;
            m.captiveKind = 0;
            m.pipedImmuneUntil = GameClock.Now + S.piperImmuneDays * 24f;
            BodyLanguage.Play(v, BodyCue.FallToKnees, 2f, true);
            v.AddJournal(JournalLines.FluteWoken);
        }

        // ------------------------------------------------------------------ hourly and mornings

        void OnHour(int hour)
        {
            // A night in the Sealed Jars Valley: the goblins of that night come twice as likely
            if (hour == 22 && st.extraGoblinsDay == GameCalendar.Day && Dice.D20() >= 11) GoblinDirector.SpawnWanderingGroup();
        }

        void OnMorning(int day)
        {
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead) v.Memory.springRestHours = 0f;
            if (st.jarNightDay == day - 1 || st.jarNightDay == day)
            {
                st.extraGoblinsDay = day;
                st.jarNightDay = -99;
            }
        }

        // ------------------------------------------------------------------ hourly needs

        public void Apply(Villager v, ref VillagerEffects e)
        {
            var s = S;
            var p = v.GroundPoint;
            if (InScream(p))
            {
                e.WalkEnvironment *= s.screamWalk;
                float loss = s.screamMoodPerHour;
                // a priest with Healing 15 at his side
                foreach (var o in Villager.All)
                    if (o != null && o != v && o.IsAlive && o.IsPriest && o.Stats.Get(StatType.Healing) >= s.screamPriestHealing &&
                        (o.GroundPoint - p).sqrMagnitude <= 9f) { loss *= 1f - s.screamPriestCut; break; }
                e.MoodDown += loss;
            }
            if (!v.IsCaptive && PiperAt(p) != null && !FluteProtected(v) && ImprovableSum(v) >= s.piperStatSum) e.MoodDown += s.piperMoodPerHour;
        }
    }
}
