using System;
using System.Collections.Generic;
using KingOfNothing.Core;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>The Gifts of the Gods (numbers are saved: never change them).</summary>
    public enum Gift
    {
        None = 0,
        NightmareParalysis = 1,
        BreedingNightmare = 2,
        UnitedHeart = 3,
        RulersMight = 4,
        EchoOfOneSoul = 5,
        GloryOfDeath = 6,
        LastStruggle = 7,
        TongueOfMourning = 8,
        AshShackle = 9,
        BloodyObsession = 10,
        FourthSeal = 11,
        CrimsonFrenzy = 12,
        MightOfTheWound = 13,
        CurseOfHunger = 14,
        NumbShell = 15,
        ArmorOfAgony = 16,
        LawOfMight = 17,
        WrathOfLoneliness = 18,
        FrenzyOfTheCrowd = 19,
        FleshCleaver = 20,
        LastGift = 21,
        FleshSplinter = 22,
        CallScream = 23,
        SedimentOfAges = 24,
        BlessingOfTheDie = 25,
        LegacyOfTheDead = 26,
        BloodFortress = 27,
        HeavyTime = 28,
        ExecutionersGrace = 29,
        SmokeCover = 30,
        SeeingShield = 31,
        DawnsMight = 32,
        // Ancient Gifts of the special beings
        BottomlessWomb = 40,
        OldBlood = 41,
        FlutesLullaby = 42,
        OwnerOfAllLives = 43,
    }

    public enum GiftKind
    {
        Passive,
        Active,
        OneShot,
        AtBirth,
        OverTime,
        Ancient,
    }

    /// <summary>The description of one Gift: Turkish name, its scroll, who may carry it and the card text.</summary>
    public sealed class GiftInfo
    {
        public Gift Gift;
        public string Name;
        public int Scroll;
        public GiftKind Kind;
        public bool Sheep;
        public bool NotTnt;
        public string Card;
    }

    public static class Gifts
    {
        static readonly Dictionary<Gift, GiftInfo> table = new Dictionary<Gift, GiftInfo>();

        static void A(Gift g, string name, int scroll, GiftKind kind, string card, bool sheep = false, bool notTnt = false) =>
            table[g] = new GiftInfo { Gift = g, Name = name, Scroll = scroll, Kind = kind, Card = card, Sheep = sheep, NotTnt = notTnt };

        static Gifts()
        {
            A(Gift.NightmareParalysis, "Kâbus Felci", 42, GiftKind.Active, "Yakınındaki herkes bir süre kıpırdayamaz; kendisi hariç.", true);
            A(Gift.BreedingNightmare, "Üreyen Kâbus", 43, GiftKind.OneShot, "Öldüğünde ikiye bölünür; her parça biraz daha küçüktür.", false, true);
            A(Gift.UnitedHeart, "Birleşik Yürek", 44, GiftKind.Passive, "Bir avuç kardeşle tek bir kalbi paylaşır; birine vurulan darbe hepsine dağılır.", true);
            A(Gift.RulersMight, "Hükümdarın Kudreti", 45, GiftKind.Passive, "Bağlı olduğu en güçlü kardeşin gücünü ödünç alır; o ölünce ödünç biter.");
            A(Gift.EchoOfOneSoul, "Tek Ruhun Yankısı", 46, GiftKind.Passive, "Ruhunu uzaktaki bir kardeşiyle paylaşır; o yaşadıkça bu ölmez.", false, true);
            A(Gift.GloryOfDeath, "Ölümün Görkemi", 47, GiftKind.OneShot, "Ölümü bir kez reddeder; ardından kısa bir süre durdurulamaz biçimde savaşır ve düşer.", true, true);
            A(Gift.LastStruggle, "Son Çırpınış", 48, GiftKind.Active, "Düşmek üzereyken aldığı yaraların yarısını bir anda kapatır.");
            A(Gift.TongueOfMourning, "Yasın Dili", 49, GiftKind.Active, "Ölümün eşiğinde öyle bir çığlık atar ki duyan donar; o da bu arada kaçar.", true);
            A(Gift.AshShackle, "Kül Prangası", 50, GiftKind.Passive, "Vurduğunu hem yakar hem yavaşlatır; yanan, daha da ağırlaşır.");
            A(Gift.BloodyObsession, "Kanlı Saplantı", 51, GiftKind.Passive, "Bir hedefe takılır; ona vurdukça daha sert vurur.");
            A(Gift.FourthSeal, "Dördüncü Mühür", 52, GiftKind.Passive, "Üç kez hafifçe dokunur; dördüncü vuruşu ağır bir mühürdür.", false, true);
            A(Gift.CrimsonFrenzy, "Kızıl Cinnet", 53, GiftKind.Active, "Yarı yarıya yaralanınca kısa bir cinnete girer: daha hızlı, daha sert.");
            A(Gift.MightOfTheWound, "Yaranın Kudreti", 54, GiftKind.Passive, "Yarası derinleştikçe daha sert vurur.");
            A(Gift.CurseOfHunger, "Açlığın Laneti", 55, GiftKind.Passive, "Vurduğu yaradan beslenir; verdiği acının yarısı ona can olur.", false, true);
            A(Gift.NumbShell, "Hissiz Kabuk", 56, GiftKind.Passive, "Eti taş gibidir: ilk darbeler ona işlemez, ama ağır yürür.", true);
            A(Gift.ArmorOfAgony, "Izdırabın Zırhı", 57, GiftKind.Passive, "Canı azaldıkça eti sertleşir; son nefesine yaklaştıkça zor ölür.");
            A(Gift.LawOfMight, "Kudretin Yasası", 58, GiftKind.Passive, "Kendinden zayıf olana daha sert vurur; kendinden güçlü olanın karşısında kolay kırılır.");
            A(Gift.WrathOfLoneliness, "Yalnızlığın Gazabı", 59, GiftKind.Passive, "Teke tek kaldığında, ister kendisi yalnız olsun ister rakibi, öfkesi katlanır.");
            A(Gift.FrenzyOfTheCrowd, "Kalabalığın Cinneti", 60, GiftKind.Passive, "Kalabalığın içinde güçlenir; yanında ne kadar çok kardeş varsa o kadar sert vurur.", true);
            A(Gift.FleshCleaver, "Et Yaran", 61, GiftKind.Passive, "Vurduğunun zırhını yarar; her darbe bir sonrakini daha derine sokar.");
            A(Gift.LastGift, "Son Hediye", 62, GiftKind.OneShot, "Öldükten kısa bir süre sonra patlar.", true);
            A(Gift.FleshSplinter, "Et Kıymığı", 63, GiftKind.Passive, "Eti kıymık doludur: ona vurulan darbe yakınındaki herkese, en çok da vurana saplanır.", true);
            A(Gift.CallScream, "Çağrı Çığlığı", 64, GiftKind.Active, "Yaralanınca yardım için çığlık atar; çığlığa yavrular koşar.");
            A(Gift.SedimentOfAges, "Çağların Tortusu", 65, GiftKind.OverTime, "Yaşadığı her gün biraz daha büyür; zaman ona ağırlık olarak birikir.", true);
            A(Gift.BlessingOfTheDie, "Zarın Kutsaması", 66, GiftKind.Active, "Savaşın başında zar atar ve birkaç kardeşini birkaç kat güçlendirir.");
            A(Gift.LegacyOfTheDead, "Ölülerin Mirası", 67, GiftKind.Passive, "Yanında ölen her kardeşin gücünü kendine alır.");
            A(Gift.BloodFortress, "Kan Kalesi", 68, GiftKind.AtBirth, "Neredeyse hiç acıtmaz ama yıkılması çok uzun sürer.", false, true);
            A(Gift.HeavyTime, "Ağır Zaman", 69, GiftKind.Passive, "Vurduğunun zamanını ağırlaştırır; hedef bir anlığına ağır çekimde kalır.");
            A(Gift.ExecutionersGrace, "Celladın Lütfu", 70, GiftKind.OneShot, "Ölmek üzereyken tek bir darbeyle vurduğunun canını bir nefese indirir.");
            A(Gift.SmokeCover, "Duman Örtüsü", 71, GiftKind.Active, "Yaralanınca bir duman bulutu çıkarır ve gözden kaybolur.");
            A(Gift.SeeingShield, "Gören Kalkan", 72, GiftKind.Passive, "Gördüğü her yakın darbeyi savuşturur; ancak uzaktan vurulabilir.");
            A(Gift.DawnsMight, "Şafağın Kudreti", 73, GiftKind.Passive, "Gün ışığında kat kat güçlenir; gece sıradan bir goblindir.", true);
            A(Gift.BottomlessWomb, "Dipsiz Rahim", 15, GiftKind.Ancient, "Yediği her ruhla büyür ve doğurur. Doyduktan sonra bile yemeyi bırakmaz; yalnızca artık bazılarını yarım bırakır.");
            A(Gift.OldBlood, "Eski Kan", 13, GiftKind.Ancient, "Kanı kadimdir: yaşlanmaz, yarası kapanır, zaman ona yalnızca güç ekler.");
            A(Gift.FlutesLullaby, "Kavalın Ninnisi", 23, GiftKind.Ancient, "Kavalının sesini duyan zayıf ruhlar olduğu yerde donar ve bir daha uyanmaz; dokunulana kadar.");
            A(Gift.OwnerOfAllLives, "Tüm Yaşamların Sahibi", 0, GiftKind.Ancient, "Ölen her canlıdan bir parça taşır.");
        }

        public static GiftInfo Info(Gift g) => table.TryGetValue(g, out var i) ? i : null;
        public static string Name(Gift g) => Info(g)?.Name ?? "";
        public static IEnumerable<GiftInfo> All => table.Values;

        /// <summary>The 32 Gifts of the pool (no ancient ones).</summary>
        public static IEnumerable<Gift> Pool
        {
            get
            {
                for (int i = 1; i <= 32; i++) yield return (Gift)i;
            }
        }

        public static bool AllowedFor(Gift g, GoblinType type, bool sheep)
        {
            var info = Info(g);
            if (info == null || info.Kind == GiftKind.Ancient) return false;
            if (sheep) return info.Sheep;
            if (type == GoblinType.TNT && info.NotTnt) return false;
            return true;
        }

        /// <summary>Which Gift a scroll number teaches (No.42-73), or None.</summary>
        public static Gift ByScroll(int scroll)
        {
            foreach (var i in table.Values) if (i.Scroll == scroll && i.Kind != GiftKind.Ancient) return i.Gift;
            foreach (var i in table.Values) if (i.Scroll == scroll) return i.Gift;
            return Gift.None;
        }
    }

    /// <summary>
    /// Values a Gift carrier keeps (rolled at birth or counting during its life): the obsession die, the seal dice,
    /// the once-a-day rights, the bonds with its brothers...
    /// </summary>
    [Serializable]
    public class GiftState
    {
        public int obsessionDie;
        public int obsessionStacks;
        [NonSerialized] public object obsessionTarget;
        public int sealDice;
        public int sealCount;
        public float fortressCut;
        public int babies;
        public bool executionerUsed;
        public bool executionerArmed;
        public int lastStruggleDay = -1, tongueDay = -1, frenzyDay = -1, callDay = -1, smokeDay = -1, paralysisDay = -1, blessingDay = -1;
        public float frenzyUntil, gloryUntil, smokeUntil, blessingUntil, paralysisAt = -1f;
        public float blessingMult = 1f;
        public int numbHits;
        public float fightDamage;
        public int splitStage;
        public bool gloryUsed;
        public float legacyHealth, legacyDamage;
        public List<string> heartBond = new List<string>();
        public List<string> rulerBond = new List<string>();
        public string echoPartner;
        public int echoRole;
        public float lastGiftAt = -1f;
    }

    /// <summary>
    /// The Gift roll at a goblin's birth (Gifts of the Gods 3.3): d10: 1-6 none, 7-9 one, 10 two, each from the 32
    /// (TNT goblins never get the six that do not fit them, no Gift twice). Mother's Children 40/40/20, chiefs carry
    /// Legacy of the Dead plus one or two more. Sheep: 5% one of the sheep Gifts.
    /// </summary>
    public static class GiftRoller
    {
        public static List<Gift> Roll(GoblinType type, bool motherChild)
        {
            var list = new List<Gift>();
            var block = GoblinSettings.Current.Stats(type);
            if (!block.canCarryGifts) return list;
            int count;
            if (type == GoblinType.CampChief)
            {
                list.Add(Gift.LegacyOfTheDead);
                count = Dice.Chance(0.25f) ? 2 : 1;
            }
            else if (type == GoblinType.GreatChief)
            {
                list.Add(Gift.LegacyOfTheDead);
                count = 2;
            }
            else if (motherChild)
            {
                int d = Dice.Range(1, 10);
                count = d <= 4 ? 0 : d <= 8 ? 1 : 2;
            }
            else
            {
                int d = Dice.Range(1, 10);
                count = d <= 6 ? 0 : d <= 9 ? 1 : 2;
            }
            int guard = 0;
            int target = list.Count + count;
            while (list.Count < target && guard++ < 200)
            {
                var g = (Gift)Dice.Range(1, 32);
                if (list.Contains(g) || !Gifts.AllowedFor(g, type, false)) continue;
                list.Add(g);
            }
            return list;
        }

        public static void RollForSheep(KingOfNothing.Animals.Sheep sheep)
        {
            if (sheep == null || !Dice.Chance(0.05f)) return;
            var allowed = new List<Gift>();
            foreach (var g in Gifts.Pool) if (Gifts.AllowedFor(g, GoblinType.Normal, true)) allowed.Add(g);
            if (allowed.Count == 0) return;
            sheep.Gifts.Add((int)Dice.Pick(allowed));
            SheepGifts.OnBirth(sheep);
        }

        public static string SaveGifts(List<int> gifts) => gifts == null ? "" : string.Join(",", gifts);

        public static List<int> LoadGifts(string text)
        {
            var list = new List<int>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (var p in text.Split(',')) if (int.TryParse(p, out int v)) list.Add(v);
            return list;
        }
    }
}
