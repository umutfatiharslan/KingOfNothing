using System.Collections.Generic;

namespace KingOfNothing.Characters
{
    /// <summary>A milestone ability of a stat (opens at 5 / 10 / 15 / 20 and stays).</summary>
    public sealed class Milestone
    {
        public StatType Stat;
        public int Level;
        public string Name;
        public string Description;
        /// <summary>The villager's own sentence in the journal when it opens (no numbers).</summary>
        public string Journal;
    }

    /// <summary>The milestones of the stat table (Stat Tablosu bölüm 5), in Turkish.</summary>
    public static class Milestones
    {
        static readonly Dictionary<(StatType, int), Milestone> table = new Dictionary<(StatType, int), Milestone>();

        static void Add(StatType stat, int level, string name, string description, string journal)
        {
            table[(stat, level)] = new Milestone { Stat = stat, Level = level, Name = name, Description = description, Journal = journal };
        }

        static Milestones()
        {
            Add(StatType.Building, 5, "Sağlam Temel", "Bitirdiği binanın canı stat başına %2 artar (şantiyedeki en iyi inşaatçı sayılır).", "Temeli sağlam atınca bina da ayakta kalıyor.");
            Add(StatType.Building, 10, "Usta Eli", "İnşa vuruşları 1,5 kat hızlı; vuruşlar %20 kritik olabilir, kritik çift sayılır.", "Çekiç artık elimin bir parçası gibi.");
            Add(StatType.Building, 15, "Ustabaşı", "Kritik %35; aynı şantiyedekiler %25 hızlı; enkaz tamiri canın %10'unu kaldırır.", "Yanımda çalışanlar da benim gibi çabuk çalışıyor.");
            Add(StatType.Building, 20, "Savaş Çekici", "Asker olmadan saldırabilir; çekiç canlıları sersemletir, yapılara iki kat vurur; Yıkım Emri'nde kurtarma %70.", "Çekicimle duvar da örerim, kafa da kırarım.");

            Add(StatType.Woodcutting, 5, "Odun Yığını", "%30 ihtimalle +1 odun; taşıma yükü +5.", "Devrilen ağaçtan artık daha çok odun çıkarıyorum.");
            Add(StatType.Woodcutting, 10, "Filizlendirme", "Kestiği kütük %40 ihtimalle filizlenir, iki günde ağaca döner.", "Kestiğim yerden yeni bir filiz yükseliyor.");
            Add(StatType.Woodcutting, 15, "Devrilen Dev", "Filizlenme %60; devrilen ağaç iki hücre içindeki ağaçlara çarpar.", "Bir ağaç devrildi, ardından komşuları da.");
            Add(StatType.Woodcutting, 20, "Orman Koruyucusu", "Filizlenme %80, filizler iki kat hızlı, ilk kesim bereketli; baltayla savaşır, vurduğu kanar.", "Orman bana kendi koruyucusu gibi bakıyor.");

            Add(StatType.Mining, 5, "Damar Gözü", "Enkazı hurdaya çevirebilir; taşta damar bulur; madenin derinlerine iner.", "Taşın içindeki damarı artık gözümle görüyorum.");
            Add(StatType.Mining, 10, "Maden Şefi", "İçerideyken maden bir kişi fazla alır, diğer madenciler %15 hızlı; gizli bölme iki kat.", "Madende herkes benim kazmamı dinliyor.");
            Add(StatType.Mining, 15, "Rezerv Koruyucu", "Çıkardığı altının %25'i rezervden düşmez; taş yükü +5; çökme hasarı yarıya.", "Dağı yormadan, sabırla kazıyorum.");
            Add(StatType.Mining, 20, "Kazma Darbesi", "Kazmayla savaşır; her vuruş hedefin Savunmasını bir düşürür (en fazla on, bir saat).", "Kazmam zırhı da taş gibi deliyor.");

            Add(StatType.Farming, 5, "Hasat Takvimi", "Tarlanın olgunluğunu bilir, kendiliğinden hasada gider; %10 tohum geri kazanır.", "Toprağın ne zaman hazır olduğunu biliyorum.");
            Add(StatType.Farming, 10, "Toprak Besleyici", "Hasat ettiği tarla sonra %25 hızlı büyür; yalnızca ekerken sular; Gece Kandili özünü toplayabilir.", "Toprağı besleyen el, ondan daha çok alıyor.");
            Add(StatType.Farming, 15, "Bol Başak", "%20 iki kat ürün; yağmur onu yavaşlatmaz; tarlaları Kış'ta da yarım hızla büyür.", "Başaklar bu yıl ağır, yağmur bile durduramadı.");
            Add(StatType.Farming, 20, "Toprak Ana", "Günde bir alanı kalıcı verimli yapar, bir alanı anında olgunlaştırır; orakla savaşır.", "Toprak artık bana ana gibi davranıyor.");

            Add(StatType.Hunting, 5, "Meraklı Av", "Kaçan hayvan üç saniye sonra durup dönüp bakar.", "Kaçan av bile dönüp bana bakıyor.");
            Add(StatType.Hunting, 10, "Çoban", "Koyunları seçilen noktaya güder (en fazla altı).", "Koyunlar sesimi tanıyor, peşimden geliyor.");
            Add(StatType.Hunting, 15, "Av Partisi", "Yakındaki avcı ve askerler gösterdiği hayvana %50 sert vurur.", "Ben işaret ediyorum, diğerleri vuruyor.");
            Add(StatType.Hunting, 20, "Bıçak Ustası", "Bıçakla savaşır; her saldırıda iki hızlı darbe.", "Bıçağım bir nefeste iki kez iniyor.");

            Add(StatType.Fishing, 5, "Sabırlı Olta", "Balık tutarken ruh hali düşmez, saatte biraz artar.", "Su kenarında zaman bana iyi geliyor.");
            Add(StatType.Fishing, 10, "Köprü Balıkçısı", "Köprüden balık tutar; kıyıdan uzaklaştıkça şans artar; bazen kemik ya da kafatası çıkar.", "Köprünün ortası en iyi yer, şimdi anladım.");
            Add(StatType.Fishing, 15, "Kıymetli Av", "%10 balık yerine eşya: altın, odun ya da taş; bunların onda biri parşömen.", "Suyun dibinden balıktan başka şeyler de çıkıyor.");
            Add(StatType.Fishing, 20, "Ağ ve Kanca", "Köprü kenarına ağ kurar; tuttuğu balık pişmiş gelir; oltayla savaşır, hedefi çeker.", "Ağım ben uyurken bile çalışıyor.");

            Add(StatType.Baking, 5, "Ateş Bekçisi", "Fırın döngüsü üç yerine iki odun; yaktığı ocak gecelik yakacağın yarısıyla yanar.", "Ateşi az odunla uzun yakmayı öğrendim.");
            Add(StatType.Baking, 10, "Kusursuz Döküm", "Altın eritirken %20 fazladan para; yemekleri bir gün uzun dayanır, %10 çok doyurur.", "Eritilen altından fazladan bir para çıktı.");
            Add(StatType.Baking, 15, "Ziyafet Sofrası", "Yemekleri iki gün uzun dayanır, %20 çok doyurur; yiyenin ruh hali yükselir.", "Sofram herkesin içini ısıtıyor.");
            Add(StatType.Baking, 20, "Ocak Ustası", "Günde üç özel et pişirir; yiyen iki gün üç alanda çok hızlı öğrenir.", "Ocağımdan çıkan et, insana akıl veriyor.");

            Add(StatType.Efficiency, 5, "Dolu Kucak", "Taşıma yükü +5 (on beş).", "Kucağıma eskisinden çok daha fazlası sığıyor.");
            Add(StatType.Efficiency, 10, "Hesaplı Usta", "Taşıma yükü +10 (yirmi); tedarik ettiği şablonlar %10 az malzeme ister; iki malzemeyi birlikte taşır.", "Her taşı yerli yerinde, hesaplı taşıyorum.");
            Add(StatType.Efficiency, 15, "Akan Yük", "Taşıma yükü +15 (yirmi beş); yük onu yavaşlatmaz; Yıkım Emri'nde %70; taşıdığı yiyecek bozulmaz.", "Yük omzumda değil, akıp gidiyor.");
            Add(StatType.Efficiency, 20, "Ustanın Sırrı", "Taşıma yükü +20 (otuz); her beşinci binada en pahalı kalem bedava.", "Bazı binalar sanki kendiliğinden yükseliyor.");

            Add(StatType.Archery, 5, "Çift Ok", "%25 ihtimalle iki ok atar.", "Yayımdan bazen iki ok birden çıkıyor.");
            Add(StatType.Archery, 10, "Rüzgar Okuyucu", "Kendi kararıyla attığı oklar dosta değmez; kulede menzil +2.", "Rüzgârı okuyorum, ok nereye düşecek biliyorum.");
            Add(StatType.Archery, 15, "Alevli Oklar", "Her ok hedefi tutuşturur.", "Oklarımın ucunda artık ateş var.");
            Add(StatType.Archery, 20, "Ok Yağmuru", "Yirmi saniyede bir 3x3 alana dokuz ok yağdırır.", "Gökyüzünü oklarımla doldurabiliyorum.");

            Add(StatType.Sword, 5, "Kalkan Duruşu", "%20 blok; bloktan sonraki ilk vuruş %30 sert.", "Darbeyi karşılamayı, sonra karşılık vermeyi öğrendim.");
            Add(StatType.Sword, 10, "Kombo", "Aynı hedefe her vuruş %10 güçlenir (en fazla %30).", "Kılıcım durmadıkça daha da keskinleşiyor.");
            Add(StatType.Sword, 15, "Yarma ve Hamle", "Yanındaki ikinci düşmana %50; on beş saniyede bir üç hücre ileri atılır.", "Bir hamlede iki düşmanı biçtim.");
            Add(StatType.Sword, 20, "Son Söz", "Can azaldığında daha tehlikeli; günde bir kez ölümü reddeder.", "Köşeye sıkıştığımda kılıcım son sözü söylüyor.");

            Add(StatType.Spear, 5, "Mesafe Koruyucu", "Yaklaşan düşmana ilk vuruş %25 sert.", "Yaklaşan ilk düşman mızrağımla karşılaşıyor.");
            Add(StatType.Spear, 10, "Mızrak Duvarı", "Dururken 2x2 alandaki dostlara Savunma +1.", "Yanımda duranlar kendini güvende hissediyor.");
            Add(StatType.Spear, 15, "Saplama ve Kalkan Halkası", "Vuruş iki hücre deler; 2x2 alandaki dostlara Can +1.", "Mızrağım bir çizgide iki düşmanı buluyor.");
            Add(StatType.Spear, 20, "Girdap", "On iki saniyede bir çevresindeki bütün düşmanlara çarpar.", "Mızrağımı savurduğumda etrafım boşalıyor.");

            Add(StatType.Defense, 5, "Kalın Deri", "Her savaşın ilk darbesi %30 hafif.", "İlk darbe artık o kadar acıtmıyor.");
            Add(StatType.Defense, 10, "Siper", "İki hücre içindeki dostlar %10 az hasar alır.", "Arkamda duranları koruyabiliyorum.");
            Add(StatType.Defense, 15, "Geri Tepme", "%20 ihtimalle saldıranı geri iter; ilk darbe %50 hafif.", "Saldıranı geri itmeyi öğrendim.");
            Add(StatType.Defense, 20, "Sarsılmaz", "Hiçbir durum etkisi işlemez.", "Hiçbir şey beni yerimden oynatamıyor.");

            Add(StatType.WalkSpeed, 5, "Çevik", "Yeni komutun ilk iki saniyesinde %50 hızlı.", "Emir gelince ayaklarım benden önce davranıyor.");
            Add(StatType.WalkSpeed, 10, "Ulak", "Can %30 altındayken %40 hızlı.", "Yaralıyken kaçmayı iyi biliyorum.");
            Add(StatType.WalkSpeed, 15, "Yüzücü", "Suda yüzebilir; darbeden %10 kaçar.", "Su artık bana yol veriyor.");
            Add(StatType.WalkSpeed, 20, "Öncü", "Onunla komut alan grup birlikte yürür, birlikte varır.", "Arkamdakiler adımlarımı izliyor.");

            Add(StatType.Healing, 5, "Dua", "On saniyelik duayla tek köylüyü iyileştirir; dua edilenin yüreği ferahlar.", "Dua ederken yaralar da kapanıyor.");
            Add(StatType.Healing, 10, "Feda", "İyileştirme alan etkili olur; rahip kendi canından verir, kendini iyileştiremez.", "Onları iyileştirmek için kendimden veriyorum.");
            Add(StatType.Healing, 15, "Arınma", "İyileştirdiğinin bütün durum etkilerini siler; yakındakiler kurtarmalarda avantajlı.", "Dokunduğum yaradan kötülük de akıp gidiyor.");
            Add(StatType.Healing, 20, "Mucize", "Kilisede, haftada bir, son üç günde ölmüş bir köylüyü geri çağırır.", "Ölüm bile bazen duamı duyuyor.");

            Add(StatType.MusicMastery, 5, "Yatıştırıcı Ezgi", "Ezgi yarıçapı yedi; dinleyenlerin ruh hali daha az düşer; alan hızı +%5.", "Ezgim artık daha uzağa ulaşıyor.");
            Add(StatType.MusicMastery, 10, "Ninni", "Otuz saniyede bir yakındaki düşmanları altı saniye uyutur.", "Düşmanlar bile ninnimi dinleyip uyuyor.");
            Add(StatType.MusicMastery, 15, "Savaş Marşı", "Altı hücrede saldırı hızı +%15, hasar +%10.", "Marşım çalınca kollar daha hızlı iniyor.");
            Add(StatType.MusicMastery, 20, "Sonsuz Ezgi", "Nefes yirmi dört saat; günde bir kez yedi hücredeki herkese şifa.", "Artık susmak zorunda değilim. Bazen susmayı özlüyorum.");

            Add(StatType.Health, 5, "İkinci Nefes", "Günde bir kez can %30 altına inince beş saniyede canın %10'u döner.", "Düşecek gibiyken bedenim kendini topladı.");
            Add(StatType.Health, 10, "Dinç Uyanış", "Her sabah +10 can.", "Her sabah biraz daha iyi uyanıyorum.");
            Add(StatType.Health, 15, "Demir Beden", "Savaşın ilk hasarında kalkan; kanama ve yanma %25 az acıtır.", "Bedenim ilk darbede kalkana dönüşüyor.");
            Add(StatType.Health, 20, "Ölümsüz İrade", "Yedi günde bir ölümcül darbede ayakta kalır.", "Ölüm beni çağırdı, dönüp bakmadım.");

            Add(StatType.Hunger, 5, "Gece Tokluğu", "Uyurken tokluk yarı hızla azalır.", "Gece uyurken karnım pek acıkmıyor.");
            Add(StatType.Hunger, 10, "Demir Mide", "Çiğ et ve balık pişmişin %60'ı kadar doyurur; çürümüşü de yiyebilir.", "Midem artık her şeyi kaldırıyor.");
            Add(StatType.Hunger, 15, "Aç Kurt", "Tokluk %25 altında iş ve saldırı +%15; açlık hasarı yarıya.", "Açlık beni zayıflatmıyor, keskinleştiriyor.");
            Add(StatType.Hunger, 20, "Dolu Mide", "Tokken her öğün o gün için Savunma +1 (en fazla +3).", "Tok karnım bedenimi sağlamlaştırıyor.");
        }

        public static Milestone At(StatType stat, int level) => table.TryGetValue((stat, level), out var m) ? m : null;

        public static IEnumerable<Milestone> Of(StatType stat)
        {
            for (int level = StatBlock.MilestoneInterval; level <= StatBlock.MaxLevel; level += StatBlock.MilestoneInterval)
            {
                var m = At(stat, level);
                if (m != null) yield return m;
            }
        }
    }
}
