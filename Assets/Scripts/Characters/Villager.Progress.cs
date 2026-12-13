using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Characters
{
    public partial class Villager
    {
        // ------------------------------------------------------------------ experience

        /// <summary>
        /// XP multiplier of a stat (Stat Tablosu 3.4): (1 + permanent bonuses) x temporary multipliers, clamped to
        /// x0.5 .. x3. Permanent: school trainings, aptitude, giant bones (Health), the worn labour title, Witness of
        /// Silence, read Ancient Inscriptions, the First Silence, the Hill of the Living. Temporary: Hearth Master meat, Knowledge Nectar.
        /// </summary>
        public float XpMultiplier(StatType stat)
        {
            var s = S;
            float now = GameClock.Now;
            float permanent = 0f;
            if (stat == StatType.Health)
            {
                permanent += s.giantBoneBonus * Mathf.Min(s.giantBoneMax, memory.giantBones);
            }
            else
            {
                permanent += s.schoolPerTraining * stats.Trainings(stat);
                if (HasAptitude(stat)) permanent += s.aptitudeBonus;
                var labor = Characters.Titles.LaborTitleOf(stat);
                if (labor != TitleType.None && titles.Active == labor) permanent += s.titleBonus;
                if (titles.Wears(TitleType.WitnessOfSilence) && System.Array.IndexOf(StatInfo.Improvable, stat) >= 0) permanent += s.witnessBonus;
                if (now < memory.hillBonusUntil) permanent += s.hillBonus;
            }
            if (memory.inscriptionStats.Contains((int)stat)) permanent += s.inscriptionBonus;
            if (memory.firstSilence && System.Array.IndexOf(StatInfo.Improvable, stat) >= 0) permanent += s.firstSilenceBonus;
            float temporary = 1f;
            if (now < memory.boostedUntil && memory.boostedStats.Contains((int)stat)) temporary *= s.hearthMeatMultiplier;
            if (now < memory.essenceUntil && memory.essenceKind == (int)NectarKind.Knowledge) temporary *= s.knowledgeNectarMultiplier;
            return Mathf.Clamp((1f + permanent) * temporary, s.multiplierMin, s.multiplierMax);
        }


        /// <summary>
        /// Experience from an action (multiplied by the XP multiplier stack). Stats at 0, innate stats and stats at
        /// their cap learn nothing; Health learns only from bones (callers decide).
        /// </summary>
        public void GainXp(StatType stat, float amount)
        {
            if (amount <= 0f || dead || !StatInfo.GainsXp(stat) || !stats.CanDo(stat)) return;
            if (stats.Base(stat) >= stats.Cap(stat)) return;
            float total = amount * XpMultiplier(stat);
            stats.AddXp(stat, total, S.XpToNext);
            // developer popups: summed per stat, shown small and rarely
            if (DevNumbers.Visible)
            {
                pendingXp.TryGetValue(stat, out float sum);
                pendingXp[stat] = sum + total;
            }
        }

        readonly System.Collections.Generic.Dictionary<StatType, float> pendingXp = new System.Collections.Generic.Dictionary<StatType, float>();
        float nextXpPopup;

        /// <summary>Shows the summed experience of the last interval (developer mode only).</summary>
        void FlushXpPopups()
        {
            if (Time.unscaledTime < nextXpPopup) return;
            nextXpPopup = Time.unscaledTime + C.xpPopupInterval;
            if (pendingXp.Count == 0) return;
            if (unit != null && !unit.IsHidden && DevNumbers.Visible)
            {
                StatType best = default;
                float bestXp = 0f, all = 0f;
                foreach (var kv in pendingXp)
                {
                    all += kv.Value;
                    if (kv.Value > bestXp) { bestXp = kv.Value; best = kv.Key; }
                }
                string text = pendingXp.Count == 1 ? $"+{bestXp:0} {StatInfo.Name(best)} XP" : $"+{all:0} XP";
                DevNumbers.Show(transform, text, new Color(0.55f, 1f, 0.45f), C.xpPopupScale);
            }
            pendingXp.Clear();
        }

        void OnStatChanged(StatType stat, int oldLevel, int newLevel)
        {
            if (stat == StatType.Health) UpdateMaxHealth(true);
        }

        void OnLevelGained(StatType stat, int oldLevel, int newLevel)
        {
            if (newLevel <= oldLevel || dead) return;
            // Stops a moment and looks at the tool; sometimes an up arrow
            BodyLanguage.Play(this, BodyCue.LookAtTool);
            Say(PH.SymUp, 0.3f);
            AddMood(C.levelUpMood);
            AddJournal(JournalLines.Format(JournalLines.LevelUp, StatInfo.Name(stat)));
            DevNumbers.Show(transform, $"{StatInfo.Name(stat)} {newLevel}!", new Color(1f, 0.85f, 0.25f));
            for (int m = StatBlock.MilestoneInterval; m <= StatBlock.MaxLevel; m += StatBlock.MilestoneInterval)
            {
                if (oldLevel >= m || newLevel < m || stats.Cap(stat) < m) continue;
                var milestone = Milestones.At(stat, m);
                if (milestone == null) continue;
                OnMilestone(milestone);
            }
            LevelUp?.Invoke(this, stat, newLevel);
        }

        /// <summary>A milestone opened: a long look at the tool, a star, a personal sentence, mood for him and those near.</summary>
        void OnMilestone(Milestone milestone)
        {
            BodyLanguage.Play(this, BodyCue.LookAtTool, 3f, true);
            Say(PH.SymStar, 1f, true);
            AddMood(C.milestoneMood);
            foreach (var other in All)
                if (other != null && other != this && (other.GroundPoint - GroundPoint).sqrMagnitude <= 25f) other.AddMood(C.milestoneNearMood);
            AddJournal(milestone.Journal);
            DevNumbers.Show(transform, milestone.Name, new Color(1f, 0.85f, 0.25f));
        }

        // ------------------------------------------------------------------ titles

        /// <summary>Counts something for the titles (100 trees cut, 20 buildings...).</summary>
        public void CountTitle(TitleCounter counter, int amount = 1)
        {
            if (dead) return;
            titles.Add(counter, amount);
            CheckTitles();
        }

        public void CheckTitles()
        {
            var c = C;
            TryEarn(TitleType.LordOfAxes, titles.Count(TitleCounter.TreesCut) >= c.laborTitleCount);
            TryEarn(TitleType.ChildOfMountains, titles.Count(TitleCounter.StonesBroken) >= c.laborTitleCount);
            TryEarn(TitleType.HeirOfAbundance, titles.Count(TitleCounter.Harvests) >= c.laborTitleCount);
            TryEarn(TitleType.EyesOfTheWild, titles.Count(TitleCounter.AnimalsHunted) >= c.laborTitleCount);
            TryEarn(TitleType.SageOfTheDepths, titles.Count(TitleCounter.FishCaught) >= c.laborTitleCount);
            TryEarn(TitleType.KingOfBreads, titles.Count(TitleCounter.BreadBaked) >= c.laborTitleCount && titles.Count(TitleCounter.MeatCooked) >= c.laborTitleCount
                                            && titles.Count(TitleCounter.FishCooked) >= c.laborTitleCount && titles.Count(TitleCounter.HearthMeatCooked) >= c.laborTitleCount);
            TryEarn(TitleType.ArchitectOfKingdoms, titles.Count(TitleCounter.BuildingsBuilt) >= c.architectTitleCount);
            TryEarn(TitleType.ShieldOfComrades, titles.Count(TitleCounter.HitsTaken) >= c.laborTitleCount);
            TryEarn(TitleType.EndOfWalls, titles.Count(TitleCounter.EnemyStructures) >= c.wallsTitleCount);
            TryEarn(TitleType.KeeperOfLife, titles.Count(TitleCounter.Heals) >= c.keeperTitleCount);
            TryEarn(TitleType.Deserter, titles.Count(TitleCounter.Flights) >= c.deserterTitleCount);
        }

        void TryEarn(TitleType type, bool condition)
        {
            if (!condition || titles.Has(type)) return;
            if (titles.Earn(type)) OnTitleEarned(type);
        }

        /// <summary>Earns a title from an event (Born from Ashes, Witness of Silence, Kinslayer).</summary>
        public void EarnTitle(TitleType type)
        {
            if (titles.Earn(type)) OnTitleEarned(type);
        }

        public void OnTitleEarned(TitleType type)
        {
            var info = Characters.Titles.Info(type);
            if (info == null) return;
            // Titles are for the player only: nobody else speaks of them or writes them down
            RefreshNameTag();
            if (type == TitleType.WitnessOfSilence) UpdateMaxHealth(true);
        }

        public bool WearTitle(TitleType type)
        {
            if (!titles.Wear(type)) return false;
            RefreshNameTag();
            mood.value = Mathf.Min(mood.value, MoodCap);
            return true;
        }
    }
}
