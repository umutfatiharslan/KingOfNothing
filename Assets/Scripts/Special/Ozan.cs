using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
using KingOfNothing.Goblins;
using KingOfNothing.Units;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// Ozan, "the Melody of the Undying" (Authority; the only Authority character of the game). He never lets go of his
    /// small harp and plays; that is his only work. While he plays he cannot die (his health never falls below 1) and
    /// his melody calms everybody within 5 cells (7 from Music 5): +1 + 0.1 x Music mood an hour, a slower mood drop
    /// and faster steps and work around him. Breath (0-100) runs out in 3 to 24 hours of playing (by Music Mastery) and
    /// comes back twice as fast in silence. Silent, he is a mortal and his mood falls three times as fast. A stun or a
    /// knock interrupts the music for a game hour (not with Unshakable or Endless Melody). He joins the kingdom when it
    /// has 8 people, has repelled a goblin raid and its mood was above 60% for three days.
    /// </summary>
    public class Ozan : MonoBehaviour, IVillagerInfluence
    {
        [Serializable]
        class State
        {
            public float breath = 100f;
            public bool playing;
            public float silencedUntil = -1f;
            public int healDay = -1;
            public bool journalLow;
        }

        public static Ozan Instance { get; private set; }
        public static event Action<bool> PlayingChanged;

        State st = new State();
        Villager v;
        float nextNote;
        float hourCarry;
        float nextLullaby;
        float lastHealth;

        public float Breath => st.breath;
        public bool Playing => st.playing && v != null && !v.IsDead;
        public int Music => v != null ? v.Stats.Get(StatType.MusicMastery) : 1;
        public float Radius => Music >= 5 ? 7f : 5f;
        public float BreathHours => v != null && v.Stats.Has(StatType.MusicMastery, 20) ? 24f : 3f + (Mathf.Max(1, Music) - 1) * 21f / 19f;

        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            hooked = false;
            Instance = null;
            PlayingChanged = null;
        }

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            GameCalendar.MorningStarted += CheckJoin;
            CharacterSave.CapturingVillager += (villager, save) =>
            {
                var o = villager != null ? villager.GetComponent<Ozan>() : null;
                if (o != null) save.extra = "ozan:" + JsonUtility.ToJson(o.st);
            };
            CharacterSave.RestoringVillager += (villager, save) =>
            {
                if (villager == null || villager.Role != VillagerRole.Bard) return;
                var o = Attach(villager);
                if (save.extra != null && save.extra.StartsWith("ozan:"))
                {
                    try { o.st = JsonUtility.FromJson<State>(save.extra.Substring(5)) ?? new State(); }
                    catch (Exception) { }
                }
            };
            CombatRules.DamageBonuses.Add(WarMarchDamage);
        }

        /// <summary>The melody protects this point (the Forest Piper's flute and the Edict Whisper are silenced).</summary>
        public static bool Protects(Vector2 p)
        {
            var o = Instance;
            if (o == null || !o.Playing) return false;
            float r = Mathf.Max(o.Radius, 7f);
            return (o.v.GroundPoint - p).sqrMagnitude <= r * r;
        }

        public static Ozan Attach(Villager villager)
        {
            var o = villager.GetComponent<Ozan>();
            if (o == null) o = villager.gameObject.AddComponent<Ozan>();
            o.v = villager;
            Instance = o;
            VillagerInfluences.Register(o);
            return o;
        }

        /// <summary>He wants to join: 8 people, a repelled raid, three days above 60% mood.</summary>
        static void CheckJoin(int day)
        {
            if (GameSession.Flag("ozan_joined")) return;
            int people = 0;
            foreach (var x in Villager.All) if (x != null && !x.IsDead && !x.IsHired) people++;
            if (people < 8 || GameSession.RaidsRepelled < 1 || GameSession.MoodAverage(3) <= 0.6f) return;
            var spawner = StartingPartySpawner.Instance;
            if (spawner == null) return;
            GameSession.SetFlag("ozan_joined");
            var at = Settlement.Center + UnityEngine.Random.insideUnitCircle.normalized * 10f;
            var ozan = spawner.SpawnVillager(VillagerRole.Bard, at, VillagerOrigin.Free, "Ozan");
            if (ozan == null) return;
            Attach(ozan);
            ozan.AddJournal(JournalLines.OzanJoined);
            KingOfNothing.Lore.Archive.UnlockLore("Ozan");
        }

        void Awake()
        {
            v = GetComponent<Villager>();
            Instance = this;
        }

        void OnDestroy()
        {
            VillagerInfluences.Unregister(this);
            if (Instance == this) Instance = null;
        }

        /// <summary>Çal / Sus: the player starts or stops the music.</summary>
        public void SetPlaying(bool on)
        {
            if (on && (st.breath <= 0f || Time.time < st.silencedUntil)) return;
            if (st.playing == on) return;
            st.playing = on;
            v.OzanPlaying = on;
            if (!on) v.AddJournal(JournalLines.OzanStops);
            // the bard's own pictures (Bard_Sing with his lute) when there are any, else the small harp in his hand
            var sing = v.Movement != null && v.Movement.Animations != null ? v.Movement.Animations.sing : null;
            bool drawn = sing != null && sing.Length > 0;
            if (v.Movement != null) v.Movement.LoopOverride = on && drawn ? sing : null;
            if (on && !drawn) HandItem.Show(v, PH.SmallHarp, new Vector2(0.25f, 0.4f));
            else HandItem.Hide(v, PH.SmallHarp);
            PlayingChanged?.Invoke(on);
        }

        void Update()
        {
            if (v == null || v.IsDead) return;
            float hours = GameClock.HoursFromSeconds(Time.deltaTime);
            v.OzanPlaying = Playing;
            if (v.Movement != null && v.Movement.Animations != null)
            {
                var sing = v.Movement.Animations.sing;
                v.Movement.LoopOverride = Playing && sing != null && sing.Length > 0 ? sing : null;
            }
            // a stun or a knock interrupts the music (not with Unshakable or Endless Melody)
            bool steady = v.Stats.Has(StatType.Defense, 20) || v.Stats.Has(StatType.MusicMastery, 20);
            if (Playing && !steady && v.Status != null && v.Status.IsStunned)
            {
                SetPlaying(false);
                st.silencedUntil = Time.time + KingOfNothing.World.MapData.Instance.Gameplay.HourSeconds;
            }
            if (Playing)
            {
                st.breath = Mathf.Max(0f, st.breath - 100f / BreathHours * hours);
                if (st.breath < 20f && !st.journalLow)
                {
                    st.journalLow = true;
                    v.AddJournal(JournalLines.OzanBreathLow);
                }
                if (st.breath <= 0f) SetPlaying(false);
                Notes();
                Lullaby();
                EndlessHeal();
                hourCarry += hours;
                if (hourCarry >= 1f)
                {
                    hourCarry -= 1f;
                    int listeners = Listeners();
                    var s = StatSettings.Current;
                    v.GainXp(StatType.MusicMastery, s.musicHourXp + s.musicListenerXp * listeners);
                    if (GameCalendar.IsNight && UnityEngine.Random.value < 0.15f) v.AddJournal(JournalLines.OzanNight);
                }
            }
            else
            {
                st.breath = Mathf.Min(100f, st.breath + 200f / BreathHours * hours);
                if (st.breath >= 100f) st.journalLow = false;
                // full breath and low spirits: he picks the harp up himself
                if (st.breath >= 100f && v.MoodShare < 0.4f && Time.time >= st.silencedUntil && !v.Brain.IsSleeping) SetPlaying(true);
            }
        }

        int Listeners()
        {
            int n = 0;
            float r2 = Radius * Radius;
            foreach (var x in Villager.All)
                if (x != null && x != v && !x.IsDead && (x.GroundPoint - v.GroundPoint).sqrMagnitude <= r2) n++;
            return n;
        }

        void Notes()
        {
            if (Time.time < nextNote) return;
            // fewer notes as the breath runs out
            nextNote = Time.time + Mathf.Lerp(1.6f, 0.5f, st.breath / 100f);
            var head = v.GroundPoint + new Vector2(UnityEngine.Random.Range(-0.3f, 0.3f), 1.2f);
            Effects.Puff(head, new Color(0.42f, 0.35f, 0.8f, 0.85f), 0.12f, 0.2f, 1.4f, new Vector2(UnityEngine.Random.Range(-0.15f, 0.15f), 0.6f));
            // now and then a note in his bubble (Note1..Note5: only the bard shows them)
            if (Time.time >= nextNoteBubble && !SpeechBubble.HasBubble(v.transform))
            {
                nextNoteBubble = Time.time + UnityEngine.Random.Range(5f, 9f);
                SpeechBubble.ShowIcon(v.transform, 1.45f, BubbleIcon.Note);
            }
        }

        float nextNoteBubble;

        /// <summary>Lullaby (Music 10): every 30 s enemies within 4 cells fall asleep for 6 s (Will DC 12); damage wakes them.</summary>
        void Lullaby()
        {
            if (!v.Stats.Has(StatType.MusicMastery, 10) || Time.time < nextLullaby) return;
            nextLullaby = Time.time + 30f;
            foreach (var g in Goblin.All)
            {
                if (g == null || g.IsDead || g.Type == GoblinType.LastJudgement || g.Type == GoblinType.Mother) continue;
                if ((g.GroundPoint - v.GroundPoint).sqrMagnitude > 16f) continue;
                if (CombatRules.Save(g.SaveValue, 12)) continue;
                g.Status?.Sleep(6f);
                SpeechBubble.ShowText(g.transform, g.Hitbox.height + 0.2f, "hrrr...", BubbleStyle.Goblin);
                v.GainXp(StatType.MusicMastery, StatSettings.Current.lullabyXp);
            }
            // The Sheep's Pleas fall asleep too
            foreach (var sh in KingOfNothing.Animals.Sheep.All)
            {
                if (sh == null || !(sh.Special is SheepPleas) || (sh.GroundPoint - v.GroundPoint).sqrMagnitude > 16f) continue;
                if (CombatRules.Save(0, 12)) continue;
                StatusEffects.Of(sh).Sleep(6f);
                v.GainXp(StatType.MusicMastery, StatSettings.Current.lullabyXp);
            }
        }

        /// <summary>Endless Melody (Music 20): once a day +20 HP to everybody within 7 cells.</summary>
        void EndlessHeal()
        {
            if (!v.Stats.Has(StatType.MusicMastery, 20) || st.healDay == GameCalendar.Day) return;
            st.healDay = GameCalendar.Day;
            foreach (var x in Villager.All)
            {
                if (x == null || x.IsDead || (x.GroundPoint - v.GroundPoint).sqrMagnitude > 49f) continue;
                x.Heal(20f, null, false);
                Effects.HealRing(x.transform, 0.6f);
            }
        }

        /// <summary>The melody on the listeners (and on Ozan himself).</summary>
        public void Apply(Villager x, ref VillagerEffects e)
        {
            if (!Playing || x == null) return;
            if (x == v)
            {
                e.MoodUp += 5f;
                return;
            }
            if ((x.GroundPoint - v.GroundPoint).sqrMagnitude > Radius * Radius) return;
            e.MoodUp += 1f + 0.1f * Music;
            e.NaturalDrop *= v.Stats.Has(StatType.MusicMastery, 5) ? 0.6f : 0.7f;
            float area = v.Stats.Has(StatType.MusicMastery, 20) ? 0.2f : v.Stats.Has(StatType.MusicMastery, 15) ? 0.15f : v.Stats.Has(StatType.MusicMastery, 10) ? 0.1f : v.Stats.Has(StatType.MusicMastery, 5) ? 0.05f : 0f;
            e.WorkSource += area;
        }

        /// <summary>War March (Music 15): blows +25% within 6 cells (no faster blows: speed never changes).</summary>
        static float WarMarchDamage(Villager x) => InWarMarch(x) ? 1.25f : 1f;

        static bool InWarMarch(Villager x)
        {
            var o = Instance;
            if (o == null || !o.Playing || x == null || !o.v.Stats.Has(StatType.MusicMastery, 15)) return false;
            return (x.GroundPoint - o.v.GroundPoint).sqrMagnitude <= 36f;
        }
    }
}
