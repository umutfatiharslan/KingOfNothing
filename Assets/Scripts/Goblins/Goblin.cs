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
    /// <summary>Everything a goblin keeps when the game is saved (rolled values are never rolled again).</summary>
    [Serializable]
    public class GoblinSave
    {
        public string id;
        public int type;
        public int level;
        public string name;
        public float x, y;
        public float health, maxHealth, baseMaxHealth;
        public int damage, dicePart;
        public float regen;
        public int fuse;
        public float size;
        public int tint;
        public int group = -1;
        public int camp = -1;
        public bool motherChild;
        public bool watcher;
        public int bornDay;
        public List<int> gifts = new List<int>();
        public string giftState;
        public string extra;
    }

    /// <summary>
    /// A goblin (Goblinler): a creature with a stat block that never improves. Rolled at birth in this order: level
    /// (1d20 + Weight of Time), HP, damage, regeneration, Gifts, colour, size (and the fuse of a dynamite thrower).
    /// It regenerates out of a fight, leaves bones when it dies and is hit and saves like a D&D creature. What it does
    /// is decided by its GoblinBrain.
    /// </summary>
    public partial class Goblin : MonoBehaviour, ICombatant, IStatusHost, IHealthDisplay
    {
        public static readonly List<Goblin> All = new List<Goblin>();
        public static event Action<Goblin, Component> Died;

        string id;
        GoblinType type;
        int level;
        string goblinName;
        float health, maxHealth, baseMaxHealth;
        int damage, dicePart;
        float regen;
        int fuse;
        float size = 1f;
        int tintIndex;
        int bornDay;
        bool motherChild;
        bool dead;
        float lastCombat = -999f;
        StatusEffects status;

        public readonly List<Gift> Carried = new List<Gift>();
        public GiftState GiftData = new GiftState();
        public GoblinStatBlock Block { get; private set; }
        public GoblinBrain Brain { get; private set; }
        public int Group { get; set; } = -1;
        public int Camp { get; set; } = -1;
        public bool Watcher { get; set; }
        /// <summary>Extra state of the bosses (Last Judgement, Mother) or the half-transformed.</summary>
        public string Extra { get; set; }

        static GoblinSettings S => GoblinSettings.Current;

        public string Id => id;
        public GoblinType Type => type;
        /// <summary>Level I-V (0 = no level: half-transformed, bosses).</summary>
        public int Level => level;
        public int K => Mathf.Max(0, level - 1);
        public string GoblinName => goblinName;
        public float Health => health;
        public float MaxHealth => maxHealth;
        public float BaseMaxHealth => baseMaxHealth;
        public bool MotherChild => motherChild;
        public int BornDay => bornDay;
        public int DaysLived => Mathf.Max(0, GameCalendar.Day - bornDay);
        public float Size => size;
        public int FuseSeconds => fuse;
        public bool InFight => Time.time - lastCombat < S.regenDelay;
        public float LastCombatTime => lastCombat;
        public StatusEffects Status => status;
        public bool Has(Gift g) => Carried.Contains(g);
        public int GiftDC => 12 + K / 2;

        // ------------------------------------------------------------------ stats with modifiers

        /// <summary>A blow of this goblin (its rolled damage x the goblins' strength setting).</summary>
        public int BaseDamage => Mathf.Max(1, Mathf.RoundToInt(damage * S.strength));
        public int DicePart => Mathf.Min(BaseDamage, Mathf.RoundToInt(dicePart * S.strength));
        public int HitBonus => (Block != null ? Block.hitBonus : 4) + K / 2 + GiftEffects.HitBonus(this);
        public int BaseArmor => (Block != null ? Block.armorClass : 12) + K / 2 + (Has(Gift.NumbShell) ? 2 : 0);
        public int SaveValue => (Block != null ? Block.save : 0) + K / 2 + GreatChiefAura();
        public float Interval => (Block != null ? Block.interval : 1f) / GiftEffects.AttackSpeed(this);
        public float Reach => Block != null ? Block.reach : 1f;
        public float Range => Watcher ? S.towerRange : Block != null ? Block.range : 0f;
        public float BuildingMultiplier => Block != null ? Block.buildingMultiplier : 1f;

        public float Perception
        {
            get
            {
                return Watcher ? S.towerPerception : Block != null ? Block.perception : 8f;
            }
        }

        public float WalkSpeed
        {
            get
            {
                float s = S.baseWalkSpeed * (Block != null ? Block.speed : 1f);
                if (Has(Gift.NumbShell)) s *= 0.8f;
                s *= GiftEffects.WalkMultiplier(this);
                if (status != null) s *= status.SlowMultiplier;
                return s;
            }
        }


        int GreatChiefAura()
        {
            float r2 = S.greatChiefAuraRadius * S.greatChiefAuraRadius;
            foreach (var g in All)
                if (g != null && g != this && !g.dead && g.type == GoblinType.GreatChief && (g.GroundPoint - GroundPoint).sqrMagnitude <= r2) return S.greatChiefAuraSave;
            return 0;
        }

        // ------------------------------------------------------------------ birth

        /// <summary>Creates and rolls a new goblin.</summary>
        public static Goblin Spawn(GoblinType type, Vector2 position, int group = -1, int camp = -1, bool motherChild = false, int forcedLevel = 0)
        {
            var g = Create(position);
            g.Born(type, motherChild, forcedLevel);
            g.Group = group;
            g.Camp = camp;
            g.FinishSetup();
            return g;
        }

        /// <summary>
        /// Developer mode: a goblin of a kind with a chosen level (0 = rolled) and Gift (-1 = rolled, 0 = none, else
        /// exactly this one Gift).
        /// </summary>
        public static Goblin SpawnChosen(GoblinType type, Vector2 position, int level, int gift)
        {
            var g = Create(position);
            g.Born(type, false, Mathf.Max(0, level));
            if (level > 0 && g.Block.hasLevel) g.level = Mathf.Clamp(level, 1, g.Block.maxLevel);
            if (gift >= 0)
            {
                g.Carried.Clear();
                if (gift > 0) g.Carried.Add((Gift)gift);
            }
            g.FinishSetup();
            return g;
        }

        static Goblin Create(Vector2 position)
        {
            // never in water or inside something (the camps stand in the swamp)
            position = Standable(position);
            var go = new GameObject("Goblin");
            go.transform.position = new Vector3(position.x, position.y, 0f);
            var g = go.AddComponent<Goblin>();
            return g;
        }

        void Born(GoblinType newType, bool child, int forcedLevel)
        {
            var s = S;
            type = newType;
            Block = s.Stats(type);
            motherChild = child;
            id = Guid.NewGuid().ToString("N");
            bornDay = GameCalendar.Day;
            // 1. level
            level = Block.hasLevel ? (forcedLevel > 0 ? forcedLevel : RollLevel()) : 0;
            if (type == GoblinType.CampChief) level = Dice.D20() >= 16 ? 5 : 4;
            if (type == GoblinType.GreatChief) level = 5;
            if (Block.hasLevel) level = Mathf.Clamp(level, 1, Block.maxLevel);
            if (Block.halfLevel && level > 0) level = Mathf.Max(1, Mathf.CeilToInt(level / 2f));
            // 2. HP (+2d10 per level step), times the goblins' strength setting
            var hp = Block.health;
            int dice = hp.count + s.healthDicePerLevel * K * (hp.sides == 10 ? 1 : 0);
            float rolled = Dice.Roll(dice, hp.sides, hp.bonus);
            if (hp.sides != 10 && K > 0) rolled += Dice.Roll(s.healthDicePerLevel * K, 10, 0);
            if (type == GoblinType.CampChief) rolled += Dice.Roll(4, 10, 0);
            if (type == GoblinType.GreatChief) rolled += Dice.Roll(8, 10, 0);
            baseMaxHealth = Mathf.Max(1f, Mathf.Round(rolled * s.strength));
            // 3. damage (rolled once; the dice part doubles on a critical)
            var dmg = Block.damage;
            dicePart = Dice.Roll(dmg.count, dmg.sides, 0);
            damage = dicePart + dmg.bonus + Block.damagePerLevel * K;
            // 4. regeneration per game hour
            regen = Block.regen.Roll() * (Block.regenHalf ? 0.5f : 1f);
            // 5. Gifts
            Carried.Clear();
            Carried.AddRange(GiftRoller.Roll(type, motherChild));
            // 6. colour, 7. size (more HP, bigger), fuse
            int d10 = Dice.Range(1, 10);
            tintIndex = d10 <= 3 ? 0 : d10 <= 5 ? 1 : d10 <= 7 ? 2 : d10 == 8 ? 3 : d10 == 9 ? 4 : 5;
            float minHp = hp.count + hp.bonus, maxHp = hp.count * hp.sides + hp.bonus;
            float share = maxHp > minHp ? Mathf.Clamp01((rolled - minHp) / (maxHp - minHp)) : 0.5f;
            size = Mathf.Lerp(s.sizeRange.x, s.sizeRange.y, share);
            fuse = s.fuse.Roll();
            goblinName = GrukCipher.NewName(type);
            maxHealth = baseMaxHealth;
            health = maxHealth;
            GiftEffects.OnBirth(this);
        }

        int RollLevel()
        {
            var s = S;
            int weight = Mathf.Min(s.weightOfTimeMax, GameCalendar.Day / Mathf.Max(1, s.weightOfTimeDays));
            int roll = Dice.D20() + weight;
            if (roll <= s.levelI) return 1;
            if (roll <= s.levelII) return 2;
            if (roll <= s.levelIII) return 3;
            if (roll <= s.levelIV) return 4;
            return 5;
        }

        void FinishSetup()
        {
            name = $"Goblin {goblinName}";
            status = StatusEffects.Of(this);
            Brain = GetComponent<GoblinBrain>();
            if (Brain == null) Brain = gameObject.AddComponent<GoblinBrain>();
            Brain.Bind(this);
            BuildVisual();
            if (!All.Contains(this)) All.Add(this);
            if (!CombatTargets.Enemies.Contains(this)) CombatTargets.Enemies.Add(this);
        }

        public void SetMaxHealth(float value, bool keepRatio)
        {
            float ratio = maxHealth > 0f ? health / maxHealth : 1f;
            maxHealth = Mathf.Max(1f, value);
            health = keepRatio ? Mathf.Clamp(maxHealth * ratio, health > 0f ? 1f : 0f, maxHealth) : Mathf.Min(health, maxHealth);
            HealthBar.NotifyUnit(this);
        }

        public void SetHealth(float value)
        {
            health = Mathf.Clamp(value, 0f, maxHealth);
            HealthBar.NotifyUnit(this);
        }

        public void Heal(float amount)
        {
            if (dead || amount <= 0f) return;
            health = Mathf.Min(maxHealth, health + amount);
            HealthBar.NotifyUnit(this);
        }

        public void SetBaseDamage(int value)
        {
            damage = Mathf.Max(1, value);
            dicePart = Mathf.Min(dicePart, damage);
        }

        /// <summary>The birth maximum (Gifts that change the birth health set it).</summary>
        public void SetBaseMaxHealth(float value)
        {
            baseMaxHealth = Mathf.Max(1f, value);
            if (health >= maxHealth - 0.01f || maxHealth <= 0f)
            {
                maxHealth = baseMaxHealth;
                health = maxHealth;
            }
        }

        /// <summary>The drawn size: x1 for everyone (GoblinSettings.sameSizeForAll), else the rolled size times the size of its kind.</summary>
        public float BodyScale => S.sameSizeForAll ? 1f : size * (Block != null ? Block.scale : 1f);

        public void SetSize(float value)
        {
            size = Mathf.Max(0.2f, value);
            RefreshScale();
        }

        /// <summary>A share of a bonded brother's blow (United Heart): no Gifts, no hit roll.</summary>
        public void TakeShared(float amount)
        {
            if (dead || amount <= 0f) return;
            health = Mathf.Max(0f, health - amount);
            HealthBar.NotifyUnit(this);
            if (health <= 0f && !GiftEffects.OnLethal(this, default, Mathf.RoundToInt(amount))) Die(null);
        }

        public void MarkCombat() => lastCombat = Time.time;

        // ------------------------------------------------------------------ life

        float regenCarry;

        void Update()
        {
            if (dead) return;
            float hours = GameClock.HoursFromSeconds(Time.deltaTime);
            // Regeneration: 30 s after the last blow; bleeding and burning stop it
            bool hurtByStatus = status != null && (status.IsBleeding || status.IsBurning);
            if (!InFight && !hurtByStatus && health < maxHealth && regen > 0f)
            {
                regenCarry += regen * hours;
                if (regenCarry >= 1f)
                {
                    int whole = Mathf.FloorToInt(regenCarry);
                    regenCarry -= whole;
                    Heal(whole);
                    if (Brain != null) Brain.LickWounds();
                }
            }
            GiftEffects.Tick(this, Time.deltaTime);
            UpdateMovement(Time.deltaTime);
            KeepApart(Time.deltaTime);
            UpdateVisual(Time.deltaTime);
        }

        // ------------------------------------------------------------------ ICombatant

        public bool IsAlive => this != null && !dead && health > 0f && isActiveAndEnabled;
        public string DisplayName => GrukCipher.CardName(this);
        public Rect Hitbox
        {
            get
            {
                Vector2 p = transform.position;
                float w = 0.6f * BodyScale, h = 0.9f * BodyScale;
                // the drawn body decides (its middle part: the frames have empty space around the goblin)
                var drawn = BodyRenderer;
                if (drawn != null && drawn.sprite != null)
                {
                    var b = drawn.bounds;
                    w = Mathf.Max(w, b.size.x * 0.45f);
                    h = Mathf.Max(h, (b.max.y - p.y) * 0.75f);
                }
                // a watcher on a tower is hit (and clicked) up on the deck
                float up = PerchHeight;
                if (drawn != null && drawn.sprite != null && up > 0f) h = Mathf.Max(0.9f * BodyScale, (drawn.bounds.max.y - p.y - up) * 0.75f);
                return new Rect(p.x - w * 0.5f, p.y - 0.15f + up, w, h + 0.1f);
            }
        }
        public Vector2 GroundPoint => transform.position;
        public TargetKind TargetKind => TargetKind.Enemy;
        public bool Moves => true;
        public bool IsPlayerSide => false;
        public int ArmorClass => GiftEffects.ArmorClass(this, BaseArmor);
        public int SaveBonus(SaveKind kind) => SaveValue;
        public bool ImmuneToStatus => type == GoblinType.LastJudgement && GiftEffects.JudgementShielded(this);
        public float StatusIconHeight => Hitbox.height + 0.1f;
        public float CurrentHealth => health;
        public float MaximumHealth => maxHealth;
        public Vector3 BarAnchor => transform.position + new Vector3(0f, Hitbox.height + 0.12f, 0f);
        public bool BarHidden => FogOfWar.IsHidden(transform.position) || GiftEffects.InSmoke(this);

        public void TakeStatusDamage(int amount)
        {
            if (dead || amount <= 0) return;
            if (type == GoblinType.LastJudgement && Has(Gift.OldBlood) && status != null && status.IsBleeding) return;
            health = Mathf.Max(0f, health - amount);
            HealthBar.NotifyUnit(this);
            if (health <= 0f && !GiftEffects.OnLethal(this, default, amount)) Die(null);
        }

        /// <summary>A blow: the hit roll against its AC (unless the attacker already rolled), the damage, the Gifts.</summary>
        public int ReceiveHit(HitInfo hit)
        {
            if (dead || hit.Training) return 0;
            MarkCombat();
            Brain?.OnAttacked(hit);
            if (GiftEffects.Immune(this, hit)) return 0;
            if (hit.SetToOne)
            {
                health = Mathf.Min(health, 1f);
                HealthBar.NotifyUnit(this);
                return 0;
            }
            if (!CombatRules.RollToHit(ref hit, ArmorClass, status != null && status.Helpless))
            {
                CombatRules.Miss(this, hit);
                return 0;
            }
            float dmg = CombatRules.RolledDamage(ref hit, SaveValue);
            dmg = GiftEffects.Incoming(this, hit, dmg);
            if (dmg <= 0f)
            {
                CombatRules.Feedback(this, hit, false);
                return 0;
            }
            int dealt = Mathf.Max(1, Mathf.RoundToInt(dmg));
            float before = health;
            health = Mathf.Max(0f, health - dealt);
            GiftData.fightDamage += before - health;
            HealthBar.NotifyUnit(this);
            if (!ImmuneToStatus) CombatRules.ApplyStatus(this, hit);
            CombatRules.Feedback(this, hit, hit.Crit);
            if (GameModeManager.IsDeveloperMode) DevNumbers.Show(transform, hit.Crit ? $"-{dealt}!" : $"-{dealt}", new Color(1f, 0.85f, 0.4f));
            GiftEffects.AfterDamaged(this, hit, before - health);
            if (type == GoblinType.ChainGuard) LastJudgement.GuardHit(this, before - health);
            if (type == GoblinType.Mother || type == GoblinType.LastJudgement) GetComponent<IBossBrain>()?.OnHit(hit);
            if (health <= 0f)
            {
                if (GiftEffects.OnLethal(this, hit, dealt)) return Mathf.RoundToInt(before - health);
                Die(hit.Attacker != null ? hit.Attacker : hit.Source);
            }
            return Mathf.RoundToInt(before - Mathf.Max(0f, health));
        }

        /// <summary>A blast or another area hit that already decided the damage (saves handled by the caller).</summary>
        public int TakeAreaDamage(float amount, Component source)
        {
            if (dead || amount <= 0f) return 0;
            var hit = HitInfo.Area(Mathf.RoundToInt(amount), source, SaveKind.None, 0);
            hit.PreRolled = true;
            hit.Hit = true;
            return ReceiveHit(hit);
        }

        // ------------------------------------------------------------------ death

        public bool IsDead => dead;

        public void Die(Component killer)
        {
            if (dead) return;
            dead = true;
            health = 0f;
            All.Remove(this);
            CombatTargets.Enemies.Remove(this);
            var s = S;
            var block = Block;
            var map = MapData.Instance;
            var c = CharacterSettings.Current;
            // Bones (40% a small bone, 60% a skull; chiefs both). Only a falling skull shows the death animation
            bool skull = map != null && block != null && c.skull != null && Dice.Chance(block.skullChance);
            if (skull) Remains.LeaveSkull(GroundPoint, map);
            if (map != null && block != null && Dice.Chance(block.boneChance)) Remains.LeaveBones(1, GroundPoint, map);
            GoblinKnowledge.CountKill(this);
            GoblinCards.Remember(this);
            KingOfNothing.Special.OldestTale.NotifyDeath(maxHealth, 0f);
            GiftEffects.OnDeath(this, killer);
            Died?.Invoke(this, killer);
            // the others vanish in a cloud of dust
            if (!skull) Effects.Play(FxKind.Dust, transform.position, 0.9f, new Color(0.6f, 0.65f, 0.5f, 0.9f));
            Destroy(gameObject);
        }

        /// <summary>Removed without dying (a camp going to sleep, a group leaving).</summary>
        public void Despawn()
        {
            dead = true;
            All.Remove(this);
            CombatTargets.Enemies.Remove(this);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            All.Remove(this);
            CombatTargets.Enemies.Remove(this);
        }

        // ------------------------------------------------------------------ save

        public GoblinSave Capture()
        {
            var boss = GetComponent<IBossBrain>();
            if (boss != null) Extra = boss.Save();
            return CaptureData();
        }

        GoblinSave CaptureData() => new GoblinSave
        {
            id = id, type = (int)type, level = level, name = goblinName, x = transform.position.x, y = transform.position.y,
            health = health, maxHealth = maxHealth, baseMaxHealth = baseMaxHealth, damage = damage, dicePart = dicePart,
            regen = regen, fuse = fuse, size = size, tint = tintIndex,
            group = Group, camp = Camp, motherChild = motherChild, watcher = Watcher, bornDay = bornDay,
            gifts = Carried.ConvertAll(g => (int)g), giftState = JsonUtility.ToJson(GiftData), extra = Extra,
        };

        public static Goblin Restore(GoblinSave s)
        {
            if (s == null) return null;
            var g = Create(new Vector2(s.x, s.y));
            g.id = s.id;
            g.type = (GoblinType)s.type;
            g.Block = S.Stats(g.type);
            g.level = s.level;
            g.goblinName = s.name;
            g.maxHealth = Mathf.Max(1f, s.maxHealth);
            g.baseMaxHealth = Mathf.Max(1f, s.baseMaxHealth);
            g.health = Mathf.Clamp(s.health, 1f, g.maxHealth);
            g.damage = s.damage;
            g.dicePart = s.dicePart;
            g.regen = s.regen;
            g.fuse = s.fuse;
            g.size = s.size > 0f ? s.size : 1f;
            g.tintIndex = s.tint;
            g.Group = s.group;
            g.Camp = s.camp;
            g.motherChild = s.motherChild;
            g.Watcher = s.watcher;
            g.bornDay = s.bornDay;
            g.Extra = s.extra;
            g.Carried.Clear();
            if (s.gifts != null) foreach (var x in s.gifts) g.Carried.Add((Gift)x);
            if (!string.IsNullOrEmpty(s.giftState))
            {
                try { g.GiftData = JsonUtility.FromJson<GiftState>(s.giftState) ?? new GiftState(); }
                catch (Exception) { g.GiftData = new GiftState(); }
            }
            g.FinishSetup();
            // the bosses take their own brains back
            if (g.type == GoblinType.LastJudgement) g.gameObject.AddComponent<LastJudgement>().Load(g.Extra);
            if (g.type == GoblinType.Mother) g.gameObject.AddComponent<MotherOfRedLake>().Load(g.Extra);
            return g;
        }

        public static Goblin Find(string goblinId)
        {
            if (string.IsNullOrEmpty(goblinId)) return null;
            foreach (var g in All) if (g != null && g.id == goblinId) return g;
            return null;
        }
    }
}
