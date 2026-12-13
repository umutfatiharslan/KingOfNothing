using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Lore;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// The Smiling Knight (Özel Karakterler 3.1): comes with the Event Calendar, to the village or to a random point of
    /// the land, waits 2 days and goes on. The player picks a villager who fights with a bow, a sword or a spear and the
    /// two fight one on one (no arena, no time limit; the villager may die). The knight fights with the same weapon as
    /// the duellist. Refused, he sulks for 10 days and comes back insistent. A weapon breaks in his 1st, 2nd, 5th, 10th
    /// and 20th duel: he buries it on the spot (a small weapon graveyard grows) and one of his three weapon stats rises
    /// by 2, his health by 1d10+5. Won duel: 1d20 1-8 bread, 9-14 gold, 15-19 nothing, 20 a scroll, and the duellist
    /// still loses 10% of his max HP. Lost duel: the kingdom pays 4d10+28 gold and the duellist loses 10 mood. Another
    /// villager stepping in ends the duel and the knight leaves. He never dies: beaten, he yields with a smile.
    /// </summary>
    public class SmilingKnight : SpecialBeing
    {
        [Serializable]
        class State
        {
            public bool present;
            public float x, y;
            public bool atVillage;
            public float leaveAt;
            public int duels;
            public int archery = -1, sword = -1, spear = -1, defense = -1;
            public float maxHealth;
            public int sulkUntilDay = -1;
            public bool insistent;
            public bool met;
            public List<string> journal = new List<string>();
            public List<float> graves = new List<float>();
        }

        static State st = new State();
        static SmilingKnight instance;
        static bool hooked;
        static readonly List<GameObject> graveObjects = new List<GameObject>();

        Villager duellist;
        InteractionTool weapon = InteractionTool.Sword;
        float duelStartedAt;
        float notAttackingSince = -1f;

        static SpecialSettings S => SpecialSettings.Current;

        /// <summary>The knight left (a duel, a refusal or the end of his wait): the Event Calendar rolls his next visit.</summary>
        public static event Action Departed;

        public static bool IsPresent => instance != null;
        public static int SulkUntilDay => st.sulkUntilDay;
        public static SmilingKnight Instance => instance;
        public bool InDuel => duellist != null;
        public override string BeingName => "Gülümseyen Şövalye";

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterBrain.Spectacle += WatchPoint;
            CharacterSave.Saving += data =>
            {
                if (instance != null)
                {
                    st.x = instance.transform.position.x;
                    st.y = instance.transform.position.y;
                }
                st.present = instance != null;
                data.Set("smilingKnight", JsonUtility.ToJson(st));
            };
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("smilingKnight");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                if (instance != null) Destroy(instance.gameObject);
                RebuildGraves();
                if (st.present) Create(new Vector2(st.x, st.y));
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                if (instance != null) Destroy(instance.gameObject);
                RebuildGraves();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            instance = null;
            hooked = false;
            graveObjects.Clear();
            Departed = null;
        }

        // ------------------------------------------------------------------ arrival and leaving

        /// <summary>The Event Calendar brings him (false while he sulks or is already here).</summary>
        public static bool Arrive()
        {
            if (instance != null || GameCalendar.Day < st.sulkUntilDay) return false;
            var s = S;
            if (st.archery < 0)
            {
                st.archery = st.sword = st.spear = s.knightWeaponStart;
                st.defense = s.knightDefense;
                st.maxHealth = Mathf.Max(1, s.knightHealth.Roll());
            }
            // Insistent after a refusal: he comes straight to the village
            st.atVillage = st.insistent || Dice.Chance(s.knightVillageChance);
            Vector2 at = st.atVillage ? Settlement.Center + UnityEngine.Random.insideUnitCircle.normalized * 6f : RandomPoint();
            st.leaveAt = GameClock.Now + s.knightWaitDays * 24f;
            Create(at);
            Effects.Play(FxKind.Dust, at, 1.2f);
            if (st.atVillage)
                foreach (var v in Villager.All)
                    if (v != null && !v.IsDead && (v.GroundPoint - at).sqrMagnitude < 400f) v.Say(PH.SymSwords, 0.4f);
            return true;
        }

        static Vector2 RandomPoint()
        {
            var map = MapData.Instance;
            var center = Settlement.Center;
            if (map == null || !map.IsReady) return center;
            for (int i = 0; i < 200; i++)
            {
                var p = center + UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(20f, 60f);
                var c = MapData.WorldToCell(p);
                if (map.InBounds(c) && map.IsLand(c) && map.IsWalkable(c)) return MapData.CellCenter(c);
            }
            return center + new Vector2(8f, 0f);
        }

        static void Create(Vector2 at)
        {
            var go = new GameObject("Smiling Knight");
            go.transform.position = at;
            var k = go.AddComponent<SmilingKnight>();
            instance = k;
            k.maxHealth = Mathf.Max(1f, st.maxHealth);
            k.health = k.maxHealth;
            k.armor = Mathf.Max(8, 10 + Mathf.FloorToInt(st.defense / 2f));
            k.speed = S.knightWalkSpeed;
            k.Build(PH.SmilingKnight, 1f);
        }

        void Leave(bool sulk)
        {
            if (sulk) st.sulkUntilDay = GameCalendar.Day + S.knightSulkDays;
            st.insistent = sulk;
            EndDuel();
            instance = null;
            st.present = false;
            Effects.Play(FxKind.Dust, GroundPoint, 1f);
            Destroy(gameObject);
            Departed?.Invoke();
        }

        // ------------------------------------------------------------------ the book

        public override void OnBookOpened()
        {
            if (st.met) return;
            st.met = true;
            Note("Hiçbir yere ait hissetmiyorum.");
            Archive.Meet("Gülümseyen Şövalye");
        }

        static void Note(string line)
        {
            st.journal.Add($"{GameCalendar.DateText}: {line}");
            if (st.journal.Count > 30) st.journal.RemoveAt(0);
        }

        public override List<string> BookLines()
        {
            var lines = new List<string>
            {
                "\"Herkesten çok güldü; belli ki acı çekiyor.\"",
                $"Okçuluk {st.archery} · Kılıçla Dövüş {st.sword} · Mızrakla Dövüş {st.spear} · Savunma {st.defense}",
                $"Can {Mathf.CeilToInt(health)} / {Mathf.RoundToInt(maxHealth)} · Düello {st.duels}",
            };
            if (InDuel) lines.Add($"{duellist.DisplayName} ile düelloda.");
            else
            {
                float hours = Mathf.Max(0f, st.leaveAt - GameClock.Now);
                lines.Add(hours > 24f ? "Bir rakip bekliyor; iki gün sonra yoluna gidecek." : "Bir rakip bekliyor; yarın yoluna gidecek.");
            }
            if (st.insistent) lines.Add("Bu kez ısrarcı.");
            foreach (var j in st.journal) lines.Add(j);
            return lines;
        }

        public override List<(string label, Action action)> BookActions()
        {
            var list = new List<(string, Action)>();
            if (InDuel)
            {
                list.Add(("Pes et", () => LoseDuel(false)));
                return list;
            }
            foreach (var v in Candidates())
            {
                var tool = AttackJobWeapon(v);
                var stat = CombatRules.WeaponStat(tool);
                var chosen = v;
                list.Add(($"Düello: {v.DisplayName} ({StatInfo.Name(stat)} {v.Stats.Get(stat)})", () => StartDuel(chosen)));
            }
            list.Add(("Reddet", () => Leave(true)));
            return list;
        }

        static InteractionTool AttackJobWeapon(Villager v) => KingOfNothing.Units.AttackJob.WeaponFor(v.Movement, instance);

        /// <summary>Villagers who fight with a bow, a sword or a spear (and can fight now).</summary>
        static List<Villager> Candidates()
        {
            var list = new List<Villager>();
            foreach (var v in Villager.All)
            {
                if (v == null || v.IsDead || v.IsCaptive || v.Movement == null || !KingOfNothing.Units.AttackJob.CanAttack(v.Movement)) continue;
                var tool = AttackJobWeapon(v);
                if (tool != InteractionTool.Bow && tool != InteractionTool.Sword && tool != InteractionTool.Spear) continue;
                if (!v.Stats.CanDo(CombatRules.WeaponStat(tool))) continue;
                list.Add(v);
            }
            list.Sort((a, b) => b.Stats.Get(CombatRules.WeaponStat(AttackJobWeapon(b))).CompareTo(a.Stats.Get(CombatRules.WeaponStat(AttackJobWeapon(a)))));
            if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
            return list;
        }

        // ------------------------------------------------------------------ the duel

        void StartDuel(Villager v)
        {
            if (v == null || v.IsDead || InDuel) return;
            if (v.Brain != null && !v.Brain.AcceptOrder(false)) return;
            duellist = v;
            weapon = AttackJobWeapon(v);
            foe = v;
            duelStartedAt = Time.time;
            notAttackingSince = -1f;
            health = maxHealth;
            v.Movement.Worker.Assign(new KingOfNothing.Units.AttackJob(new List<ICombatTarget> { this }));
            v.AddJournal(JournalLines.Knight);
        }

        int WeaponLevel => weapon == InteractionTool.Bow ? st.archery : weapon == InteractionTool.Spear ? st.spear : st.sword;

        int DieSides
        {
            get
            {
                var s = StatSettings.Current;
                return weapon == InteractionTool.Bow ? s.archeryDieSides : weapon == InteractionTool.Spear ? s.spearDieSides : s.swordDieSides;
            }
        }

        protected override void Update()
        {
            base.Update();
            if (dead) return;
            if (!InDuel)
            {
                if (GameClock.Now >= st.leaveAt) Leave(false);
                return;
            }
            var s = S;
            var v = duellist;
            if (v == null || v.IsDead)
            {
                LoseDuel(true);
                return;
            }
            float d = Vector2.Distance(v.GroundPoint, GroundPoint);
            if (d > s.knightGiveUpDistance)
            {
                LoseDuel(false);
                return;
            }
            // The duellist was given another order: he gave up
            var job = v.Movement != null && v.Movement.Worker != null ? v.Movement.Worker.Current : null;
            bool attacking = job is KingOfNothing.Units.AttackJob aj && ReferenceEquals(aj.TargetObject, this);
            if (!attacking)
            {
                if (notAttackingSince < 0f) notAttackingSince = Time.time;
                else if (Time.time - notAttackingSince > 4f)
                {
                    LoseDuel(false);
                    return;
                }
            }
            else notAttackingSince = -1f;
            Fight(v, d);
        }

        void Fight(Villager v, float distance)
        {
            var s = S;
            bool bow = weapon == InteractionTool.Bow;
            float reachNow = bow ? s.knightArrowRange : weapon == InteractionTool.Spear ? 1.5f : 1f;
            if (distance > reachNow + 0.3f)
            {
                MoveTo(v.GroundPoint);
                return;
            }
            Stop();
            if (Time.time < nextAttack) return;
            nextAttack = Time.time + (bow ? s.knightArrowInterval : s.knightMeleeInterval);
            int level = WeaponLevel;
            int dice = Dice.Roll(1, DieSides);
            var h = new HitInfo
            {
                Damage = dice + level,
                DicePart = dice,
                HitBonus = level / 2,
                Source = this,
                Weapon = weapon,
                Ranged = bow,
                Multiplier = 1f,
                BuildingMultiplier = 1f,
            };
            if (bow)
            {
                var settings = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
                KingOfNothing.Units.Arrow.Launch(GroundPoint + new Vector2(0f, 0.6f), v, h, null, settings);
            }
            else v.ReceiveHit(h);
        }

        protected override void OnAttacked(HitInfo hit)
        {
            var by = hit.Attacker != null ? hit.Attacker.Villager : null;
            if (by == null) return;
            // Somebody stepped in (or a blow outside a duel): he leaves
            if (!InDuel || by != duellist) Leave(!InDuel);
        }

        public override int ReceiveHit(HitInfo h)
        {
            var by = h.Attacker != null ? h.Attacker.Villager : null;
            if (by != null && (!InDuel || by != duellist))
            {
                OnAttacked(h);
                return 0;
            }
            return base.ReceiveHit(h);
        }

        /// <summary>Beaten: he yields with a smile (he never dies).</summary>
        protected override bool Lethal(HitInfo hit)
        {
            health = 1f;
            WinDuel();
            return true;
        }

        void WinDuel()
        {
            var v = duellist;
            var s = S;
            var at = GroundPoint;
            AfterDuel();
            Note("Bir yenilgi daha... Bu şekilde devam edersem peşimden gelen ruhları nasıl huzura kavuşturabilirim?");
            SpeechBubble.ShowSymbol(transform, Hitbox.height + 0.15f, PH.SymSmile);
            if (v != null && !v.IsDead)
            {
                v.LoseHealth(v.MaxHealth * s.knightDuelHealthCost, "düello");
                v.AddJournal(JournalLines.KnightWon);
                BodyLanguage.Play(v, BodyCue.Celebrate, 1.5f, true);
                int roll = Dice.D20();
                var c = CharacterSettings.Current;
                if (roll <= s.knightBreadMax)
                {
                    if (c.bread != null) Building.Deposit(c.bread, s.knightBread.Roll());
                    v.Say(PH.Bread, 1f, true);
                }
                else if (roll <= s.knightGoldMax)
                {
                    var gold = MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;
                    if (gold != null) Building.Deposit(gold, s.knightGold.Roll());
                    v.Say(PH.SymCoin, 1f, true);
                }
                else if (roll > s.knightNothingMax)
                {
                    int n = ScrollDrops.Pick(ScrollSpot.Ruin);
                    if (n > 0) ScrollDrops.Give(n, at, v);
                }
            }
            Leave(false);
        }

        void LoseDuel(bool died)
        {
            var v = duellist;
            var s = S;
            AfterDuel();
            Note("Sizin acı dolu çığlıklarınız bana ulaşmayana dek yukarı tırmanmaya devam edeceğim.");
            SpeechBubble.ShowSymbol(transform, Hitbox.height + 0.15f, PH.SymSmile);
            var gold = MapData.Instance != null ? MapData.Instance.Gameplay.goldCoin : null;
            if (gold != null)
            {
                int pay = Mathf.Min(s.knightLossGold.Roll(), Building.TreasuryCount(gold));
                if (pay > 0) Building.SpendFromTreasury(gold, pay);
            }
            if (!died && v != null && !v.IsDead)
            {
                v.AddMood(-s.knightLossMood);
                v.AddJournal(JournalLines.KnightLost);
                BodyLanguage.Play(v, BodyCue.FallToKnees, 2f, true);
            }
            Leave(false);
        }

        /// <summary>A duel was fought: at the break thresholds a weapon breaks, is buried here and he grows.</summary>
        void AfterDuel()
        {
            var s = S;
            st.duels++;
            foreach (int t in s.knightBreakDuels)
            {
                if (t != st.duels) continue;
                switch (Dice.Range(0, 2))
                {
                    case 0: st.archery += s.knightGrowthStat; break;
                    case 1: st.sword += s.knightGrowthStat; break;
                    default: st.spear += s.knightGrowthStat; break;
                }
                st.maxHealth += s.knightGrowthHealth.Roll();
                Vector2 p = GroundPoint + UnityEngine.Random.insideUnitCircle * 0.8f;
                st.graves.Add(p.x);
                st.graves.Add(p.y);
                MakeGrave(p);
                break;
            }
            EndDuel();
        }

        void EndDuel()
        {
            var v = duellist;
            duellist = null;
            foe = null;
            if (v != null && v.Movement != null && v.Movement.Worker != null && v.Movement.Worker.Current is KingOfNothing.Units.AttackJob aj &&
                ReferenceEquals(aj.TargetObject, this)) v.Movement.Worker.ClearJobs();
        }

        // ------------------------------------------------------------------ watchers and graves

        /// <summary>Villagers near a duel stop their routine and watch it.</summary>
        static Vector2? WatchPoint(Villager v)
        {
            var k = instance;
            if (k == null || !k.InDuel || v == k.duellist) return null;
            float r = S.knightWatchRadius;
            if ((v.GroundPoint - k.GroundPoint).sqrMagnitude > r * r) return null;
            return k.GroundPoint;
        }

        static void RebuildGraves()
        {
            foreach (var g in graveObjects) if (g != null) Destroy(g);
            graveObjects.Clear();
            for (int i = 0; i + 1 < st.graves.Count; i += 2) MakeGrave(new Vector2(st.graves[i], st.graves[i + 1]));
        }

        static void MakeGrave(Vector2 p)
        {
            var go = new GameObject("Broken Weapon");
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-25f, 25f));
            var visual = PlaceholderVisual.Attach(go, PH.BrokenWeapon, 1f, Vector2.zero, true);
            visual.UpdateSorting();
            graveObjects.Add(go);
        }
    }
}
