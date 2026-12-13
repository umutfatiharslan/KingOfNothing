using System;
using System.Collections.Generic;
using KingOfNothing.Animals;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>The special sheep of a world (Ancient Giant White Sheep, Sheep's Pleas): created by the world generator, saved here.</summary>
    public static class SpecialSheep
    {
        [Serializable]
        class Entry
        {
            public int kind;
            public float x, y;
            public string json;
            public bool dead;
        }

        [Serializable]
        class State
        {
            public List<Entry> sheep = new List<Entry>();
            public int pleasYear = -1;
            public int pleasNight = 99;
        }

        static State st = new State();
        static bool hooked;
        static readonly Dictionary<Entry, Sheep> live = new Dictionary<Entry, Sheep>();
        static SpecialSettings S => SpecialSettings.Current;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.HourStarted += _ => RefreshPleas();
            GameCalendar.SeasonStarted += OnSeason;
            CharacterSave.Saving += data =>
            {
                foreach (var kv in live)
                {
                    if (kv.Value == null) continue;
                    kv.Key.x = kv.Value.transform.position.x;
                    kv.Key.y = kv.Value.transform.position.y;
                    kv.Key.json = kv.Value.Special != null ? kv.Value.Special.Save() : null;
                }
                data.Set("specialSheep", JsonUtility.ToJson(st));
            };
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("specialSheep");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                Rebuild();
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                Rebuild();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            live.Clear();
        }

        public static void CreateGiant(Vector2 at) => Add(0, at);
        public static void CreatePleas(Vector2 at) => Add(1, at);

        static void Add(int kind, Vector2 at)
        {
            var e = new Entry { kind = kind, x = at.x, y = at.y };
            st.sheep.Add(e);
            Spawn(e);
        }

        static void Rebuild()
        {
            foreach (var s in live.Values) if (s != null) UnityEngine.Object.Destroy(s.gameObject);
            live.Clear();
            foreach (var e in st.sheep) if (!e.dead) Spawn(e);
            RefreshPleas();
        }

        static void Spawn(Entry e)
        {
            var s = S;
            var at = new Vector2(e.x, e.y);
            var sheep = Sheep.Create(at, -100 - st.sheep.IndexOf(e), at, null, SheepColor.DirtyWhite);
            sheep.Gifts.Clear();
            if (e.kind == 0)
            {
                var b = new GiantSheep();
                sheep.SetSpecial(b, s.giantScale, Mathf.Max(1, s.giantHealth.Roll()), s.giantArmor, Color.white);
                b.Init(sheep, e.json);
            }
            else
            {
                var b = new SheepPleas();
                sheep.SetSpecial(b, s.pleasScale, Mathf.Max(1, s.pleasHealth.Roll()), s.pleasArmor, s.pleasTint);
                b.Init(sheep, e.json);
            }
            live[e] = sheep;
        }

        internal static void Died(Sheep sheep)
        {
            foreach (var kv in live)
                if (kv.Value == sheep) kv.Key.dead = true;
        }

        static void OnSeason(Season season)
        {
            if (season != Season.Winter) return;
            // The Pleas start on the 1d10th night of every winter (every night in White Winter)
            st.pleasYear = GameCalendar.Year;
            st.pleasNight = Mathf.Max(1, WorldRules.Current.sheepPleasNight.Roll());
        }

        /// <summary>The Pleas are there only on Winter and White Winter nights.</summary>
        static bool PleasOut
        {
            get
            {
                if (!GameCalendar.IsNight) return false;
                var season = GameCalendar.Season;
                if (season == Season.WhiteWinter) return true;
                if (season != Season.Winter) return false;
                if (st.pleasYear != GameCalendar.Year) OnSeason(Season.Winter);
                int night = GameCalendar.DayInSeason - (GameCalendar.Hour < 12f ? 1 : 0);
                return night >= st.pleasNight;
            }
        }

        static void RefreshPleas()
        {
            bool on = PleasOut;
            foreach (var kv in live)
            {
                if (kv.Key.kind != 1 || kv.Value == null) continue;
                // a provoked one keeps fighting until it is left alone
                if (kv.Value.Special is SheepPleas p && p.Provoked && !on) continue;
                if (kv.Value.gameObject.activeSelf != on) kv.Value.gameObject.SetActive(on);
            }
        }
    }

    /// <summary>
    /// The Ancient Giant White Sheep (Hayvanlar ve Bitkiler 3.2): one in a far meadow. Passive until villagers or
    /// goblins attack it. HP 60d100, AC 12; every 4 s a Hoof Strike on everything within 2 cells (3d12+10, Dex DC 14:
    /// half and no knockback, else knocked back 2 cells). Thick wool: sword, knife, axe and arrow damage -40%; fire,
    /// spear and hammer hit fully. Sediment of Ages: every 10 days max HP +5%, damage +3%, size +2% (up to x2). White
    /// sheep gather around it. Reward: 4d6+16 meat and scroll No.65.
    /// </summary>
    public class GiantSheep : ISheepBehaviour, INamedCreature
    {
        [Serializable]
        class Data
        {
            public int bornDay = -1;
            public float baseHealth;
            public float health = -1f;
            public float homeX, homeY;
        }

        Data d = new Data();
        Sheep sheep;
        Component enemy;
        float lastProvoked = -999f;
        float nextHoof;
        float nextStep;
        float nextWander;
        float nextGather;
        Vector2 wanderTo;
        int appliedSteps = -1;
        float baseScale;
        static SpecialSettings S => SpecialSettings.Current;

        public string CreatureName => "Kadim Dev Beyaz Koyun";

        public void Init(Sheep s, string json)
        {
            sheep = s;
            if (!string.IsNullOrEmpty(json)) Load(json);
            if (d.bornDay < 0)
            {
                d.bornDay = GameCalendar.Day;
                d.baseHealth = s.MaxHealth;
                d.homeX = s.transform.position.x;
                d.homeY = s.transform.position.y;
            }
            baseScale = S.giantScale;
            wanderTo = s.transform.position;
            ApplyGrowth();
            if (d.health > 0f) s.SetHealthValue(d.health);
        }

        int Steps => Mathf.Max(0, Mathf.FloorToInt((GameCalendar.Day - d.bornDay) / Mathf.Max(1f, S.giantSedimentDays)));

        void ApplyGrowth()
        {
            int steps = Steps;
            if (steps == appliedSteps) return;
            appliedSteps = steps;
            var s = S;
            sheep.SetMaxHealth(d.baseHealth * (1f + s.giantSedimentHealth * steps), true);
            sheep.SetScale(baseScale * Mathf.Min(s.giantMaxGrowth, 1f + s.giantSedimentSize * steps));
        }

        float DamageMultiplier => 1f + S.giantSedimentDamage * Steps;

        public bool Tick(Sheep s, float dt)
        {
            if (Time.frameCount % 120 == 0) ApplyGrowth();
            var status = s.GetComponent<StatusEffects>();
            if (status != null && (status.Disabled || status.IsImmobile))
            {
                s.PlayIdle();
                return true;
            }
            var cfg = S;
            Gather(s);
            NoteSeen(s);
            bool angry = enemy != null && enemy is ICombatTarget t && t.IsAlive && Time.time - lastProvoked < 30f &&
                         (t.GroundPoint - (Vector2)s.transform.position).sqrMagnitude < 400f;
            if (!angry)
            {
                enemy = null;
                Wander(s, dt);
                return true;
            }
            var target = (ICombatTarget)enemy;
            Vector2 p = s.transform.position;
            float dist = Vector2.Distance(target.GroundPoint, p);
            if (dist > cfg.giantHoofRadius * 0.8f) Step(s, target.GroundPoint, cfg.giantWalkSpeed * 2f);
            else s.PlayIdle();
            if (Time.time >= nextHoof)
            {
                nextHoof = Time.time + cfg.giantHoofSeconds;
                Hoof(s);
            }
            return true;
        }

        void Step(Sheep s, Vector2 to, float speed)
        {
            s.WalkTowards(to, speed);
            // heavy, rare steps: dust and a trembling ground
            if (Time.time >= nextStep)
            {
                nextStep = Time.time + 1.4f;
                Effects.Play(FxKind.Dust, (Vector2)s.transform.position + new Vector2(UnityEngine.Random.Range(-0.8f, 0.8f), 0f), 1.2f);
            }
        }

        void Wander(Sheep s, float dt)
        {
            var home = new Vector2(d.homeX, d.homeY);
            if (Time.time >= nextWander)
            {
                nextWander = Time.time + UnityEngine.Random.Range(8f, 16f);
                wanderTo = home + UnityEngine.Random.insideUnitCircle * 6f;
            }
            if (((Vector2)s.transform.position - wanderTo).sqrMagnitude > 0.25f) Step(s, wanderTo, S.giantWalkSpeed);
            else s.PlayGraze();
        }

        /// <summary>Ordinary white sheep are not afraid of it: they graze around it.</summary>
        void Gather(Sheep s)
        {
            if (Time.time < nextGather) return;
            nextGather = Time.time + 5f;
            float r = S.giantFlockRadius;
            foreach (var o in Sheep.All)
            {
                if (o == null || o == s || o.IsSpecial || o.Color != SheepColor.DirtyWhite) continue;
                if (((Vector2)o.transform.position - (Vector2)s.transform.position).sqrMagnitude > r * r) continue;
                o.SetHome((Vector2)s.transform.position + UnityEngine.Random.insideUnitCircle * 3f);
            }
        }

        void NoteSeen(Sheep s)
        {
            if (Time.frameCount % 60 != 0 || KingOfNothing.Game.GameSession.Flag("giant_sheep_seen")) return;
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead || (v.GroundPoint - (Vector2)s.transform.position).sqrMagnitude > 144f) continue;
                KingOfNothing.Game.GameSession.SetFlag("giant_sheep_seen");
                v.AddJournal(JournalLines.GiantSheep);
                Archive.Meet(CreatureName);
                return;
            }
        }

        /// <summary>Hoof Strike: everything within 2 cells (villagers and goblins), Dex save halves and holds.</summary>
        void Hoof(Sheep s)
        {
            var cfg = S;
            Vector2 p = s.transform.position;
            s.Lunge(Vector2.down, 0.2f);
            Effects.Play(FxKind.DustBig, p, 1.6f);
            float r2 = cfg.giantHoofRadius * cfg.giantHoofRadius;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || (v.GroundPoint - p).sqrMagnitude > r2) continue;
                var hit = HitInfo.Area(Mathf.RoundToInt(cfg.giantHoof.Roll() * DamageMultiplier), s, SaveKind.Dex, cfg.giantHoofDC);
                bool saved = CombatRules.Save(CombatRules.SaveBonus(v, SaveKind.Dex), cfg.giantHoofDC);
                hit.Save = SaveKind.None;
                if (saved) hit.Damage /= 2;
                else hit.KnockbackCells = cfg.giantKnockback;
                hit.AutoHit = true;
                v.ReceiveHit(hit);
            }
            foreach (var g in Goblin.All)
            {
                if (g == null || g.IsDead || (g.GroundPoint - p).sqrMagnitude > r2) continue;
                int dmg = Mathf.RoundToInt(cfg.giantHoof.Roll() * DamageMultiplier);
                bool saved = CombatRules.Save(g.SaveValue, cfg.giantHoofDC);
                g.ReceiveHit(new HitInfo { Damage = saved ? dmg / 2 : dmg, AutoHit = true, Source = s, Multiplier = 1f, BuildingMultiplier = 1f });
                if (!saved) g.Push(p, cfg.giantKnockback);
            }
        }

        public void OnHit(Sheep s, HitInfo hit, int damage)
        {
            var by = hit.Attacker != null ? (Component)hit.Attacker : hit.Source;
            if (by != null && by != s)
            {
                enemy = by;
                lastProvoked = Time.time;
            }
            // wool flies like dust
            Effects.Puff((Vector2)s.transform.position + new Vector2(0f, 1f), new Color(1f, 1f, 1f, 0.7f), 0.3f, 1.2f, 0.7f, Vector2.up * 0.4f);
        }

        public float ModifyIncoming(Sheep s, HitInfo hit, float damage)
        {
            if (hit.Fire || hit.Burn) return damage;
            switch (hit.Weapon)
            {
                case InteractionTool.Sword:
                case InteractionTool.Knife:
                case InteractionTool.Axe:
                case InteractionTool.Bow:
                    return damage * (1f - S.giantResist);
                default:
                    return damage;
            }
        }

        public void OnDeath(Sheep s, Unit killer)
        {
            SpecialSheep.Died(s);
            // The reward goes to the side of the last blow: a goblin kill leaves nothing
            if (killer == null || killer.Villager == null) return;
            var map = MapData.Instance;
            var c = CharacterSettings.Current;
            var cell = MapData.WorldToCell(s.transform.position);
            if (map != null && map.IsReady && c.rawMeat != null)
                ItemDropper.Drop(new List<DropEntry> { new DropEntry(c.rawMeat, S.giantMeat.Roll()) }, new RectInt(cell, Vector2Int.one), null, map);
            ScrollDrops.Give(S.giantScroll, s.transform.position, killer.Villager);
            killer.Villager.AddJournal(JournalLines.GiantSheep);
        }

        public string Save()
        {
            if (sheep != null) d.health = sheep.Health;
            return JsonUtility.ToJson(d);
        }

        public void Load(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            d = JsonUtility.FromJson<Data>(json) ?? new Data();
        }
    }

    /// <summary>
    /// The Sheep's Pleas (3.3): a pale ash sheep out only on Winter and White Winter nights. A villager within 6 cells
    /// hears a broken, layered human pleading: once he loses 5 mood (x N) and, failing a Will save DC 12, walks towards
    /// it for 5 seconds, head tilted as if entranced. Provoked, it attacks fast and hard (HP 4d100, AC 13, hit +6, bite
    /// 2d8+3, speed x1.3). Ozan's Lullaby puts it to sleep. Reward: 1d6+5 meat and a scroll on 1d20 16+.
    /// </summary>
    public class SheepPleas : ISheepBehaviour, INamedCreature
    {
        [Serializable]
        class Data
        {
            public float health = -1f;
            public float homeX, homeY;
            public List<string> heard = new List<string>();
        }

        Data d = new Data();
        Sheep sheep;
        Component enemy;
        float lastProvoked = -999f;
        float nextBite;
        float nextListen;
        static SpecialSettings S => SpecialSettings.Current;

        public string CreatureName => "Koyun";
        public bool Provoked => enemy != null && Time.time - lastProvoked < 20f;

        public void Init(Sheep s, string json)
        {
            sheep = s;
            if (!string.IsNullOrEmpty(json)) Load(json);
            if (d.health < 0f)
            {
                d.homeX = s.transform.position.x;
                d.homeY = s.transform.position.y;
            }
            else s.SetHealthValue(d.health);
        }

        public bool Tick(Sheep s, float dt)
        {
            var status = s.GetComponent<StatusEffects>();
            if (status != null && (status.Disabled || status.IsImmobile))
            {
                s.PlayIdle();
                return true;
            }
            if (Time.time >= nextListen)
            {
                nextListen = Time.time + 1f;
                Pleading(s);
            }
            if (!Provoked)
            {
                enemy = null;
                var home = new Vector2(d.homeX, d.homeY);
                if (((Vector2)s.transform.position - home).sqrMagnitude > 1f) s.WalkTowards(home, CharacterSettings.Current.sheepWalkSpeed);
                else s.PlayGraze();
                return true;
            }
            var target = enemy as ICombatTarget;
            if (target == null || !target.IsAlive)
            {
                enemy = null;
                return true;
            }
            Vector2 p = s.transform.position;
            var to = target.GroundPoint - p;
            if (to.magnitude > 0.9f)
            {
                s.WalkTowards(target.GroundPoint, CharacterSettings.Current.sheepFleeSpeed * S.pleasSpeed);
                return true;
            }
            s.FaceTowards(target.GroundPoint);
            s.PlayIdle();
            if (Time.time < nextBite) return true;
            nextBite = Time.time + S.pleasBiteInterval;
            s.Lunge(to, 0.15f);
            int dmg = S.pleasBite.Roll();
            target.ReceiveHit(new HitInfo { Damage = dmg, DicePart = Mathf.Max(0, dmg - S.pleasBite.bonus), HitBonus = S.pleasHit, Source = s, Multiplier = 1f, BuildingMultiplier = 1f });
            return true;
        }

        /// <summary>The pleading: a villager hearing it for the first time loses mood and may walk to it.</summary>
        void Pleading(Sheep s)
        {
            var cfg = S;
            float r2 = cfg.pleasHearing * cfg.pleasHearing;
            foreach (var v in Villager.All)
            {
                if (v == null || !v.IsAlive || ((Vector2)v.GroundPoint - (Vector2)s.transform.position).sqrMagnitude > r2) continue;
                if (d.heard.Contains(v.Id)) continue;
                d.heard.Add(v.Id);
                v.AddMood(-cfg.pleasMood);
                v.AddJournal(JournalLines.SheepPleas);
                if (CombatRules.Save(CombatRules.SaveBonus(v, SaveKind.Will), cfg.pleasWillDC)) continue;
                // the trap: he walks towards the sound, head tilted
                BodyLanguage.Play(v, BodyCue.LookAround, cfg.pleasLureSeconds, true);
                v.Brain?.RunTo(s.transform.position);
                var lured = v;
                GoblinDirector.Delayed(cfg.pleasLureSeconds, () =>
                {
                    if (lured != null && !lured.IsDead && lured.Movement != null && lured.Movement.Worker != null) lured.Movement.Worker.ClearJobs();
                    lured?.Movement?.Stop();
                });
            }
        }

        public void OnHit(Sheep s, HitInfo hit, int damage)
        {
            var by = hit.Attacker != null ? (Component)hit.Attacker : hit.Source;
            if (by == null || by == s) return;
            enemy = by;
            lastProvoked = Time.time;
            s.GetComponent<StatusEffects>()?.Wake();
        }

        public float ModifyIncoming(Sheep s, HitInfo hit, float damage) => damage;

        public void OnDeath(Sheep s, Unit killer)
        {
            SpecialSheep.Died(s);
            var map = MapData.Instance;
            var c = CharacterSettings.Current;
            var cell = MapData.WorldToCell(s.transform.position);
            if (map != null && map.IsReady && c.rawMeat != null)
                ItemDropper.Drop(new List<DropEntry> { new DropEntry(c.rawMeat, S.pleasMeat.Roll()) }, new RectInt(cell, Vector2Int.one), null, map);
            if (Dice.D20() >= S.pleasScrollMin)
            {
                int n = ScrollDrops.Pick(ScrollSpot.Ruin);
                if (n > 0) ScrollDrops.Give(n, s.transform.position, killer != null ? killer.Villager : null);
            }
            Archive.Meet("Koyunun Yalvarışları");
        }

        public string Save()
        {
            if (sheep != null) d.health = sheep.Health;
            return JsonUtility.ToJson(d);
        }

        public void Load(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            d = JsonUtility.FromJson<Data>(json) ?? new Data();
        }
    }
}
