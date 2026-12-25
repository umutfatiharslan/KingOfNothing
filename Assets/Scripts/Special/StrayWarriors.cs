using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Features;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>Food in the kingdom's stores (any edible item, the soonest spoiling first).</summary>
    public static class Provisions
    {
        static IEnumerable<SpawnableDefinition> Foods()
        {
            var c = CharacterSettings.Current;
            yield return c.rawFish;
            yield return c.rawMeat;
            yield return c.vegetable;
            yield return c.berry;
            yield return c.cookedFish;
            yield return c.cookedMeat;
            yield return c.masterMeat;
            yield return c.bread;
        }

        public static int Count()
        {
            int n = 0;
            foreach (var f in Foods()) if (f != null) n += Building.TreasuryCount(f);
            return n;
        }

        /// <summary>Takes up to this many portions; returns how many were taken.</summary>
        public static int Take(int amount)
        {
            int taken = 0;
            foreach (var f in Foods())
            {
                if (f == null || taken >= amount) continue;
                int have = Building.TreasuryCount(f);
                int n = Mathf.Min(have, amount - taken);
                if (n > 0 && Building.SpendFromTreasury(f, n)) taken += n;
            }
            return taken;
        }
    }

    /// <summary>
    /// The Stray Warriors (Harita ve Dünya, Özel Karakterler 3.6): 1d3 bands of 2d4+2 warriors, drawn as the black
    /// warriors, lancers and archers of the pack. They have no tent and no buildings: the band wanders the land,
    /// resting a while wherever it stops. They are bought for gold, for 1 to 7 days as agreed: the price grows with the days, with how strong the
    /// warriors are and with chance. For that time they fight, patrol and hunt for the kingdom, sleep on the ground (no
    /// house) and eat from the stores: they must be fed (a whole hungry day breaks the deal). When the days are over
    /// they go back to their camp. They never join the village and their deaths are no kingdom deaths. Rolled and
    /// growing like villagers, but their health never goes above 145 and their blows never above the damage cap.
    /// Breaking the deal by force turns them against the kingdom: their pay (the gold they carry) can be taken back
    /// from their bodies, but the kingdom's reputation suffers.
    /// </summary>
    public static class StrayWarriors
    {
        [Serializable]
        public class Member
        {
            public string name;
            public int role;
            public float hp = -1f;
            [Tooltip("The rolled stats of the warrior (kept while he is away from the kingdom).")]
            public List<StatProgress> stats = new List<StatProgress>();
            public List<StatType> aptitudes = new List<StatType>();
            [Tooltip("Gold the warrior carries (his pay, when he turned on the kingdom).")]
            public int carried;
        }

        [Serializable]
        public class CampData
        {
            public int index;
            public float x, y;
            public bool hired;
            public int hiredUntilDay;
            public bool empty;
            public bool hostile;
            public int priceRoll;
            public List<Member> members = new List<Member>();
            public Vector2 Center => new Vector2(x, y);
        }

        [Serializable]
        class State
        {
            public List<CampData> camps = new List<CampData>();
        }

        static State st = new State();
        static bool hooked;
        static readonly List<StrayCamp> live = new List<StrayCamp>();
        static SpecialSettings S => SpecialSettings.Current;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += OnMorning;
            CharacterSave.Saving += data => data.Set("strayWarriors", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("strayWarriors");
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

        /// <summary>The world generator places a camp (members rolled now, like villagers).</summary>
        public static void CreateCamp(Vector2 at)
        {
            var s = S;
            var camp = new CampData { index = st.camps.Count, x = at.x, y = at.y, priceRoll = s.strayPriceRandom.Roll() };
            int n = Mathf.Max(1, s.strayWarriors.Roll());
            var names = new HashSet<string>();
            var spawner = StartingPartySpawner.Instance;
            for (int i = 0; i < n; i++)
            {
                var roles = new[] { VillagerRole.Warrior, VillagerRole.Lancer, VillagerRole.Archer };
                string name = spawner != null ? spawner.PickName() : "Savaşçı " + (i + 1);
                for (int tries = 0; tries < 5 && names.Contains(name) && spawner != null; tries++) name = spawner.PickName();
                names.Add(name);
                var block = new StatBlock();
                var aptitudes = StatRoller.Roll(block);
                var m = new Member { name = name, role = (int)roles[Dice.Range(0, roles.Length - 1)], aptitudes = aptitudes };
                m.stats.AddRange(block.Snapshot());
                camp.members.Add(m);
            }
            st.camps.Add(camp);
            WorldFeatures.Add(FeatureKeys.StrayCamp, "Başıboş Savaşçılar", at, 4f);
            Spawn(camp);
        }

        static void Rebuild()
        {
            foreach (var c in live) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
            live.Clear();
            foreach (var camp in st.camps) if (!camp.hired && !camp.empty) Spawn(camp);
        }

        static void Spawn(CampData camp)
        {
            var go = new GameObject("Stray Warrior Camp");
            go.transform.position = camp.Center;
            var c = go.AddComponent<StrayCamp>();
            c.Setup(camp);
            live.Add(c);
        }

        internal static int Level(Member m, StatType type)
        {
            foreach (var p in m.stats) if (p != null && p.type == type) return p.level;
            return 0;
        }

        /// <summary>How strong a member is (weapon, defense, health), for the price.</summary>
        internal static int Strength(Member m)
        {
            var weapon = VillagerRoles.WeaponStat((VillagerRole)m.role);
            return (weapon.HasValue ? Level(m, weapon.Value) : 0) + Level(m, StatType.Defense) + Level(m, StatType.Health);
        }

        /// <summary>Gold asked for this many days: (base + strength of everyone) x days, with a rolled share of chance.</summary>
        public static int Price(CampData camp, int days)
        {
            var s = S;
            int strength = 0, alive = 0;
            foreach (var m in camp.members)
            {
                if (m.hp == 0f) continue;
                strength += Strength(m);
                alive++;
            }
            float perDay = alive * s.strayPricePerWarrior + strength * s.strayPricePerStrength;
            float total = perDay * Mathf.Clamp(days, 1, 7) * (1f + camp.priceRoll / 100f);
            return Mathf.Max(1, Mathf.RoundToInt(total));
        }

        /// <summary>Paid: the warriors come for the agreed days (each carries his share of the gold).</summary>
        internal static void Hire(CampData camp, StrayCamp runtime, int days, int price)
        {
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null) return;
            int alive = 0;
            foreach (var m in camp.members) if (m.hp != 0f) alive++;
            int share = alive > 0 ? price / alive : 0, rest = alive > 0 ? price - share * alive : 0;
            int i = 0;
            foreach (var m in camp.members)
            {
                if (m.hp == 0f) continue;
                var role = (VillagerRole)m.role;
                var at = camp.Center + new Vector2((i % 4) - 1.5f, -(i / 4) - 1f);
                var v = spawner.SpawnVillager(role, at, VillagerOrigin.StrayWarrior, m.name);
                if (v == null) continue;
                v.Stats.Load(m.stats);
                v.Stats.EnsureRolled();
                v.SetBirth(m.aptitudes, 1f);
                v.UpdateMaxHealth(false);
                if (m.hp > 0f) v.Needs.Health.Set(Mathf.Clamp(m.hp, 1f, v.MaxHealth));
                v.Memory.carriedGold = share + (i == 0 ? rest : 0);
                v.Memory.strayCamp = camp.index;
                v.Memory.contractUntilDay = GameCalendar.Day + Mathf.Clamp(days, 1, 7);
                i++;
            }
            camp.hired = true;
            camp.hiredUntilDay = GameCalendar.Day + Mathf.Clamp(days, 1, 7);
            live.Remove(runtime);
            if (runtime != null) UnityEngine.Object.Destroy(runtime.gameObject);
        }

        /// <summary>Every morning: a whole hungry day breaks the deal; at the end of the agreed days they go home.</summary>
        static void OnMorning(int day)
        {
            foreach (var camp in st.camps)
            {
                if (!camp.hired) continue;
                var members = MembersOf(camp);
                bool hungry = false;
                foreach (var v in members)
                {
                    if (v.Needs.Satiety.current <= 0.01f) v.Memory.hungryDays++;
                    else v.Memory.hungryDays = 0;
                    if (v.Memory.hungryDays >= 1) hungry = true;
                }
                if (hungry || day >= camp.hiredUntilDay) GoHome(camp, members, false);
            }
        }

        static List<Villager> MembersOf(CampData camp)
        {
            var list = new List<Villager>();
            foreach (var v in Villager.All)
                if (v != null && !v.IsDead && v.Origin == VillagerOrigin.StrayWarrior && v.Memory.strayCamp == camp.index) list.Add(v);
            return list;
        }

        /// <summary>They walk back to their camp (their stats and wounds go with them; the camp stands again).</summary>
        static void GoHome(CampData camp, List<Villager> members, bool hostile)
        {
            foreach (var m in camp.members) m.hp = 0f;
            int i = 0;
            foreach (var v in members)
            {
                Member m = null;
                foreach (var x in camp.members) if (x.name == v.DisplayName && x.hp == 0f) { m = x; break; }
                if (m == null) continue;
                m.hp = v.Needs.Health.current;
                m.stats.Clear();
                m.stats.AddRange(v.Stats.Snapshot());
                m.carried = v.Memory.carriedGold;
                if (hostile)
                {
                    // they turn on the kingdom where they stand
                    camp.x = v.GroundPoint.x;
                    camp.y = v.GroundPoint.y;
                }
                i++;
                v.Leave();
            }
            camp.hired = false;
            camp.hostile = hostile;
            camp.empty = i == 0;
            if (!camp.empty) Spawn(camp);
        }

        /// <summary>The player breaks the deal by force: they turn on the kingdom; reputation suffers.</summary>
        public static void BreakByForce(Villager anyMember)
        {
            if (anyMember == null || anyMember.Origin != VillagerOrigin.StrayWarrior) return;
            int index = anyMember.Memory.strayCamp;
            foreach (var camp in st.camps)
            {
                if (camp.index != index || !camp.hired) continue;
                KingOfNothing.Economy.Reputation.Change(-S.strayBetrayalReputation, "Başıboş savaşçılara saldırıldı");
                GoHome(camp, MembersOf(camp), true);
                return;
            }
        }

        internal static void Emptied(CampData camp, StrayCamp runtime)
        {
            camp.empty = true;
            live.Remove(runtime);
        }
    }

    /// <summary>A band of stray warriors in the world: black-clad figures wandering together, its own book (invite / attack).</summary>
    public class StrayCamp : MonoBehaviour, IBookSubject
    {
        StrayWarriors.CampData data;
        readonly List<NpcFigure> figures = new List<NpcFigure>();
        readonly Dictionary<NpcFigure, float> nextBlow = new Dictionary<NpcFigure, float>();
        float nextMoveHour = -1f;
        static SpecialSettings S => SpecialSettings.Current;

        static InteractionTool WeaponTool(VillagerRole role) =>
            role == VillagerRole.Lancer ? InteractionTool.Spear : role == VillagerRole.Archer ? InteractionTool.Bow : InteractionTool.Sword;

        public void Setup(StrayWarriors.CampData camp)
        {
            data = camp;
            var gameplay = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
            for (int i = 0; i < camp.members.Count; i++)
            {
                var m = camp.members[i];
                if (m.hp == 0f) continue;
                float angle = i * Mathf.PI * 2f / Mathf.Max(1, camp.members.Count);
                var at = camp.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f) * 1.6f;
                var cs = CharacterSettings.Current;
                var ss = StatSettings.Current;
                float max = Mathf.Min(cs.hiredHealthCap, ss.healthBase + ss.healthPerLevel * StrayWarriors.Level(m, StatType.Health));
                var f = NpcFigure.Create("Başıboş Savaşçı", PH.StrayWarrior, at, max);
                var role = (VillagerRole)m.role;
                f.UseAnimations(gameplay.AnimationsFor(role, KingOfNothing.Game.PlayerColor.Black), WeaponTool(role));
                f.Owner = this;
                f.Armor = Mathf.Max(8, 10 + StrayWarriors.Level(m, StatType.Defense) / 2);
                f.GoblinPrey = true;
                if (m.hp > 0f) f.Damage(max - m.hp);
                f.Speed = 2.2f;
                var member = m;
                f.Struck += (fig, hit, dmg) => OnStruck(hit);
                f.Died += fig =>
                {
                    member.hp = 0f;
                    // the pay he carried can be taken back from his body
                    if (member.carried > 0 && CharacterSettings.Current.goldCoin != null && MapData.Instance != null)
                        KingOfNothing.World.Objects.ItemDropper.Drop(new List<DropEntry> { new DropEntry(CharacterSettings.Current.goldCoin, member.carried) },
                            new RectInt(MapData.WorldToCell(fig.GroundPoint), Vector2Int.one), null, MapData.Instance);
                    member.carried = 0;
                    figures.Remove(fig);
                    if (figures.Count == 0)
                    {
                        StrayWarriors.Emptied(data, this);
                        Destroy(gameObject);
                    }
                };
                figures.Add(f);
            }
            BookSubjects.Add(this);
        }

        void OnDestroy()
        {
            BookSubjects.Remove(this);
            foreach (var f in figures) if (f != null) f.Leave();
        }

        void OnStruck(HitInfo hit)
        {
            if (hit.Attacker == null || hit.Attacker.Villager == null || data.hostile) return;
            // the kingdom struck first: the warriors fight back and the kingdom's name suffers
            data.hostile = true;
            KingOfNothing.Economy.Reputation.Change(-SpecialSettings.Current.strayBetrayalReputation, "Başıboş savaşçılara saldırıldı");
        }

        void Update()
        {
            // Save the figures' health as it changes
            int k = 0;
            foreach (var m in data.members)
            {
                if (m.hp == 0f) continue;
                if (k < figures.Count && figures[k] != null) m.hp = figures[k].CurrentHealth;
                k++;
            }
            if (data.hostile) Fight();
            else
            {
                Wander();
                StandWhenApproached();
            }
        }

        /// <summary>No home: every few hours the band gets up and walks to another place of the land.</summary>
        void Wander()
        {
            float now = GameClock.Now;
            if (nextMoveHour < 0f) nextMoveHour = now + UnityEngine.Random.Range(0.5f, 1f) * S.strayWanderHours;
            if (now < nextMoveHour) return;
            nextMoveHour = now + UnityEngine.Random.Range(0.75f, 1.25f) * S.strayWanderHours;
            // nobody leaves while a villager is talking with them
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - data.Center).sqrMagnitude < S.strayInviteRadius * S.strayInviteRadius * 4f) return;
            var map = MapData.Instance;
            if (map == null || !map.IsReady) return;
            for (int t = 0; t < 30; t++)
            {
                var to = data.Center + UnityEngine.Random.insideUnitCircle * S.strayWanderDistance;
                var c = MapData.WorldToCell(to);
                const int edge = 8;
                if (c.x < edge || c.y < edge || c.x >= map.Width - edge || c.y >= map.Height - edge || !map.IsLand(c) || !map.IsWalkable(c)) continue;
                data.x = to.x;
                data.y = to.y;
                transform.position = to;
                for (int i = 0; i < figures.Count; i++)
                {
                    if (figures[i] == null) continue;
                    float angle = i * Mathf.PI * 2f / Mathf.Max(1, figures.Count);
                    figures[i].MoveTo(to + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.7f) * 1.6f);
                }
                return;
            }
        }

        void StandWhenApproached()
        {
            if (Time.frameCount % 30 != 0) return;
            foreach (var f in figures)
            {
                if (f == null) continue;
                bool near = false;
                foreach (var v in Villager.All)
                    if (v != null && v.IsAlive && (v.GroundPoint - f.GroundPoint).sqrMagnitude < 36f) { near = true; break; }
                BodyLanguage.Play(f, near ? BodyCue.LookAround : BodyCue.Crouch, 1f);
            }
        }

        /// <summary>Attacked: every warrior goes for the nearest villager (1d8 + weapon, d20 + weapon/2).</summary>
        void Fight()
        {
            int i = 0;
            foreach (var m in data.members)
            {
                if (m.hp == 0f) continue;
                if (i >= figures.Count) break;
                var f = figures[i++];
                if (f == null) continue;
                Villager target = null;
                float best = 144f;
                foreach (var v in Villager.All)
                {
                    if (v == null || !v.IsAlive) continue;
                    float d = (v.GroundPoint - f.GroundPoint).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        target = v;
                    }
                }
                if (target == null)
                {
                    if ((f.GroundPoint - data.Center).sqrMagnitude > 9f) f.MoveTo(data.Center);
                    continue;
                }
                bool archer = m.role == (int)VillagerRole.Archer;
                float reach = archer ? 6f : 1f;
                if (Mathf.Sqrt(best) > reach)
                {
                    f.MoveTo(target.GroundPoint);
                    continue;
                }
                f.Stop();
                f.Face(target.GroundPoint - f.GroundPoint);
                nextBlow.TryGetValue(f, out float t);
                if (Time.time < t) continue;
                nextBlow[f] = Time.time + (archer ? 1.5f : 1.1f);
                f.PlayAttack(0.6f);
                int dice = Dice.Roll(1, archer ? 6 : 8);
                var weaponStat = VillagerRoles.WeaponStat((VillagerRole)m.role);
                int weapon = weaponStat.HasValue ? StrayWarriors.Level(m, weaponStat.Value) : 0;
                int damage = Mathf.Min(CharacterSettings.Current.hiredDamageCap, dice + weapon);
                var hit = new HitInfo { Damage = damage, DicePart = Mathf.Min(dice, damage), DamageCap = CharacterSettings.Current.hiredDamageCap, HitBonus = weapon / 2, Source = f, Ranged = archer, Multiplier = 1f, BuildingMultiplier = 1f };
                if (archer)
                {
                    var settings = MapData.Instance != null ? MapData.Instance.Gameplay : GameplaySettings.Fallback;
                    Arrow.Launch(f.GroundPoint + new Vector2(0f, 0.6f), target, hit, null, settings);
                }
                else target.ReceiveHit(hit);
            }
        }

        // ------------------------------------------------------------------ book

        public string BookTitle => "Başıboş Savaşçılar";
        public bool NeedsVisitor => false;
        public Vector2 BookAnchor => data.Center;
        public string BookPicture => PH.StrayWarrior;

        public bool BookHit(Vector2 world)
        {
            if ((world - data.Center).sqrMagnitude <= 4f) return true;
            foreach (var f in figures) if (f != null && f.Hitbox.Contains(world)) return true;
            return false;
        }

        public void OnBookOpened() { }

        int Alive
        {
            get
            {
                int n = 0;
                foreach (var f in figures) if (f != null && f.IsAlive) n++;
                return n;
            }
        }

        bool VisitorAtCamp
        {
            get
            {
                float r = S.strayInviteRadius;
                foreach (var v in Villager.All)
                    if (v != null && v.IsAlive && (v.GroundPoint - data.Center).sqrMagnitude <= r * r) return true;
                return false;
            }
        }

        int days = 3;

        public List<string> BookLines()
        {
            var lines = new List<string> { $"{Alive} savaşçı yol üstünde dinleniyor." };
            if (data.hostile) lines.Add("Kılıçlarını çekmişler.");
            else
            {
                lines.Add($"{days} gün için {StrayWarriors.Price(data, days)} Altın istiyorlar (1-7 gün).");
                lines.Add("Kaldıkları sürece savaşır, devriye gezer, avlanır ve depodan yerler: onları doyurmalısın.");
                lines.Add("Çadırları da evleri de yok, diyar diyar gezerler; süre bitince kendiliğinden giderler. Köye katılmazlar.");
                if (!VisitorAtCamp) lines.Add("Anlaşmak için bir köylü yanlarına gitmeli.");
                lines.Add($"Hazinedeki Altın: {Gold()}");
            }
            return lines;
        }

        static int Gold()
        {
            var coin = CharacterSettings.Current.goldCoin;
            return coin != null ? Building.TreasuryCount(coin) : 0;
        }

        public List<(string label, Action action)> BookActions()
        {
            var list = new List<(string, Action)>();
            if (!data.hostile)
            {
                if (days > 1) list.Add(("Gün −", () => days = Mathf.Max(1, days - 1)));
                if (days < 7) list.Add(("Gün +", () => days = Mathf.Min(7, days + 1)));
                int price = StrayWarriors.Price(data, days);
                if (VisitorAtCamp && Gold() >= price)
                    list.Add(($"Anlaş ({days} gün, {price} Altın)", () =>
                    {
                        var coin = CharacterSettings.Current.goldCoin;
                        if (coin != null && Building.SpendFromTreasury(coin, price)) StrayWarriors.Hire(data, this, days, price);
                    }));
            }
            list.Add(("Saldır", () =>
            {
                var sel = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
                if (sel == null) return;
                var targets = new List<ICombatTarget>();
                foreach (var f in figures) if (f != null && f.IsAlive) targets.Add(f);
                foreach (var u in sel)
                    if (u != null && AttackJob.CanAttack(u)) u.Worker?.Assign(new AttackJob(targets));
            }));
            return list;
        }
    }
}
