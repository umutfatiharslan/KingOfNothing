using KingOfNothing.Characters;
using KingOfNothing.Goblins;
using KingOfNothing.Visuals;
using KingOfNothing.World.Features;
using UnityEngine;

namespace KingOfNothing.Lore
{
    /// <summary>
    /// What reading a scroll does (Parşömenler 3.4 and the list of 4.x). The first reading in the world gives the
    /// knowledge (Gifts, the map, Gruk) to the whole village and mood to the reader. Every reader keeps the scroll on
    /// a page of his own book; an Ancient Inscription teaches every one of its readers (+0.15 XP multiplier in its
    /// stat for good) and the First Silence marks every reader (XP multiplier on every improvable stat, mood cap -20).
    /// The scroll goes to the Archive and leaves the inventory, except those two, which can be passed on and read again.
    /// </summary>
    public static class ScrollEffects
    {
        /// <summary>Mood of the letters and stories (light +-2, heavy +-5), by scroll number.</summary>
        static float MoodOf(int n)
        {
            switch (n)
            {
                case 2: case 20: return 2f;
                case 3: case 4: case 6: case 7: return -5f;
                case 5: case 8: case 21: case 22: case 65: return -2f;
                case 41: return -3f;
                default: return 0f;
            }
        }

        public static void Apply(int number, Villager reader)
        {
            bool first = !Archive.HasRead(number);
            Archive.MarkRead(number);
            ApplyToReader(number, reader);
            // the Start Letter is read to the whole first party
            if (reader == null && number == 1)
                foreach (var v in Villager.All)
                    if (v != null && !v.IsDead) ApplyToReader(1, v);
            if (!first) return;
            float mood = MoodOf(number);
            if (reader != null && mood != 0f) reader.AddMood(mood * (mood > 0f ? reader.PositiveMultiplier : reader.NegativeMultiplier));
            GoblinKnowledge.ReadScroll(number);
            switch (number)
            {
                case 12:
                    Archive.Meet("Son Yargı");
                    var lj = LastJudgement.Instance;
                    if (lj != null) Archive.Mark("Zincirli Kafile", lj.transform.position);
                    break;
                case 13:
                    GoblinKnowledge.Learn(Gift.OldBlood);
                    GoblinKnowledge.Learn(Gift.SedimentOfAges);
                    Archive.LearnFact("Dört muhafız düşerse zincirler kopar ve Son Yargı uyanır.");
                    break;
                case 14: Reveal(FeatureKeys.SilverWillow, "Gümüş Söğütlü Pınar"); break;
                case 15:
                    Reveal(FeatureKeys.RedLake, "Kızıl Göl");
                    GoblinKnowledge.Learn(Gift.BottomlessWomb);
                    Archive.Meet("Kızıl Gölün Anası");
                    Archive.LearnFact("Ana'nın Çocukları: kızıl tenli, altısı bir araya gelince yürüyen goblinler.");
                    break;
                case 17: Reveal(FeatureKeys.PurplePlain, "Mor Taçlı Ova"); break;
                case 18: Reveal(FeatureKeys.SealedJars, "Mühürlü Küpler Vadisi"); break;
                case 19: Reveal(FeatureKeys.HillOfTheLiving, "Yaşayanların Tepesi"); break;
                case 21:
                    if (reader != null) reader.Memory.yetiRead = true;
                    break;
                case 23:
                    if (reader != null) reader.Memory.fluteImmune = true;
                    GoblinKnowledge.Learn(Gift.FlutesLullaby);
                    foreach (var place in WorldFeatures.FindAll(FeatureKeys.ForestPiper)) Archive.Mark("Kavalcının Ormanı", place.Center);
                    break;
                case 24:
                    Archive.Meet("Yük Hayvanı");
                    if (reader != null) reader.Memory.bargainBonus = 1;
                    break;
                case 41:
                    Archive.Meet("Tanrının Merhameti");
                    Archive.Meet("Sessizlik");
                    break;
            }
            if (reader != null)
            {
                reader.Say(Dice01() ? PH.SymBook : PH.SymBulb, 0.6f);
                if (number != 1) reader.AddJournal(JournalLines.ScrollRead);
            }
        }

        static bool Dice01() => Random.value < 0.5f;

        /// <summary>What reading does to every reader (not only the first one).</summary>
        static void ApplyToReader(int number, Villager reader)
        {
            if (reader == null) return;
            var m = reader.Memory;
            if (!m.readScrolls.Contains(number)) m.readScrolls.Add(number);
            var stat = ScrollDatabase.InscriptionStat(number);
            if (stat.HasValue && !m.inscriptionStats.Contains((int)stat.Value))
            {
                m.inscriptionStats.Add((int)stat.Value);
                reader.Say(PH.SymBulb, 0.8f);
            }
            if (number == ScrollDatabase.FirstSilence && !m.firstSilence)
            {
                m.firstSilence = true;
                reader.Mood.capDelta -= StatSettings.Current.firstSilenceMoodCap;
                reader.ClampMoodToCap();
                ScreenShake.Shake(0.05f, 0.5f);
            }
        }

        /// <summary>A Traveller's Note: the fog lifts 15 cells around the place and it is marked on the map.</summary>
        static void Reveal(string key, string name)
        {
            var place = WorldFeatures.Find(key);
            if (place == null) return;
            FogOfWar.Reveal(place.Center, 15f);
            Archive.Mark(name, place.Center);
        }

        /// <summary>
        /// The villager reads the scroll in his hand: the effects, then the paper goes to the Archive (an Ancient
        /// Inscription stays with him as a small paper that teaches while carried).
        /// </summary>
        public static void FinishReading(Villager reader, InventoryItem item)
        {
            if (item == null) return;
            Apply(item.scroll, reader);
            if (reader == null) return;
            if (ScrollDatabase.IsInscription(item.scroll)) item.id = ItemIds.Inscription;
            else if (!ScrollDatabase.StaysAfterReading(item.scroll)) reader.RemoveItem(item);
        }
    }
}
