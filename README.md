# King of Nothing (BitirmeProjesi)

Tiny Swords asset'leriyle yapılan 2D krallık kurma + hafif RTS oyunu (bitirme projesi). Kurallar 14 tasarım belgesinde:
Çekirdek Kurallar, Zaman, Köylüler, Stat Tablosu, Hayvanlar ve Bitkiler, Harita ve Dünya, Goblinler, Gifts of the Gods,
Parşömenler, Tüccarlar ve Ekonomi, Özel Karakterler, Authority, Asset Listesi, Evren Bilgisi. Oyundaki bütün yazılar
Türkçe; kod ve yorumlar İngilizce.

## kon30 güncellemesinden sonra

Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 30). Çalışmadıysa bir kez **King of Nothing → Setup → Create
Default Map Assets**.

### kon30'da değişenler (25.12.2026 listesi)
- **Binada çalışan köylü** artık çizilen duvarın yanında durur, yüzünü binaya döner ve çekici duvara değer. Duvarın yeri
  her binanın resminden ölçülür (`BuildingDefinition → Walls → Wall Span`, inşaat ve yıkık resimleri dahil); köylüyle
  duvar arası `Interaction Settings → Work Wall Distance`. Binanın önü yalnızca iki yanı da doluysa kullanılır.
- **Fırın** zemine oturur (resmi yarım hücre aşağıda duruyordu) ve çizildiği kadar yer kaplar; dumanı bacasının ağzından
  çıkar (`Furnace → Smoke Offset`).
- **Lakaplar** karakterin üstünde görünmez, yalnız adı yazar; kitapta ve listelerde addan önce yazar.
- **Sağ tık menüsü** eşya, bitki, bina, goblin evi ve kulesi toplanınca, taşınınca, yok edilince ya da şekil değiştirince
  kendiliğinden kapanır (`WorldObject.LookState`). Karakterlerin ve hayvanların menüsü açık kalır.
- **Konuşma balonları** konuşanın sağ üstünde açılır, ucu başını gösterir (`Visuals/SpeechBubbles.cs → TipFor`).

## kon29 güncellemesinden sonra

Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 29). Çalışmadıysa bir kez **King of Nothing → Setup → Create
Default Map Assets**.

### kon29'da değişenler
- **Goblin ölümü**: goblinlerin %60'ı kafatası bırakır (önceden %10). Kafatası düşen goblinde `Dead.png` oynar ve kafatası
  düştüğü yerde kalır; düşmeyen goblin toz bulutuyla kaybolur. İhtimal `Goblin Settings → Stats → Skull Chance`: Yumruklu,
  Meşaleli, Dinamit Atan ve TNT 0.6; Oba Başı ve Büyük Şef 1; Yavru, Yarı Dönüşmüş ve özel düşmanlar 0. Küçük kemiğin
  ihtimali değişmedi. Kod: `Characters/Remains.cs` (köylülerle ortak), `Goblins/Goblin.cs`.
- **Gölgeler**: köylünün eşya taşıma, yumruklu goblinin ve Ozan'ın resimlerinde gölge olması gerekenden açıktı; özgün
  çizimdeki koyuluğuna getirildi (18 resim, başka hiçbir piksel değişmedi).

## kon28 güncellemesinden sonra

Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 28). Çalışmadıysa bir kez **King of Nothing → Setup → Create
Default Map Assets**. Projede duran ama bağlı olmayan resimleri bağlar; elle değiştirdiğiniz değerlere dokunmaz.

### kon28'de değişenler ("Elde olup bağlanmayanlar" listesi)
- **Çapa**: `Idle_Hoe`, `Run_Hoe`, `Interact_hoe` oyunun ölçüsüne getirildi ve beş krallık rengine boyandı
  (`Game Assets/Units/Pawn Hoe`). Tarla sürerken kazma yerine çapa kullanılır (`PawnAnimations_* → Tools → Hoe`).
  Hasat eskisi gibi bıçakla. Tarla artık yere yatık çizilir: üstünde çalışan köylü karenin altında kalmaz.
- **Pişmiş Et** `Steak_Cooked.png`, **Ocak Ustası Eti** `Golden_Steak.png` resmiyle (önceden boyanmış çiğ et): yerde, elde,
  envanterde, depoda ve üst çubukta.
- **Goblin yıkıntıları**: yıkılan goblin evinin ve gözcü kulesinin yerinde `Goblin_House_Destroyed` /
  `Wood_Tower_Destroyed` kalır (`Goblin Settings → House Ruin, Tower Ruin`). Üstünden yürünür, kayda yazılır, yerine bir şey
  kurulunca kalkar.
- **Fıçılı goblin**: `Barrel_Red.png` 5. satırıyla yürür, hedefe 2 hücre kala 6. satırıyla fitili yanar. Patlama zamanı ve
  hasarı değişmedi.
- **Ölüm**: köylü, asker, kiralık savaşçı, başıboş savaşçı, tüccar, köle ve yolcu ölünce `Dead.png` oynar
  (`Effect Library → Death`). Krallığın insanlarında kafatası düştüğü yerde kalır, ötekilerde yere gömülür. Goblinler ve
  koyunlar eskisi gibi.
- **Fare imleci** (`Interaction Settings → Mouse pointer`): `Cursor_01` ok, `Cursor_02` tıklanabilen bir şeyin üstünde el,
  `Cursor_03` bina ya da yük konamayan yerde yasak işareti, `Cursor_04` imlecin altındaki karakter, hayvan ya da binanın dört
  köşesi (`Interaction/CursorController.cs`).

## kon23 - kon27 güncellemesinden sonra

Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 27): başlangıç ekmeğini 120 yapar (Kale'nin deposunda bir
çeşidin yeri 100 yerine 150), yazıt bonusunu 0.15'e düzeltir, küçük çalıları Special Settings'e bağlar, goblin gözcü
kulesinin resmini dört karesine böler, oyunda olmayan Kemik Tozu ve Yün'ün dosyalarını siler. Elle değiştirdiğiniz başka değerlere dokunmaz.

### kon25 - kon27'de değişenler (testlerde bulunan hatalar)
- **Goblin gözcü kulesi** tek kule olarak çizilir (resmin dört karesi yan yana görünüyor, gözcüler iki kulenin arasında,
  havada duruyordu); bezleri dalgalanır, gözcüler güvertede yan yana durur (`Goblin Settings → Tower Perch Spread`).
- **Goblin evleri ve kuleleri** bataklığın suyuna kurulmaz; goblinler suda ya da bir nesnenin içinde doğmaz.
- **Kampın içi** kamp büyüdükçe de ağaç, çalı ve kayadan temizlenir.
- **Goblin sürüleri** krallığa gelir: önceden terk edilmiş yerleşkelerin harabelerini de krallığın binası sayıp dünyanın
  öbür ucundaki harabelerin çevresinde doğabiliyor, onlara saldırabiliyorlardı. Doğacak yer bulunamazsa ertesi gün denenir.
- **Köle isyanının yangını** yalnız krallığın binalarında çıkar.
- **Yaban yemişi**: yeni dünyanın yaşlı çalılarının bir kısmı ilk günden yemişlidir (önceden 36 saat hiç yemiş yoktu).
- **Kiralık savaşçıların** (paralı asker, başıboş savaşçı) vuruşu kritikte ve bonuslarla da 20'yi geçmez; önceden kritik
  vuruş bu sınırın iki katına çıkabiliyordu.
- **Kitap, dükkân ya da goblin kartı açıkken** pencerenin dışındaki nesneye tıklamak onu seçer (önceden hiçbir şey olmuyordu).
- **Dev Kemik Mezarlığı** her dünyada vardır (boş yer bulunamazsa sık bir yer onun için açılır).
- **Yeni oyun**, oynanamayan eski bir kayıttan (eski sürüm ya da herkesin öldüğü kayıt) sonra da önceki dünyanın
  harabelerini kaldırır. Daha önce böyle kalmış harabeler için **Haritayı orijinale döndür** gerekir.
- **Taşıyıcı**, okulun ya da kilisenin istediği malzemeyi en yakın depodan getirir (önceden listedeki ilk depodan).
- **Kapıya yürüme**: bir binaya çaprazdan yaklaşan köylü birkaç hücre ötede durup vazgeçebiliyordu (kon24'te gelen bir
  hata); artık önce kapının önündeki hücreye gider.
- **Haritanın bütün nesnelerini tarayan** işler (eski kaydın eksiklerini tamamlama, yeni dünya) kat kat hızlandı.
- **Kayıtlı oyun** açılınca kamera, Kale birkaç kare geç gelse de Kale'ye gider.
- **Karakter kaydı** (30 saniyede bir) oyunu ~140-190 ms durduruyordu; şimdi ~10 ms.

### kon23 / kon24'te değişenler (testlerde bulunan hatalar)
- **Meşaleli goblin** yanabilen hiçbir binayı tutuşturmadan yıkamaz (Kukla dahil): her vuruşta %15 ihtimal sürer; canı
  yarının altına indirecek vuruş kesin tutuşturur (`Goblin Settings → Torch Ignite Below`).
- **Başlangıç ekmeği** 30 yerine 120 (`Character Settings → Starting Bread`).
- **Kışla**: Kuşan emri içeri girince yarıda kalıyordu, köylü asker olamıyordu; düzeldi. Silah statı 0 olanın satırı kapalıdır.
- **Okul**: eğitim bedeli okulun kendi deposundan ödenir; eksikse **Depolardan iste** ile taşıyıcılar getirir.
- **Depodan alınan işler** (tohum ekme, nektar...): köylü binaya yandan ya da arkadan geldiyse artık kapısına dolaşır; önceden
  kapıya ulaşamadığı için iş sürekli yarım kalıyordu.
- **Otlar** ve küçük çalılar artık gerçekten yanar; bir ot bir seferde yanıp biter ama ateşi komşusuna geçirebilir.
- **Yerden kaldırılan yığın** (et, taş, ekmek...) da başın üstünde, iki el yukarıda taşınır; önceden gövdenin önünde duruyordu.
- **Göç** yalnız krallığın kendi evlerindeki boş yatakları sayar; önceden terk edilmiş yerleşkelerin evleri de sayılıyordu.
- **Uzak dur** emri alan asker goblinin üstüne geri dönmez; geri çekildiği yere kadar yürür.
- **Sisin altındaki** nesneler tıklanamaz ve kutuyla seçilemez.
- **Kukla** başında aynı anda en çok üç asker (`Stat Settings → Dummy Max Soldiers`): aynı karede iş alanlar da sayılır.
- **İşaretli yemiş çalısı** yemişi toplanınca işaretini korur; yemiş yeniden çıkınca yine toplanır.
- **Küçük çalılar** haritaya serpilir (yeni dünyada kurulurken, eski kayıtta bir kez).
- **Harita kaydı** arka planda yazılır: oyunun kendi kendine kaydettiği andaki kısa donma kalktı.
- **Sağ tık menüsü** ekranın sağ ve alt kenarından taşmaz; İnşa listesinde uzun bedel ikinci satıra iner.
- Kitapta **Ver**, yuvası dolu ama aynı eşyadan yer olan köylüye de verebilir.
- Hierarchy penceresinin arama kutusunda yazı kalırsa Unity (80 bin nesneyi süzdüğü için) Play'de saniyede birkaç kez
  ~50 ms takılır; bu oyundan değil pencereden gelir. Kutuyu temizlemek yeter.

### Otomatik oyun testleri (yalnız Unity Editor)
`Assets/Scripts/Testing` ve `Editor/TestRemote.cs`: test listesinin maddelerini Play modunda gerçekten oynatıp sonucu
proje kökündeki `TestRuns/results.txt` dosyasına yazar. Play'deyken **King of Nothing → Tests → Run All Scenarios**.
Testler dünyayı değiştirir ve yeni oyun kurar; sevdiğiniz bir kayıtla çalıştırmayın. Oyunun derlenmiş sürümüne girmez.

## kon22 güncellemesinden sonra

Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 22) ve Kukla'nın açıklamasını günceller.

- Köylü yemeği alırken güvenliğini yeniden kontrol eder: kendisini öldürecek çiğ / bozuk porsiyonu geri bırakır.
- Yeni köylüler yaşayan hiçbir köylünün taşımadığı bir ad alır (ad havuzu biterse "Tilda II" gibi).
- Kapısına ulaşılamayan bina (ör. suyun öbür yanındaki maden) bir süre atlanır; köylü başka işe geçer.
- Geliştirici **Yerleştir** listesi ayarlardaki bütün eşyaları içerir; **Ara** kutusu ve Türkçe alfabe sırası vardır.

## kon21 güncellemesinden sonra (bir kez yapılacaklar)

1. Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 21). Kaldırılan sistemlerin artık dosyalarını siler
   (`Assets/Data/Characters/Traits`, `TraitDefinition.cs`, `BookSkin.cs`, hava / ısı / ton / ayak izi betikleri,
   `World/Weather`, `World/Climate`) ve kaktüs, yemiş, meşale, dev kafatası gibi nesneleri geliştirici paletine ekler.
2. `EffectLibrary` artık kendi dosyasında (`Visuals/EffectLibrary.cs`); "No script asset for EffectLibrary" uyarısı gider.

### kon21'de düzelenler (ilk test turunun hataları)

- **Yeni oyun 1. günün 06:00'ında başlar** (önceki kaydın saatinden devam etmez).
- **Kale'de 30 Ekmek** ile başlanır; ilk köylüler açlıktan ölmez.
- **Terk edilmiş yerleşke** kendiliğinden ele geçmez: terk edilmiş bir yerleşkenin yıkık Kuklası artık kendiliğinden
  ayağa kalkmıyor (ele geçirmeye yol açan buydu).
- **Kukla (kon22)**: talim (askerlerin boş vakitte ya da "Burada çalış" ile vurması) ona hiç zarar vermez, vuruşta
  yalnız sallanır. Öbür binalar gibi **yanar** ve **Saldır** emriyle (ya da patlama, dev araçları) yıkılır; yıkılınca
  öbür binalar gibi onarılana kadar yıkık kalır (eskiden 1 saat sonra kendiliğinden dikiliyordu).
- **Okuma ekranı** kendi penceresinde, her zaman en önde açılır (Arşiv'deki "Oku", kitaptaki "Yeniden oku" ve
  envanterdeki "Oku" artık görünür); altta **Kapat** düğmesi var. Başlangıç Mektubu dışarı tıklayınca kapanmaz.
- **Kale ve bütün binalar** kayıt yüklenince krallığın rengine döner (önceden yüklemede mavi kalıyordu).
- **Düzenlenmiş harita** dünyanın kendi koyduğu nesneleri (kaktüs, yemiş, meşale, dev kafatası...) de yeniden kurar
  ("... saved changes could not be applied" uyarısı bunlardan geliyordu).
- Arşiv sekmesi ve parşömen kategorisi: **Tanrıların Hediyeleri** (İngilizce ad kalktı). "Toplama için işaretle"
  büyük harfle başlar. Dar ekranda saat kutusu kaynak çubuğunun altına girmez (ikinci satıra iner).
- Derleme uyarıları temizlendi (HeldTorch, BodySpacing, EffectLibrary).
- **Çiğ ve bozuk yemekle ölüm**: köylü bir öğünde yalnız bir porsiyon çiğ yemek yer (çiğle doyana kadar yemez), bozuk
  yemeği yalnız midesi tamamen boşken son çare olarak yer ve kendisini öldürecek bir porsiyonu hiç yemez. Önceden
  ekmek bitince köylüler art arda çiğ / bozuk balık yiyerek ölüyordu.

## kon20 güncellemesinden sonra (bir kez yapılacaklar)

1. Yeni resimler `Assets/Game Assets/Plants/` (Bushes, Mini Bushes, Mushrooms, Cacti) ve `Assets/Game Assets/Items/Bread.png`
   altında (Masaüstündeki `Assets_2` klasöründen; x10 pikseller asıl boyuna indirildi).
2. Unity'yi açın: asset kurucusu kendiliğinden çalışır (sürüm 20). Çalışmazsa **Create Default Map Assets**'i bir kez
   çalıştırın.
3. Kaktüsleri görmek için yeni oyun başlatın; eski kayıtta çölün kaktüsleri yüklemeden birkaç saniye sonra bir kez gelir.

### kon20'de değişenler

- **Bitkiler aşama aşama büyür** (dosya numaraları sırasıyla): çalılar `1Bush1 → 1Bush2 → 1Bush3` (altı renk: 1-6),
  küçük çalılar `1Mini_Bush1 → 1Mini_Bush2` (yedi renk: 1-7), mantarlar `Red / Blue / Green / Brown_Mushroom1 → 2 → 3`.
  Her bitki yerine göre bir rengi taşır; haritanın yabani bitkileri her yaşta başlar (çoğu büyümüş, bazısı fidan).
  Bir aşamadan ötekine `Growth Stage Hours` (çalı 24, mantar 12 oyun saati; `Spawnables/Bush*`, `SmallBush*`,
  `Mushroom*` → Growing).
- **Yaban yemişi**: altı renkli çalıların hepsinde 3. aşamadan sonra (36 saat) üstünde **Bush_Berries** belirir. Yemişli
  çalıda sağ tık → **Yemiş topla**: 3 **Yaban Yemişi** (yiyecek, tokluk 8, 3 gün taze) yere düşer, çalı yerinde kalır ve
  yeniden yemiş verir. Yemişsiz çalıda "Topla" çalıyı keser (eskisi gibi). İş için işaretlenen yemişli çalılar
  yalnız toplanır, hiç kesilmez (yemişi gelince çiftçiler alır).
- **Mantar** toplanınca en küçük aşamadan yeniden büyür; büyümeden toplanmaz.
- **Kaktüsler yalnız çölde**: Kaktüs, Çiçekli Kaktüs, Küçük Kaktüs, Çiçekli Küçük Kaktüs çölün boş kumuna serpilir
  (100 çöl hücresinde yaklaşık 1,5; `Special Settings → Cacti Per 100 Desert Cells`), çöl dışındaki kaktüs kaldırılır.
- **Ekmek** artık `Bread.png` resmiyle (placeholder karesi yerine).
- `Idle_Hoe`, `Run_Hoe`, `Interact_hoe` (çapa) bu sürümde bağlanmadı (kon28'de bağlandı).

## kon19 güncellemesinden sonra (bir kez yapılacaklar)

1. Şu dosyayı **.meta dosyasıyla birlikte** silin (içini tek satırlık yoruma çevirdim ki proje derlensin):
   `Assets/Scripts/Characters/BookSkin.cs`. Kitap artık Paper UI resimlerini kullanmıyor; isterseniz `Assets/Paper UI/`
   klasörünü de silebilirsiniz.
2. Yeni resimler `Assets/Game Assets/` altında (Masaüstündeki `Assets` klasöründen alındı, x10 büyütülmüş pikseller asıl
   boyuna indirildi, karakter kareleri Tiny Swords'un 192x192 tuvaline ayak çizgisi hizalanarak yerleştirildi; tutma
   animasyonu beş oyuncu rengine boyandı): `Speech Bubbles`, `Units/Pawn Holding Item`, `Units/Goblin Melee`,
   `Units/Bard`, `Items` (meşaleler, Night_Shade1, Dead_Skull, balıklar, buğday, et, para...), `Buildings/Fırın.png`,
   `UI/Goblin_Card.png`.
3. Unity'yi açın: derleme bitince **asset kurucusu kendiliğinden çalışır** (artık gerçekten: `RTSMapGenerator`
   kurucunun sürümünü EditorPrefs'te tutar, kod yeni bir sürüm getirince bir kez çalıştırır). Günlükte
   "[King of Nothing] New code (assets version 19)" satırını görmezseniz **King of Nothing → Setup → Create Default Map
   Assets**'i bir kez çalıştırın. Kurucu `Fruit.asset`'i kendisi siler.
4. Kamplar, harabeler ve dev kemikler dünya kurulurken yerleştiği için hepsini görmek üzere **yeni oyun** başlatın. Eski
   kayıtta dev kafatası / dev kemik hiç yoksa oyun yüklendikten 3 saniye sonra bir kez yerleştirilir.

### kon19'da değişenler (yapilacaklar.txt)

- **Envanter** (eski "Heybe"): kitaptaki eşya düğmeleri yeniden çalışıyor. Her eşyada **Yere bırak** (yerde yığın
  olur), **Depoya koy**, **Ver**; yiyecekte **Ye**; sönük meşalede **Yak**. Yere bırakılamayan eşyaların sebebi, eşya
  tanımının yalnız birkaç listede aranmasıydı; artık dünyanın bildiği her eşya bulunur.
- **Karakter kitabı** Paper UI isteğinden önceki hâline döndü: tek kâğıt pencere (portre, çubuklar, envanter, statlar,
  unvanlar, okunan parşömenler, emir düğmeleri). Masa, sayfa işaretleri, Konum sayfası ve kalpler yok.
- **Yol bulma (ızgara A\*)**: karakterler binaların, ağaçların, kayaların ve suyun etrafından dolaşır; yol düzeltilir
  (gereksiz köşeler atılır), arama her karede sınırlı sayıda hücreye bakar (`Movement Settings → Path finding`:
  `Path Cells Per Frame` 6000, `Path Max Cells` 120000). Karakter emri alınca hemen yürümeye başlar, yol bulununca ona
  geçer; takılırsa bir kez yeniden yol arar.
- **Suya girilmez**: kimse suya girmez, yüzmez; su yalnız köprüden (ileride tekneyle) geçilir
  (`Wadeable Water Depth` 0; suda kalmış bir karakter karaya çıkabilir).
- **Sis**: köylü kendi işi için keşfedilmemiş yere gitmez (yolu sisin kenarında biter, sisteki ağaç / av / yığın / bina
  işi seçilmez). Oyuncunun emri onu sise de götürür.
- **Üst üste binme yok**: iki canlı karakter (köylüler, insanlar, goblinler) birbirine `Body Spacing` (0,6 hücre)
  yaklaşınca küçük adımlarla ayrılır; duran karakter kayarak değil yürüyerek çekilir.
- **Kovalarken sağa sola dönme** sakinleşti: karakter yalnız yolu gerçekten yana dönünce ve en az 0,25 saniyede bir
  döner (`Facing Dead Zone`, `Facing Min Seconds`); goblinler de öyle.
- **Herkes x1**: duruşlar artık boyu değiştirmiyor; topallama ve ağır adım yalnız yürürken görünür (köylüler dururken
  süzülmüyor). Esir sallanması ve oturma kaldı.
- **Goblin kampları**: yalnız **bataklıkta** kurulur (köy çemberinin `Camp Swamp Share` %95'i bataklık; ağaç, çalı ve
  kayalar kampın yerinden temizlenir), krallığa en az **30 hücre** uzak (`Special Settings → Camp Min Start Distance`;
  Kale'nin yeri seçilirken de kamplara bakılır). Bataklıkta yer bulamayan kamp kurulmaz. Gözcü kuleleri köy içinde
  **rastgele dağılır** (sıra hâlinde değil). Kulelerin **güvertesinde dinamitli goblinler** durur (`Tower Perch Height`);
  kule yıkılınca aşağı inip yerde savaşırlar.
- **Goblinler ve yapıları kendi renklerinde** (koyu ton kalktı; `Goblin Settings → Original Colors`). Bir şey seçilip
  bırakılınca rengi tam önceki hâline döner.
- **Goblin kartı sol tıkla açılmaz**: goblinde sağ tık → **Goblin kartını aç**.
- **Yumruklu goblin** (normal goblin) artık `Melee_Red` çizimiyle (yukarı, aşağı ve yana vuruşu ayrı); Kamp / Büyük
  Şef, Kızıl Gölün Anası ve Son Yargı (zincirli goblin) de bu çizimle. Zincir Muhafızları siyah mızraklı kaldı.
- **Konuşma balonları** resimli: insan balonunun (`Human_Speech_Bubble!`) içinde duruma göre simge (Agree, Angry,
  Annoyed, Book, Cloud, Exclamation, Happy, Heart, Heart_Broken, Idea, Level_Up, Pen, Question, Star, Sleep, Sun,
  Waiting; ayrıca Coin ve Swords). Açlıkta aklındaki yemek görünür. Notalar (Note1-5) yalnız Ozan'da, çalarken.
  Goblinler iki goblin balonundan birinde **Gruk** der ("Bum!!" gibi sözler balonun üstüne yazılır). **Sessizlik**
  savaş başlarken **You!** der (Son Yargı uyanırken de).
- **Taşıma**: odun ve altın Tiny Swords'un kendi taşıma çizimleriyle; diğer her şey (ekmek, et, balık, kemik...) iki el
  yukarıda `Pawn_Holding_Item` / `Pawn_Run_Holding_Item` ile, eşyanın resmi başın üstünde
  (`PawnAnimations_* → Holding`). Resmi henüz olmayan eşya kendi renginde küçük bir kare olarak görünür.
- **Meşale**: Gezgin Tüccar **Sönük Meşale** satar; kitapta **Yak** ile yanar, köylünün elinde ışık saçar (titreşen sıcak
  ışık), yere bırakılınca yerde yanar; 8 saatte **Yanmış Meşale** olur (`Torch.asset → Light`).
- **Ozan**: `Bard_Idle` / `Bard_Run`; çalarken `Bard_Sing` (lavtasıyla).
- **Gece Kandili çiçeği** `Night_Shade1` resmiyle.
- **Kafatası**: `Assets/Game Assets/Items/Dead_Skull.png` artık gerçek bir dosya; küçük kafatası ve Dev Kafatası (x4)
  onu kullanır. **Dev kafatası ve dev kemikler** artık yerleşemedikleri yerde ağaçları / kayaları temizleyip yerleşir.
- **Çalılarda meyve yok**: Bush 3 (ve Bush 1) meyve vermiyor, meyve resmi ve "Meyve" eşyası oyundan çıktı (tüccar ve
  başıboş savaşçılar da onu bilmiyor). Çalı yemişleri ileride ayrı bir asset olarak gelecek.
- **Harabeler x3** (`Ruin Count Multiplier` 7,5): yer bulamayan bina artık eski krallığın yerini ağaçtan, çalıdan ve
  kayadan temizleyip kurulur, bu yüzden gerçekten çok daha fazla yerleşke görünür.
- **Terk edilmiş yerleşke** artık yalnız oyuncunun onarımıyla kazanılır (dünya kurulurken yıkık bulunan bütün binalar
  ayağa kalkınca). Önceden bazı yerleşkeler kendiliğinden "krallığın oldu" diyordu.
- **Savaş sisini gizle** birkaç kez açılıp kapanınca oyun duruyordu: Ayarlar penceresi artık oyunu durdurmuyor
  (duraklatma yalnız Space / Duraklat düğmesi).
- **Kamera** her oyun başında (yeni ya da yüklenen) **Kale'ye** odaklanır.
- **Günün bölümleri**: Şafak, **Sabah**, **Öğle**, **Öğleden sonra**, Alacakaranlık, Gece; saatler mevsime göre değişir
  (`World Rules → Autumn / Winter / Spring / Summer Day Parts`).
- **Kukla**: talim ona zarar vermez (Saldır emri ve yangın yıkar); her talim vuruşu vuran askere biraz XP verir (`Stat Settings → Dummy Hit Xp` 3), bir kuklada en çok
  **3 asker** çalışır (`Dummy Max Soldiers`). Askerler boş vakitlerinde kuklaya gider.
- **Geliştirici modu**: bütün kaynaklar sonsuz (kaynak çubuğunda ∞; bedeller ödenir gibi geçer, depodan bir şey
  alınmaz, taslaklar malzeme beklemez). Mod kapanınca depolardaki gerçek miktarlar aynen yerinde.
- **Hatalar**: Unity günlüğündeki iki hata giderildi (ölen goblinin Son Hediye patlamasında `MissingReferenceException`,
  Et Kıymığı köylü öldürürken `Collection was modified`).
- Kullanılmayan yeni resimler: `UI/Goblin_Card.png` (goblin kartının çerçevesi için saklandı), `Items/Water.png`,
  `Items/Berry.png` (çalı yemişleri gelince). `Fırın.png` fırının (hâlâ kare olduğu için) resmi oldu; Fish, Fish_Cooked,
  Wheat yalnız resmi olmayan eşyalara verildi.

## kon18 güncellemesinden sonra (bir kez yapılacaklar)

1. Unity'yi açın; asset kurucusu kendiliğinden çalışır (Dead_Skull, dev kemikler, Zincir Muhafızı'nın siyah mızraklı
   görünüşü). Kendiliğinden çalışmadıysa **Create Default Map Assets**'i bir kez çalıştırın.
2. İsterseniz `Assets/Data/World/Spawnables/Wool.asset` (ve .meta) dosyasını silin: koyun yünü artık oyunda yok.
3. Değişiklikleri görmek için **yeni oyun** başlatın (kale, harabeler, kemikler ve başıboş savaşçılar dünya kurulurken
   yerleşir).

### kon18'de değişenler

- **Askerler goblinlere kendiliğinden saldırır**: asker ve paralı savaşçılar dışarıdayken 7 hücre içine giren goblinin
  üstüne yürür (`Character Settings → Soldier Aggro Radius`).
- **Gobline sağ tık**: Saldır (seçili savaşabilenler; askerler / hepsi), Goblin kartını aç, Uzak dur; goblin evi / kulesi
  için Yık. Goblin kartı yalnız sağ tıkla açılır (sol tık açmaz).
- **Binada yangın** kendiliğinden 0,75 saatte söner (`World Rules → Building Burn Hours`).
- **Rahibin şifası** halkası karakterin tam ayaklarının altında, gövdesinin arkasında oynar.
- **Kale ile başlangıç**: her yeni oyunda adil bir yer seçilir (harita kenarından, goblinlerden uzak, yakında ağaç ve taş
  var); Kale orada hazır durur, kamera ve ilk köylüler kapısında başlar (`Gameplay Settings → Start of the game`).
- **Terk edilmiş yerleşkeler** (eski "harabe"): x2,5 sayıda; binalar oyuncunun yerleştirme kurallarıyla konur (üst üste,
  suya, kenara, ağaç / taş / dekor üstüne binmez), **siyah** renkte ve adları normal bina adı. Yerleşkenin yıkık binalarının
  hepsi onarılınca ya da yıkılınca ayaktakiler oyuncunun rengine döner ve kullanılır. Köprüler yalnız suyun üstünde: su
  kenarındaki yerleşkelerde dar bir suyun üstünden geçen köprü ya da kısa bir iskele (bazısı yıkık).
- **Kafatası = Dead_Skull**, kemikler Bone1 / Bone2: dünyaya kafatası + çevresinde 0-3 kemik serpilir; Dev Kafatası x4;
  dev kemikler Bone1 / Bone2 x6; bir yerde 5-10 dev kemikten **Dev Kemik Mezarlığı**.
- **Mühürlü Küp** haritadan kalktı (vadi yalnız hikâye yeri).
- **Başıboş Savaşçılar** siyah savaşçı / mızraklı / okçu çizimleriyle; çadırları, ateşleri yok, birkaç saatte bir başka
  yere yürürler (tutulduklarında da siyah kalırlar). **Zincir Muhafızları** siyah mızraklı.
- **x24 hız** (tuş 4) ve kamera bütün harita ekrana sığana kadar uzaklaşır.
- **Geliştirici modu**: goblin kartında adlar, türler, günlük ve bütün Gift'ler açık yazılır (normal modda yine gizli;
  parşömenler ve öldürme sayıları her modda aynı işler). Geliştirici panelinde **Olayı hemen başlat** (Gezgin Tüccar,
  Köle Tüccarı, Kızıl Tüccar, Gülen Şövalye, Goblin akını) ve **Canlılar** aracında goblin için seviye ve Gift seçimi.
- **Uyku**: köylü yalnız 30 hücre içindeki bir eve (ya da yerleşkeye) uyumaya gider; uzaktaysa işine devam eder.
- **Herkes x1 boyda**: köylülerin gövdesi düzeltilir, goblinlerin hepsi aynı boyda (`Goblin Settings → Same Size For All`).
- **Malzemeleri toplu taşıma**: Shift + tık / Shift + sürükle ile seçilen yığınlara sağ tık → **Depoya taşı** (seçili
  köylüler, yoksa en yakın köylüler) ya da **Seçilen yere taşı**.
- **Tüccarlar**: Gezgin Tüccar (mal, parşömen, paralı asker; malı alır), **Köle Tüccarları** (çok sayıda; yalnız köle
  satar, pazarlık edilir) ve tek olan **Kızıl Tüccar**. Yük hayvanı yok, hepsi köylü çiziminde yürür; fiyat listesi
  `World Rules → Merchants` altında. Gezgin Tüccar'ın malları artık gerçekten gelir (önceden boş geliyordu). Koyun yünü
  oyundan kaldırıldı.
- **Karakter kitabı**: yazılar ve düğmeler x1,4 büyük (`Character Settings → Book → Content Zoom`); sol sayfa **Profil**
  (yuvarlak çerçevede portre, çevresinde can kalpleri, saat / gün / mevsim / altın şeridi, yuvarlak heybe yuvaları; kon19'da kaldırıldı),
  sağ sayfanın sekmeleri sağ kenarda; yeni **Konum** sayfası (çevrenin yuvarlak haritası ve Ev kutusu).

## kon17 güncellemesinden sonra (bir kez yapılacaklar)

1. Şu dosyaları **.meta dosyalarıyla birlikte** silin (içlerini tek satırlık yoruma çevirdim ki proje derlensin):
   `Assets/Scripts/World/Weather/WeatherSystem.cs` ve `World/Weather` klasörü, `Assets/Scripts/World/Climate/HeatSource.cs`
   ve `World/Climate` klasörü, `Assets/Scripts/World/Nature/WhiteWinterEffects.cs`,
   `Assets/Scripts/World/Buildings/Features/Hearth.cs`, `Assets/Scripts/Visuals/WeatherVisuals.cs`,
   `Assets/Scripts/Visuals/TintController.cs`, `Assets/Scripts/Visuals/LightingOverlay.cs`. (kon16'dan kalanlar da duruyorsa:
   `Visuals/Footprints.cs` ve kon16 listesindeki diğerleri; `World/Navigation/GridPathfinder.cs` kon19'da yeniden
   kullanılıyor, onu silmeyin.)
2. **Create Default Map Assets** yeniden gerekmez (yeni ayarlar varsayılan değerleriyle gelir); kon16'nın adımı
   yapılmadıysa onu yapın.

### kon17'de değişenler

- **Mevsim ve gece etkileri silindi**: saat, gün ve mevsim adları aynı işler; ama karanlık, ışık kaynakları, mevsim /
  gece renk tonu, hava durumu (yağmur, kar, kuraklık, Beyaz Kış), bina yıpranması, mevsime göre büyüme / bozulma / yangın
  yok. Ev ocağı, Ateş Taşı ve odun taşıma kalktı; Kamp Ateşi ve Meşale Direği yalnız görüntü.
- **Sıcaklık silindi**: üşüme, bunaltı, ıslaklık, donma, ısınmaya gitme, hava barı yok.
- **Renk tonları silindi**: karakterlerin durum tonları, vuruş / kanama parlamaları, sis dışı bütün ekran tonları. Yalnız
  Ayarlar'daki parlaklık kaldı (Körlük savaşı onu kullanır). Koyun yünü ve goblin teni gibi kendi renkleri duruyor.
- **Hız**: animasyonlar hep kendi hızında oynar. İş ve saldırı ritmi sabit; stat vuruşun gücünü, üretim (maden, fırın)
  süresini ve yürüyüşü (yalnız **Yürüme Hızı** statı) değiştirir. Ruh hali, yorgunluk, yara, mevsim yürüyüşü yavaşlatmaz.
  Son Söz / Aç Kurt / Savaş Marşı artık daha hızlı değil, daha sert vurdurur.
- **Gece hikâyeleri saate bağlı**: Gece Kandili, Mühürlü Küpler, Koyunun Yakarışı (Kış'ın gece saatleri), Şafağın Gücü.
- **Goblinler x0.75** (can ve vuruş; `GoblinSettings → Strength`); **ilk 35 gün** (iki mevsim) hiç gezgin grup ve baskın
  yok (`Peace Days`).
- **Karakter kitabı düzeltildi**: Unity günlüğünde kitap açıkken her karede "Input class" hatası (eski Input sınıfı) ve
  İşler penceresinde "Getting control" hatası vardı; ikisi de giderildi. Kitaptaki tıklamalar bir sonraki karede işlenir.

## kon16 güncellemesinden sonra (bir kez yapılacaklar)

1. Şu dosyayı **.meta dosyasıyla birlikte** silin: `Assets/Scripts/Visuals/Footprints.cs` (`World/Navigation` kon19'da
   yol bulmayla geri geldi). (kon15'ten kalan `TraitDefinition.cs` ve
   `Assets/Data/Characters/Traits` hâlâ duruyorsa onları da silin.)
2. Karakter kitabının resimleri `Assets/Paper UI/` klasöründe (Humble Gift - Paper UI System'den kopyalandı: dört masa,
   sayfa, isim kurdelesi, iki sayfa işareti, iki yuvarlak çerçeve, tik).
3. Üst menü: **King of Nothing → Setup → Create Default Map Assets**. Bir kez: yemek değerleri, bataklık hızı (x0.5),
   koyun boyu (x2), dev kafatası / dev kemik (normal kemiğin büyütülmüşü), sis bulutları, keşif yerlerinin resimleri,
   stat sayıları ve kitap resimleri (`CharacterSettings → Character book`) ayarlanır.

### kon16'da değişenler (Düzeltilecekler.txt)

- **Okunan şeyler oyunu durdurmaz** (kitap, parşömen, mektup, goblin kartı, dükkân). Duraklatma yalnız Space (kon19'dan
  beri ayarlar penceresi de durdurmaz).
- **Karakter kitabı** (Paper UI; kon19'da kaldırıldı, tek kâğıt pencereye dönüldü): kitap her karakterin kendi masasında açılır ve her karakter kaldığı sayfayı hatırlar.
  Sol sayfa: isim kurdelesi, portre, çubuklar, heybe, emirler. Sağ sayfanın üç işareti: **Özellikler** (statlar tek sıralı
  liste, yatkınlık "+"), **Parşömenler** (okuduğu her parşömen burada kalır, "Yeniden oku" ile etkisiz tekrar okunur),
  **Günlük** (şimdilik boş; günlükler ikinci dönemde yazılacak).
- **Envanter**: 2 yuva, yuva başına aynı eşyadan en çok 10. Yerdeki her küçük yığın "Envantere al" ile alınır; kitapta
  "Yere bırak", "Depoya koy", "Ver", yiyecekte "Ye". Acıkan köylü önce envanterindeki iyi yemeği yer. Envanterde odun /
  altın varken piyon o yükü taşır, başka bir eşya varken onu başının üstünde tutar (kon19).
- **Konuşma balonları** kısa yüzlerle (kaomoji): `(⊙_⊙) (¬_¬) (._.) Zzz (>_<) (ง'̀-'́)ง (^_^)`... Ne zaman hangisi:
  `Characters/Faces.cs` başındaki tablo; yüzler `CharacterSettings → Faces` listesinden değiştirilebilir.
- **Yol bulma kaldırıldı** (kon19'da ızgara yol bulma olarak geri geldi): herkes hedefe düz yürür, engele çarpınca kenarından kayar. Ayak izleri ve boy farkı kalktı.
- **Savaş sisi** siyah değil bulut; geliştirici modunda "Savaş sisini aç/kapat".
- Geliştirici aracı **Canlılar**: köylüler ve goblin türleri. Goblinler, koyunlar ve yoldaki figürler tıklanınca kitapçığı açılır.
- **İş hızı** herkes için aynı; statlar yalnız vuruşun gücünü değiştirir.
- **Başıboş savaşçılar** altınla 1-7 gün kiralanır (fiyat gün, güç ve şansa göre). Eve ihtiyaçları yok, depodan yerler
  (bir gün aç kalırlarsa giderler), süre bitince kamplarına dönerler; ölümleri krallık ölümü sayılmaz. "Anlaşmayı zorla
  boz" ya da kampa saldırmak: taşıdıkları altın cesetlerinden alınabilir ama itibar 10 düşer. Paralı askerler ve başıboş
  savaşçılar köylü gibi zarlanır ve gelişir; canları 145'i, vuruşları 20'yi geçmez; paralı askerler 2 saat daha erken acıkır.
- **İlk Sessizlik** (eski Kadim Kitap): İlk Ölümün Çığlığı'nın ortasında boş görünen parşömen. Okuyan her gelişen statta
  +0.15 deneyim çarpanı alır, ruh hali tavanı kalıcı −20 olur; parşömen yerinde kalır, herkes okuyabilir.
- **Kadim Yazıtlar** okuyan herkese ilgili statta kalıcı +0.15 deneyim çarpanı verir. Okul eğitimi bir sonraki seviyenin
  %20'si kadar deneyim verir; bitmiş şablona malzeme taşıyanlar Verimlilik deneyimi alır.
- Kor Mantarı bölgesi kaldırıldı; parşömenlerdeki mantarlar yalnız hikâyede. Keşif yerleri paketin kendi resimlerini kullanır.
- Ölen oyuncu karakteri kafatası ve iki kemik bırakır; dev kemik kırana çok daha fazla deneyim verir, kemik tozu yok.
- Yemekler: ekmek 15, pişmiş et 25, pişmiş balık 20, sebze 10, çiğ et 10 / çiğ balık 8 (can yakar), çürük 5 (daha çok can
  yakar, son çare), Ocak Ustası'nın eti 35 ve 5 can.
- Unvanlar yalnız oyuncuya görünür; kimse onlardan söz etmez. Deneyim yazıları daha küçük ve seyrek. Sonbahar tonu daha soluk.
  Goblin köyleri bir merkezin etrafına rastgele dağılır. Goblinler de bataklıkta yavaşlar (insanlardan biraz az).

## kon15 güncellemesinden sonra (bir kez yapılacaklar)

1. Unity derlemeyi bitirince üst menü: **King of Nothing → Setup → Create Default Map Assets**. Bu çalıştırmada:
   - Yeni ayar asset'leri oluşur: `Assets/Data/World/WorldRules`, `Assets/Data/Visuals/PlaceholderCatalog`,
     `Assets/Data/Visuals/EffectLibrary`, `Assets/Data/Goblins/GoblinSettings`, `Assets/Data/Special/SpecialSettings`.
   - `StatSettings` ve `CharacterSettings` **bir kez** yeni varsayılanlara döner (XP eğrisi, okul ve kilometre taşları
     belgelere göre değişti). Sonraki çalıştırmalarda Inspector'da değiştirdiğiniz değerler yine korunur.
   - Yeni eşyalar (Ekmek, Çiğ / Pişmiş Balık, Sebze, Meyve, Tahıl, Tohum, Yün, Parşömen, Kafatası), yeni binalar
     (Kuyu, Tarla, Depo, Çit, Kapı, Kamp Ateşi, Meşale Direği), Dev Kafatası, Dev Kemik Yığını ve beş Gece Kandili eklenir.
   - Obje ve bina adları Türkçeleşir; binalar beş oyuncu renginin sprite'larını, köylüler ve askerler beş rengin animasyon
     setlerini alır; Fırın tarifleri ve **Kukla** (eski korkuluk) belgelere göre kurulur; goblin sprite sheet'leri dilimlenir.
2. **Kayıtlar**: oyun kaydının sürümü değişti. Eski karakter kaydı yüklenmez, ilk Play'de **yeni oyun akışı** açılır.
   Düzenlenmiş harita dosyası (konulan binalar, kesilen ağaçlar) yerinde kalır. Tamamen temiz bir dünya için Play'de
   **F1** (Geliştirici modu) → **F2** → **Haritayı orijinale döndür**, ardından **Yeni oyun başlat**.
3. Projede olmayan bütün görseller **isim etiketli renkli karedir** (aşağıda "Placeholder kareleri"). Sesler sonraya
   bırakıldı: oyunda ses ve altyazı yok.

## Kurulum

1. **Unity 6000.4.2f1** sürümünü Unity Hub'dan kur (farklı sürüm kullanmayın, proje dosyaları değişir).
2. Repoyu klonla ve Unity Hub → **Add** ile klasörü aç (ilk açılış birkaç dakika sürer).
3. Üst menü: **King of Nothing → Setup → Create Default Map Assets**
   `Assets/Data/World` altında zemin tile set'leri, haritadaki objeler, 7 biyom, harita ayarları, referans harita
   (`ReferenceMap`), orijinal harita (`OriginalMap`), binalar (`Buildings`), `GameplaySettings` ve `WorldRules`;
   `Assets/Data/Characters` altında isim havuzu, `StatSettings`, `CharacterSettings` ve beş renk için köylü / asker / rahip
   animasyon setleri; `Assets/Data/Visuals` (`PlaceholderCatalog`, `EffectLibrary`), `Assets/Data/Goblins/GoblinSettings`,
   `Assets/Data/Special/SpecialSettings` ve `Assets/Prefabs/Characters/Villager.prefab` oluşur. Eşyalar (odun, taş, altın
   cevheri, Altın, yiyecekler, tohum, parşömen...) `Spawnables` altındadır. **Kod güncellemesinden sonra bu menüyü tekrar
   çalıştırın** (eksik asset'ler eklenir, Inspector'da değiştirdiğiniz değerler korunur). Bridge_All.png, Arrow.png ve goblin
   sheet'leri otomatik dilimlenir. (Bu asset'ler küçük; commit'leyin, herkes aynı ayarlarla çalışır.)
   Asset'ler zaten varsa ve varsayılanlara dönmek istiyorsanız: **Reset Default Map Assets (overwrite)**.
4. Üst menü: **King of Nothing → Setup → Create World Scene** → `Assets/Scenes/World.unity` oluşur ve açılır.
5. **Play**'e bas. İlk Play'de orijinal harita ayarlardan bir kez üretilip `Assets/Data/World/OriginalMap` dosyasına
   dondurulur (**bu dosyayı commit'leyin**, takımın orijinali aynı olsun). Sonraki her Play bu dosyadan yüklenir.

> Harita sahneye kaydedilmiyor, bu yüzden `World.unity` küçük ve repoda tutulabilir.
> Harita, `Assets/Map Source/World Map.map` (Azgaar) referans haritasından üretilir — **bu dosyayı silmeyin**.
> Eski `Assets/Scenes/RTSMap.unity` (~750 MB) ve `Assets/Scripts/Editor/AzgaarMapReader.cs` artık kullanılmıyor, silebilirsiniz.

## Yeni oyun ve ekran

- **Yeni oyun**: önce krallığın rengi seçilir (Mavi, Kırmızı, Mor, Sarı, Siyah; köylüler ve binalar bu renkte, rakip
  krallıklar sonra gelecek). Sonra 6 aday köylüden 3'ü seçilir (statları ve yatkın oldukları statlar görünür). Son olarak
  **Başlangıç Mektubu** (Parşömen 1) açılır. Oyun Sonbahar'ın 1. günü 06:00'da başlar. Dünyanın yerleri (keşif bölgeleri,
  harabeler, goblin kampları, özel varlıklar, dev kemikler...) her yeni oyunda yeni bir seed'le atılır ve oyun kaydıyla
  saklanır; orijinal harita değişmez. Yeni oyun, önceki dünyanın koyduğu harabeleri, kemikleri ve çiçekleri kaldırır.
- **Üstte ortada (HUD)**: tarih ("Sonbahar, Gün 4" gibi), saat ve günün evresi (yalnızca saatin adı); **x1 / x2 / x10** (tuş **1 / 2 / 3**;
  hız yalnızca gerçek süreyi değiştirir) ve **Duraklat** (**Boşluk**). **Sağ üstte**: **Arşiv** ve **Ayarlar** (parlaklık;
  geliştirici modunda "Savaş sisini gizle"). **Sol üstte** kaynak çubuğu, **sol altta** **Köylüler**, **Gün Planı**,
  **İşler** ve **İnşa (B)**.
- **1 oyun saati = 1 gerçek dakika** (x1). Okuma ekranları (köylü kitabı, parşömen, Arşiv, Goblin Kartı, dükkân, özel
  varlıkların kitapları) ve Ayarlar oyunu durdurmaz; yalnız Boşluk / Duraklat düğmesi, yeni oyun akışı ve Yoldaki Emanet kararı durdurur.
- **Geri bildirim dili**: Default modda ekranda sayı yok; beden dili, konuşma balonları, efektler ve
  köylünün günlüğü anlatır. Hasar / XP / zar sayıları yalnızca **Geliştirici modunda** kafaların üstünde çıkar.
- **Savaş sisi**: keşfedilmemiş yerler kapalı; köylüler yürüdükçe açar (görüş 9 hücre, kuledeki okçu 14). Mor Taçlı
  Ova'da sis arkadan yeniden kapanır. Default modda açık, geliştirici modunda Ayarlar'dan gizlenebilir.
- **Gece ve mevsimler** yalnızca saatin ve takvimin adlarıdır: karanlık, ışık, renk tonu, sıcak, soğuk, hava durumu yok.

## Harita nasıl üretiliyor

- **Map Source = Reference Map** (varsayılan): kıta şekilleri, nehirler, göller ve biyom alanları referans haritadan gelir,
  sonra kurallara uyarlanır: kara %40'a tamamlanır (kıyılar gürültülü, düz kenar yok), nehirler denize kadar uzatılır
  ve kıvrılır, biyom sınırları dalgalandırılır. Çöl (%5, 2-4 büyük alan) ve kayalık (%3, 10-14 orta alan) seed'e göre
  yerleştirilir; diğer biyomlar referanstaki yerlerinde kalır. Referans dosyası / boyut / nehir ayarları değişince
  `ReferenceMap` asset'i editörde kendini otomatik yeniden import eder.
- **Map Source = Procedural**: tamamen seed'den rastgele harita (ileride kullanmak için duruyor).

## Orijinal harita ve düzenlenmiş harita (save)

| Dosya | Nerede | Ne |
|---|---|---|
| **Orijinal harita** | `Assets/Data/World/OriginalMap` (projede, git'te) | Arazi, biyomlar ve tüm objeler donmuş halde. Oynamak, developer araçları, kod veya ayar değişiklikleri onu **hiç değiştirmez**. |
| **Düzenlenmiş harita** | Her kişinin kendi bilgisayarında: `<persistentDataPath>/Saves/OriginalMap_edited.json` (git'e girmez) | Orijinalden sonra yapılan **her değişiklik** (Developer ve Default mod): silinen / eklenen / taşınan objeler, kesilen ağaç + kalan kütük, vurulan objelerin kalan canı. Geri al / yinele geçmişi de bu dosyada. |
| **Oyun kaydı** | Aynı klasörde: `OriginalMap_edited_characters.json` | Köylüler, koyunlar, işaretler, saat ve takvim, savaş sisi, goblinler ve kamplar, dünyanın yerleri, Arşiv, tüccarlar, özel karakterler. 30 sn'de bir ve çıkışta kaydedilir. |

- Harita her açılışta: orijinal yüklenir, üstüne düzenlenmiş harita dosyası uygulanır. Değişiklikler birkaç saniyede bir ve
  oyun kapanırken otomatik kaydedilir.
- **F2 paneli**: **Geri al** / **Yinele** (son işlemi geri al / yeniden yap; bir objeye art arda vurulan darbeler, devrilip
  kütük kalması dahil, tek adımdır), **Haritayı orijinale döndür** (iki kez onay ister; düzenlenmiş harita dosyasını siler,
  harita orijinale döner — karakterler ve arazi yerinde kalır), **Kayıt klasörünü aç**, **Yeni oyun başlat** (onaylı; oyun
  kaydını siler ve yeni oyun akışını açar).
- **World → MapGenerator** Inspector'ında: orijinal haritanın bilgisi, **Bake Original Map** (mevcut ayarlar + seed ile yeni
  orijinal üretir; eski düzenlenmiş dosyalar uyumsuz kalır ve uygulanmaz, `_outdated_...` adıyla saklanır),
  **Delete Edited Map**, **Open Saves Folder**. `Use Original Map` kapatılırsa harita her seferinde ayarlardan yeniden
  üretilir (test modu, hiçbir şey kaydedilmez).
- Objelerin canı / verdiği kaynak orijinale dondurulmaz; her zaman `Spawnables` asset'lerindeki güncel değerler kullanılır.

## Hareket, çarpışma ve saydamlık

- **Geçilebilen objeler**: çalılar (hız **x0.7**), otlar, kemikler, en küçük mantar (`Deco/01.png`), en küçük taş
  (`Deco/04.png`), Tarla ve Kapı (Kapı'dan hayvanlar geçemez). **Diğer tüm objeler katıdır**: karakterler içinden geçemez;
  ızgara yol bulmayla (A\*) binaların, ağaçların, kayaların ve suyun etrafından dolaşır, kalan küçük çarpışmalarda
  kenarlarından kayar. Suya kimse girmez (yalnız köprü).
- Her objenin kuralı kendi asset'inde (`Assets/Data/World/Spawnables/*` → **Movement & collision**): `Walk Through`,
  `Walk Through Speed`, `Hitbox Size / Offset` (katı kısım, ör. ağacın sadece gövdesi), `Fade When Hiding Character`.
  Yeni asset eklediğimizde bu alanlar ayarlanır.
- Hitbox'lar ve fiziksel etkileşim **her karakter için ayrı ayrı, çevresindeki 5 hücre** içinde devreye girer (uzaktaki
  binlerce obje hiç hesaplanmaz).
- Bir karakter bir objenin içinden geçerken veya tam arkasındayken obje **%50 saydam** olur, sonra yavaşça geri gelir.
- Tüm bu sayılar `Assets/Data/World/MovementSettings` asset'inde: etkileşim yarıçapı, saydamlık, solma hızı, karakter
  ayak yarıçapı ve gövde boyutu, takılınca vazgeçme süresi, su kuralları (ilk 5 su hücresi x0.5), hitbox'ları
  gösterme (debug). Asset olduğu için **Play modunda yapılan değişiklikler de kalıcıdır**.

## Seçim, emirler ve etkileşim

- **Sol tık**: karakter veya obje seç (objeler görselinin kendisinden seçilir, boş çimen değil). Boş yere tık: seçimi
  temizler. Bir tüccar veya özel varlık / yer üzerine sol tık kendi penceresini açar (dükkân, kitap; goblin kartı: sağ tık);
  seçim korunur.
- **Shift + sol tık**: karakter / obje ekle veya çıkar (tek tek çoklu seçim).
- **Sol sürükle**: mavi kutu = karakter seç. Sürüklerken (önce ya da sonra) **Shift** basılırsa kutu turuncu olur = obje seç.
- Seçili objeler turuncu renk tonuyla gösterilir (`InteractionSettings → Selected Tint`), seçili kaldıkça can barları görünür.
- **Sağ tık (yere)**: seçili karakterler yürür. **Sağ tık basılı sürükle**: RimWorld gibi çizgi üzerinde dizilim
  (işaretler yerleri gösterir). **Bir düşmana sağ tık** (goblin, goblin evi / kulesi, saldırgan varlık): seçili savaşabilenler saldırır.
- **Bir objeye sağ tık**: eylem menüsü. Seçili obje grubunda her tür için ayrı satır çıkar (ağaç / kütük **Kes**, taş /
  altın taşı **Kaz**, çalı / ot / mantar / balkabağı **Topla**, kemik / kafatası **Kır**) ve her satır sadece kendi
  objelerine uygulanır. Bu işleri köylüler yapar; askerler yalnızca çalı toplar ve binalara saldırır (**Saldır**).
  Birden fazla karakter seçiliyken satırın üzerine gelince açılır: **(tek tek)** (her karakter kendine en yakın boştaki
  objeyi alır) ve **(birlikte)** (hepsi aynı objede, grup bitene kadar sırayla). Diğer satırlar: **Ganimeti taşı** (yerdeki
  yığınlar), **Taşı** (taşınabilir objeler; kırmızı = konamaz), **İş için işaretle / İşareti kaldır**, **Al (parşömen)**,
  **Çiçek Topla** (Gece Kandili), **Söndür** (yanan obje; kuyu gerekir), **Yeniden büyüt** (kütük; Şifa 10 rahip).
  Developer modda ayrıca **Yok et (Geliştirici)** ve **Taşı (Geliştirici)** (anında, iç içe geçebilir). **Esc** iptal eder.
- **Yeni emir eskisini hemen keser**: karakter bir yere yürürken yeni hedefe doğrudan gider.
- **Çalışma yeri**: karakter objenin hitbox'ının hemen yanında (sağ veya sol, hangisi yakınsa; ikisi de doluysa önü / arkası),
  objenin tabanıyla aynı hizada durur, böylece aletin ucu objeye değer. Büyük objelerde (binalar) birden fazla karakter
  farklı yerlere dağılır. Ayarlar: `InteractionSettings → Work Spot`.
- Köylülerin iş vuruşu **1d4 + o işin statı** kadardır (değer her seviyede bir kez atılır ve saklanır); vuruş aralığı
  statın hız eğrisiyle kısalır. Pawn'ın iş animasyonu oynar (ağaç / kütük: balta, taş / altın: kazma, mantar / çalı / ot:
  bıçak, diğerleri: çekiç — her objenin asset'inde `Interaction Tool`), vuruş anında obje sallanır.
- **Can barı**: vurulan objenin üstünde belirir, son vuruştan 3 sn sonra 1 sn'de kaybolur; %60 üstü yeşil, %25–60 sarı,
  %25 altı kırmızı.
- **Düşen eşyalar**: objenin etrafındaki 3x3 alana 10'luk yığınlar + kalan olarak dağılır.
- Değerler: her objenin asset'inde can (zar: ör. ağaç **8d8+4**, küçük kemik **2d10+10**) / düşen eşyalar / yığın /
  taşınabilirlik / alet / saydamlaşma / yanıcılık; vuruş aralığı, sallanma, can barı süreleri ve renkleri, seçim renkleri,
  dizilim aralığı `Assets/Data/World/InteractionSettings` içinde.

## Binalar ve envanter

**İnşa etmek**: sol alttaki **İnşa (B)** düğmesi veya **B** → bina seç → yarı saydam kopya fareyi izler (kırmızı = konamaz)
→ sol tık = **taslak**. Taslak %25 saydam ve 1 canla durur; köylüler kendiliğinden başlamaz: köylü seç → taslağa sağ tık →
**İnşa et (inşaata başla)**. **Shift** basılıysa aynı binadan bir tane daha konur; sağ tık / Esc iptal. Taslağa sağ tık →
**Taslaktan vazgeç** (getirilen malzeme yere bırakılır). Başlamış bir şantiye: **Yık** (malzemenin %50'si ganimet kalır).
Placeholder binalarda yarı saydam kopya, binanın renkli karesidir.

**Malzeme**: Default modda taslak, yapım malzemesi tamamen getirilene kadar inşa edilemez; **köylüler taşır**: **Malzeme
taşı** (en yakın yığın veya depodan), elinde gerekli ganimet olanlar **Taşınan ganimeti teslim et**. Developer modda
bedava. **Sol üstteki kaynak çubuğu** depolardaki odun, taş, altın cevheri, Altın ve diğer eşyaları gösterir.

| Bina | Görsel | Tam can | Yıkık hal canı | Maliyet (Default mod) | Ne işe yarar |
|---|---|---|---|---|---|
| Kale (**tek**) | Castle.png (renkli) | 2000 | 800 | 200 odun, 150 taş, 30 altın cevheri | Krallığın kalbi; düşerse oyun biter. 9 çeşit x 150 eşya. Tüccarlar etrafında dolaşır. |
| Ev 1 / 2 / 3 | House1-3.png (renkli) | 600 | 200 | 30 odun, 10 taş | 2 kişilik ev. |
| Depo (yeni) | placeholder | 600 | 200 | 40 odun, 10 taş | 8 çeşit x 100 eşya. |
| Kuyu (yeni) | placeholder | 300 | 100 | 5 odun, 15 taş | Kova: tarla sulama ve yangın söndürme. |
| Tarla (yeni, 3x3, üstünden yürünür) | placeholder | 150 | - | 5 odun | Tahıl ya da Sebze (tarla başına seçilir). |
| Fırın | placeholder | 200 | 60 | 20 odun, 30 taş | Tarifler aşağıda; çalışırken içi ve 1 hücre çevresi sıcak. |
| Okul | Barracks.png (renkli) | 1000 | 400 | 80 odun, 40 taş | Bütün eğitimler (kendi deposundan ödenir). |
| Kışla | Archery.png (renkli) | 1000 | 400 | 80 odun, 40 taş | Asker teçhizatı kuşanma / çıkarma (içeride 8 sn). |
| Kilise | Monastery.png (renkli) | 1400 | 400 | 100 odun, 60 taş, 10 altın cevheri | Dinlenen her saat +3 can; rahip olma; Mucize. |
| Okçu Kulesi | Tower.png (renkli) | 1200 | 600 | 60 odun, 50 taş | Tepede bir okçu: menzil x2, Okçuluk zamanla +5'e kadar, kule +100 can. |
| Kamp Ateşi (yeni) | placeholder | 40 | - | 3 odun | Görüntü (alev). |
| Meşale Direği (yeni) | placeholder | 40 | - | 1 odun | Görüntü (alev). |
| Çit (yeni) | placeholder | 60 | - | 2 odun | Herkesi durdurur (koyun ağılı). |
| Kapı (yeni) | placeholder | 80 | - | 3 odun | Köylüler geçer, hayvanlar geçemez. Goblinler çiti ve kapıyı kırar. |
| Köprü (yatay / dikey) | Bridge_All.png | 400 | 300 | 20 odun | Suyu yürünür kılar; köprüler uç uca eklenir. |
| Altın Madeni | GoldMine_* | 400 | 200 | 40 odun, 20 taş | Köylüler içeride **altın cevheri** çıkarır. |
| Kukla | Scarecrow.png | 10d10+45 | 1 | 4 odun, 2 taş, 1 balkabağı | Askerler boş vakitte vurur (talim zarar vermez); Saldır emri / yangınla yıkılır, onarılana kadar yıkık kalır. |

- **Üç ayrı can**: inşaat (taslak → tam can), **tam hal** ve **yıkık hal**. Tam halin canı bitince bina yıkık görsele geçer,
  yıkık halin canı da bitince kaybolur. Bina tamamen yok olana kadar **Onar** ile tamir edilebilir. Yıkılırken içerideki
  karakterler dışarı çıkar ve canları düşer. **Kale tamamen yok olunca oyun biter** ("Krallık düştü").
- **Onarım**: köylüler yerleşimdeki %85 altı binaları kendiliğinden onarır.
- **Ateş**: ahşap binalar, ağaçlar, çalılar, otlar ve tarlalar yanabilir (meşaleli goblin, dinamit ya da yanan komşu tutuşturur; kendiliğinden tutuşma yok).
  Yanan objeye köylülerle sağ tık → **Söndür** (kuyudan kova: çalı 1, ağaç 2, bina 3 kova).
- **Binaya sağ tık menüsü**: **İnşa et / Onar**, **Gir** (kapasiteye ve kimin girebileceğine bakılır), **Köylü listesi**,
  **Envanter**, **Ganimeti depola**, kulede **Kuleye çık / Kuleden in**, fırında **Fırında çalış** ve ürünü almak için **Ekmek al (3)** gibi satırlar,
  madende **Kaz**, tarlada **Ekin: Tahıl / Sebze**, **Sür**, **Tohum ek**, **Sula**, **Hasat et**,
  Kışla'da **Kuşan: Okçu / Kılıç Askeri / Mızrak Askeri** ve **Teçhizatı çıkar**, yıkık binada **Enkazı hurdaya çevir**
  (Madencilik 5), askerler seçiliyse **Saldır**. Menünün başında binanın kendi bilgileri yazar (tarlanın evresi...). Hiç karakter seçili değilken de binaya sağ tıklanabilir.
- **Köylü listesi**: herkesin **Çık** ve **Kitap** düğmeleri. Okul: **Eğitim...**. Kışla: teçhizat seçimi (o silahın statı
  0 olan kuşanamaz). Kilise: **Rahip Ol** (iki adımda onay: bütün iş ve silah statları kalıcı olarak 0 olur, Şifa 1'den
  başlar) ve **Mucize** (Şifa 20 rahip, haftada bir: son 3 günde ölen birini kilisenin kapısında geri çağırır). Kule:
  **İn**, **Sola dön / Sağa dön**.
- **Altın madeni**: haritadaki madenler yıkık başlar; köylülerle **Onar** edilince çalışır. **Kaz**: köylüler (en fazla 2;
  Maden Şefi ile 3) içeri girer, her biri **30 / H(Madencilik)** oyun dakikasında (seviye 1: ~41, 10: 30, 20: ~23 dk) bir
  **altın cevheri** çıkarır; cevherler kapının önünde yığılır. Maden tükenebilir (menüde kalan cevher yazar).
- **Fırın** (bir fırıncı başında çalışmadan çalışmaz; **Fırında çalış** ya da İşler'de Fırıncılık): **3 tahıl + 3 odun → 3
  Ekmek**, **3 çiğ et + 3 odun → 3 Pişmiş Et**, **3 çiğ balık + 3 odun → 3 Pişmiş Balık**, **1 altın cevheri + 3 odun → 1
  Altın** (para). Süre Fırıncılık'la kısalır; Ateş Bekçisi (Fırıncılık 5) döngü başına 2 odun yakar.
- **Envanter / ganimet**: yerdeki yığına sağ tık → **Ganimeti taşı**: karakter eline alır ve bırakmaz. Binaya sağ tık →
  **Ganimeti depola**. Karaktere sağ tık → **Ganimeti bırak**. **Envanter** penceresinde eşyalar ve yiyeceklerin tazeliği
  ("4 gün taze" / "bozuk") görünür; seçili bir köylü **Çıkar** ile dışarı taşır. **Kendi deposu** olan binaların (Okul,
  Kışla, Kilise) eşyaları hazineye sayılmaz; okul eğitimlerinin bedeli bu depodan ödenir.
- **Askerler**: Kılıç Askeri (Warrior), Mızrak Askeri (Lancer), Okçu (Archer); rahip Monk görünümündedir. Askerler köylü
  işlerini yapmaz; iş saatinde nöbet tutar, serbest saatte Kukla'ya vurur. Saldırı **d20 + isabet bonusu ≥ hedefin AC'si**
  ile vurur (Çekirdek Kurallar); ıskalanan ok yere saplanır ve 3 oyun saati sonra kaybolur.
- **Köprüler**: karaya veya suya konabilir; karşıya geçmek için köprüler birbirine (ve kıyıya) bitişik konmalıdır. Uç uca
  bitişen köprülerin birleşen uçlarında kazıklar çizilmez, tek yol gibi görünür; köprüler üst üste konamaz. Karakterler
  yürünemeyen bir hücreye (kıyıdan 5 hücreden uzak derin su) asla adım atmaz.
- Değerler: genel kurallar `Assets/Data/World/GameplaySettings` (ve onun `World Rules` alanı), her bina
  `Assets/Data/World/Buildings/*` (can, görseller ve eşikler, `Color Sprites` (5 renk), kapasite, kapı, envanter, **Build Cost**,
  kule / fırın / köprü / maden kuralları, placeholder kimliği). Hepsi Play modunda da kalıcı.
- Binalar, evreleri ve canları düzenlenmiş haritaya kaydedilir ve Geri al / Yinele ile geri alınır. Depolardaki eşyalar da
  kaydedilir ama Geri al onları geri almaz.

## Köylüler

Tüm sayılar `Assets/Data/Characters/StatSettings` (statlar, XP, okul, kilometre taşları, başlangıç zarı) ve
`CharacterSettings` (ruh hali, can, tokluk, yiyecekler, unvanlar, balonlar, Kışla, plan, rutin, koyunlar) içinde.

**Statlar (19)** — İş: İnşaatçı, Odunculuk, Madencilik, Çiftçilik, Avcılık, Balıkçılık, Fırıncılık, Verimlilik. Savaş:
Okçuluk, Kılıçla Dövüş, Mızrakla Dövüş. Beden: Savunma, Yürüme Hızı. Destek: Şifa (yalnızca rahip), Müzik Ustalığı
(yalnızca Ozan). Doğuştan (okulda gelişmez): Can, Açlık, Ruh Hali Tavanı, Ruh Hali Etkeni.
- **Zar dili**: karakterlerin, yaratıkların ve objelerin değerleri bir kez atılır ve saklanır; yalnızca stat seviyesi
  değişince yeniden atılır. Şans zarları (isabet, kritik, kurtulma, olaylar) her seferinde atılır.
- **Başlangıç zarı** (bütün yeni köylüler: başlangıç, göçmen, köle, katılan): her iş / savaş statı %25 ihtimalle 0 (o işi
  hiç yapamaz), yoksa 1d5; yatkın olduğu statlar (d20: 9–15 bir, 16–19 iki, 20 üç) +1d4; doğuştan statlar d100 tablosuyla
  (%55 1–4 … %3 17–20); boy x(1 ± %10).
- **XP**: L → L+1 için **500 × (L + 3) × 1.15^(L−1)** (birler basamağı yuvarlanır). Hız eğrisi **H(s) = 0.7 + 0.03 × s**
  (stat 10 = x1). Kaynaklar `StatSettings → XP sources` (inşa puanı, cevher, sulama, hasat, balık, fırın, taşıma, alınan
  darbe, yürüme, şifa, müzik...). XP çarpanı = (1 + kalıcı) × geçici (okul, yatkınlık, dev kemik, unvan... en az x0.5,
  en çok x3).
- **Kilometre taşları** (5 / 10 / 15 / 20): her statın dört yeteneği (Stat Tablosu bölüm 5); köylü kitabında statın
  üzerine gelince açıklaması görünür.
- **Okul** (Barracks.png): stat seçilir, köylü içeride eğitilir, bu sürede çalışmaz. Bir stat için 3 eğitim (yatkın statta
  4), süreleri 5 / 10 / 15 / 15 gün; her biri kalıcı +0.20 XP çarpanı ve sonraki seviyenin
  XP'sinin %20'sini verir (`Stat Settings → Training Xp Share`). Bedel
  (altın + odun / taş / ürün) her kademede iki katına çıkar ve okulun **kendi deposundan** ödenir. Durdurulan eğitim
  ilerlemesini korur; developer modda **Bitir (Dev)**.
- **Ruh hali**: birikmiş değer (Ruh Hali Tavanı'na kadar), saatlik akışlar (uyanıklık, uyku, serbest zaman, sevdiği iş,
  açlık...) Ruh Hali Etkeni ile çarpılır; sürekli etkiler en fazla ±15. Çok düşük ruh hali emirlerin bir kısmını reddettirir
  ve işi yavaşlatır.
- **Can**: kendiliğinden yenilenmez. Kilisede dinlenen saatte +3, gece saatlerinde Gece Kandili yanında uyurken +2; rahipler iyileştirir.
  Tokluk 0'da saatte azami canın %3'ü gider.
- **Tokluk ve yiyecek**: tokluk 50'nin altına inince boş bir anda depodan ya da yerden yer. Yiyecekler (tokluk / taze gün):
  Ekmek 15 / 8, Pişmiş Et 25 / 5, Ocak Ustası Eti 35 (+5 can), Çiğ Et 10 / 3, Çiğ Balık 8 / 2, Pişmiş Balık 20 / 4, Sebze 10 / 6,
  Balkabağı 10, Mantar 10, Yaban Yemişi 8 / 3. Yeni oyunda Kale'de 120 Ekmek vardır (`Character Settings → Starting Bread`). Çiğ yemek ruh
  halini düşürür; bozuk yemek son çaredir: yalnız tokluk 0'a yakınken ve başka yiyecek yokken yenir (tokluk +5, can −10;
  çiğ yemek can −4). Demir Mide bozuk yemekten zarar görmez.
- **Envanter**: her köylü 2 yuva taşır (parşömen, nektar, kova, tohum, kemik, meşale...). Kitaptan **Ver**, **Oku**, **İç**,
  **Ye**, **Yak**, **Yere koy**, **Yere bırak**.
- **Unvanlar**: başarılarla kazanılır, biri adın yanında takılır (**Tak / Çıkar**), liste hep kalır.
- **Günlük**: şimdilik yazılmıyor (ikinci dönem). **Konuşma balonları**: resimli balonda simge (kon19; resim yoksa kısa yüzler).
- **Kitap**: köylüye sağ tık → **Kitabı aç** (ya da Köylüler listesinde çift tık): statlar, XP barları, kilometre taşları,
  ihtiyaç barları, envanter, unvanlar, okunan parşömenler; developer modda +/- ve XP düğmeleri. Kitap oyunu durdurmaz.
- **Gün Planı**: her köylü için 24 kare **İş / Serbest / Uyku** fırçasıyla boyanır; **Kopyala / Yapıştır**, **Herkese
  varsayılan plan** (06–18 iş, 18–22 serbest, 22–06 uyku). **İşler**: iş türü başına öncelik 1–5 (stat 0 olan iş kapalı).
- **Rutin**: iş saatinde köylüler önceliklerine göre inşa / onarım, işaretli ağaç / taş / bitki, maden, av, balık,
  tarla, fırın, taşıma (taslak malzemesi, okul deposu, yerdeki ganimet) yapar; rahipler yaralıları iyileştirir;
  askerler nöbet tutar. Serbest zamanda kale çevresinde dolaşma ve sohbet, askerler Kukla'ya vurur. Uyku evde (askerler Kışla'da,
  rahipler kilisede de uyur; yer yoksa kalede, o da yoksa yerde).
- **Asker olmak**: Kışla'da **Kuşan** (8 sn); **Teçhizatı çıkar** ile köylüye döner. Rahip olmak geri alınamaz.
- **Koyunlar**: sürüler halinde dolaşır, otlar, kaçar; kuzular doğar. Sağ tık → **Avla**,
  **Av için işaretle**, **Şuraya sür...** (Çoban: Avcılık 10, en fazla 6 koyun). Ölen koyun çiğ et düşürür. Koyunların bazıları Gift taşır.

## Dünya: zaman, ateş, tarım

Sayılar `Assets/Data/World/WorldRules` içinde.
- **Takvim**: yıl 70 gün: Sonbahar 20, Kış 15, İlkbahar 20, Yaz 15. Hafta 7 gün; "günde bir" haklar 06:00'da yenilenir.
  Mevsimler ve günün evreleri (şafak 05, gündüz 06, alacakaranlık 19, gece 21) yalnızca adlardır: hava durumu, sıcak /
  soğuk, karanlık, renk tonu, mevsime göre büyüme ya da bozulma yok.
- **Ateş**: tüten obje 1 saat içinde söndürülmezse alev alır ve komşulara yayılır (d20 ≥ 11). Kendiliğinden yangın çıkmaz.
- **Bozulma**: yiyecekler her gece bir gün tazelik kaybeder.
- **Tarım**: başlangıçta tohum yok. Yabani sebze (balkabağı, kırmızı mantar) toplanınca %20 ihtimalle 1 tohum; tüccarlar
  tohum satar; Hasat Takvimi (Çiftçilik 5) hasatta %10 tohumu geri verir. Tarla: sür → tohum ek (her mevsim) → Çiftçilik
  10'un altındaki ekiciyse 48 saatte bir sula → olgunlaşınca hasat (~10 ürün). Büyüme 48 saat × ekicinin çarpanı (Bol Başak
  x1.25). Meyve çalıları (Çalı 1 ve 3) ve yabani sebzeler toplanınca 3 günde yeniden büyür.
- **Gece Kandili**: sökülemeyen çiçek; gece saatlerinde yanında uyuyana +2 can. Özünü yalnızca Toprak Besleyici
  (Çiftçilik 10) toplar (**Çiçek Topla**, 06:00–12:00 arası olmaz); içilen nektar 3 gün etki eder.
- **Kamp Ateşi** ve **Meşale Direği** yalnızca görüntüdür (alev; ısı, ışık, odun yok).
- Ayrıca: kıyıda su sıçramaları, beden dili.

## Goblinler

Sayılar `Assets/Data/Goblins/GoblinSettings` içinde. Goblinler normal (yumruklu, `Melee_Red`), meşaleli, dinamitli ve
TNT'li (eski paketin sheet'leri); seviye 1d20 + Zamanın Ağırlığı.
- **Gezgin gruplar** 3 günde bir en yakın oyuncu biriminin 40–70 hücre ötesinde doğar; köyü görünce **baskına** döner.
  **İlk iki mevsim (35 gün) hiç grup ve baskın yok** (`peaceDays`). Bütün goblinlerin canı ve vuruşu **x0.75**
  (`strength`).
- **Kamplar**: Kamp / Oba / Büyük Oba (ev sayısına göre), yalnız bataklıkta ve krallıktan en az 30 hücre uzakta; gözcü
  kuleleri köyün içinde dağınık, güvertelerinde dinamitli goblinler; goblin evi ve gözcü kulesi kırılıp yağmalanır. **Son Yargı** ve
  **Kızıl Gölün Anası** dünyada birer kez.
- **Gifts of the Gods**: 32 Gift (goblin ve koyun taşıyıcıları); kendini göstermez, yalnızca etkisi görünür. Bir Gift kendi
  parşömeninden ya da o Gift'i taşıyan on goblin öldürülünce öğrenilir.
- **Goblin Kartı**: görünen bir goblinde sağ tık → **Goblin kartını aç** (sol tık açmaz); oyun durmaz. Yazılar **Gruk**
  dilindedir; Gruk parşömenleri (10, 11, 12) okundukça katman katman çözülür. Sayılar ve rozetler hep okunur.
- **Yarı Dönüşmüşler**: efendileri ölünce krallığa katılır (Dönüşüm Yarası ile).

## Parşömenler ve Arşiv

- 73 parşömen (`Lore/ScrollDatabase.Data.cs`, belgeden üretildi): ağaç / taş / damarda %0,5, dev kafatasında %50, sağlam
  harabe binasında %20, goblin evinde %15, şefin evinde %50... Her parşömen bir dünyada bir kez çıkar. Bulan köylü envanterine
  koyar; kitaptan **Oku** ile okuma ekranı açılır (oyun durur), etkiler okununca uygulanır.
- **Arşiv** (sağ üst): okunan parşömenler (yeniden okunur, etkisiz), Gift'ler, karşılaşılan goblinler, Evren Bilgisi,
  yaratıklar, işaretlenen yerler ve tüccarlarla itibar.

## Tüccarlar ve ekonomi

- Para **Altın**dır (fırında altın cevherinden). **Gezgin Tüccar** 2d4+3 günde bir sabah gelir, yaya olarak bir gün
  Kale'nin çevresinde dolaşır; üzerine sol tık = **dükkân** (alım, satım, pazarlık: 1d20 + bonus, sabrı tükenirse küser).
- **İtibar** 0–100 (başlangıç 50) fiyatları değiştirir; tam değer yalnızca Arşiv'de.
- **Paralı askerler** tüccarla gelir (3 günlük ücret peşin); **Yoldaki Emanet** (kervan ya da önemli kişiyi korumak);
  **Köle Tüccarları** (3d6+6 gün, sonra 2d6+8 günde bir) ve tek olan **Kızıl Tüccar** zincirli köle kafilesiyle gelir
  (satın alınan köle **Azat Et** ile özgür olur; kölelerin isyanı).

## Özel karakterler ve keşif yerleri

Sayılar `Assets/Data/Special/SpecialSettings` (ve olay takvimi `WorldRules → Event calendar`). Özel varlıkların ve yerlerin
**kitabı** sol tıkla açılır (oyun durur); bazıları için yanında bir köylü olmalıdır.
- **Ozan** (Authority belgesinden eklenen tek karakter): krallık 8 kişiye ulaşınca, bir goblin baskını püskürtülünce ve ruh
  hali üç gün %60'ın üstünde kalınca katılır. Çaldıkça ölmez ve 5 hücre çevresini sakinleştirir; nefesi biter, sessizken
  dinlenir (kitapta **Çal / Sus**).
- **Gülümseyen Şövalye**: düelloya çağırır (kitapta "Düello: köylü", "Reddet", "Pes et"); düellolar izlenir, kırılan
  silahlar yerde kalır.
- **En Eski Masal**: 21. günden sonra bir sabah d20 = 20 ile dünyanın en uzak yerinde belirir; her ölümle güçlenir.
- **Tanrının Merhameti**: Sessizlik, Körlük, Sağırlık (her biri %10 ihtimalle, dünyanın en uzak çeyreğinde).
- **Başıboş Savaşçılar** (altınla 1-7 gün kiralanır), **Göç** (aşağıda), **Kadim Dev Beyaz Koyun**, **Koyunun
  Yakarışı** (Kış'ın gece saatleri).
- **Keşif yerleri**: Gümüş Söğütlü Pınar, Mor Taçlı Ova, Yaşayanların Tepesi, Mühürlü Küpler Vadisi, İlk Ölümün
  Çığlığı (ortasında İlk Sessizlik parşömeni), Ormanın Kavalcısı; ayrıca harabeler (yıkık binalar ve yağmalanan **Harabe** yerleri),
  dev kafatasları, dev kemik yığınları, Gece Kandili tarhları ve Gruk Sözlüğü.

## Placeholder kareleri

Projede görseli olmayan her şey, üstünde **adı her zaman yazan** renkli bir karedir. Kimlik, ad, renk, boyut ve not
`Assets/Data/Visuals/PlaceholderCatalog` asset'indedir. Gerçek görsel geldiğinde o satırın `Sprite`'ı (ve istenirse
animasyon kareleri) atanır: kare ve etiket kaybolur, davranış aynı kalır. Eksik satırlar **Create Default Map Assets** ile
eklenir; Inspector'daki değişiklikler korunur.

**Yaratıklar ve karakterler** (21)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Goblin | `#4C8A3C` | 0,7 × 0,9 | `goblin` | Normal (yumruklu) goblin: yürüme, yumruk, bekleme, ölüm. |
| Yavru Goblin | `#6FAE5A` | 0,45 × 0,55 | `goblin_baby` | Normal goblin x0.55. |
| Oba Başı | `#3E6E2F` | 0,8 × 1,05 | `goblin_camp_chief` | Normal goblin x1.15. |
| Büyük Şef | `#2F5A24` | 0,9 × 1,15 | `goblin_great_chief` | Normal goblin x1.25. |
| Son Yargı | `#5E5A2E` | 1 × 1,3 | `last_judgement` | Normal goblin x1.4, elinde parşömen. |
| Kızıl Gölün Anası | `#8E2A22` | 1 × 1,25 | `mother_red_lake` | Normal goblin, Doyum ile büyür (x2.5'e kadar). |
| Ananın Çocuğu | `#B3412F` | 0,7 × 0,9 | `mother_child` | Normal türden Ananın Çocuğu (kızıl ton). |
| Körlük | `#F7F7F5` | 0,7 × 1 | `mercy_blindness` | Tanrının Merhameti: saf beyaz, kollar açık. |
| Sağırlık | `#D9DDE1` | 0,7 × 1 | `mercy_deafness` | Tanrının Merhameti: saf beyaz, kollar açık. |
| Sessizlik | `#EEF0F2` | 0,7 × 1 | `mercy_silence` | Tanrının Merhameti: saf beyaz, kollar açık. |
| En Eski Masal | `#FAFAFA` | 0,7 × 1 | `oldest_tale` | Saf beyaz Savaşçı. |
| Gezgin Tüccar | `#B08A3E` | 0,7 × 1 | `merchant` | Köylü, hardal-toprak tonu; yaya. |
| Kızıl Tüccar | `#7D1F1F` | 0,7 × 1 | `red_merchant` | Köylü, koyu kızıl; zincirli kafile. |
| Köle | `#B9B4AA` | 0,65 × 0,95 | `convoy_slave` | Kafiledeki soluk köylüler. |
| Yolcu | `#9C8F7A` | 0,7 × 1 | `escort_traveller` | Yoldaki Emanet: kervan ya da önemli kişi. |
| Paralı Asker | `#6E7178` | 0,7 × 1 | `mercenary` | Asker, gri-çelik tonu. |
| Yarı Dönüşmüş | `#7FA36B` | 0,7 × 1 | `half_transformed` | Köylü, yeşilimsi deri; çalışırken alet, saldırırken kılıç. |
| Zincir Muhafızı | `#6E7378` | 0,75 × 1,05 | `chain_guard` | Son Yargı'nın deli mızraklı muhafızı (soluk demir). |
| Gülümseyen Şövalye | `#8A7F72` | 0,75 × 1,05 | `smiling_knight` | Asker, soluk gri-pas tonu; sırtında kırık silahlar. |
| Başıboş Savaşçı | `#A0896B` | 0,7 × 1 | `stray_warrior` | Asker, soluk kahverengi ton (kampta). |

**Elde taşınanlar** (4)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Olta | `#8B5A2B` | 0,12 × 0,6 | `fishing_rod` | Olta ve balık tutma animasyonu. |
| Küçük Arp | `#D4AF37` | 0,3 × 0,35 | `small_harp` | Ozan'ın küçük arpı ve çalma animasyonu. |
| Su Kovası | `#4A90D9` | 0,22 × 0,26 | `hand_bucket` | Köylünün elindeki kova. |

**Eşyalar** (22)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Ekmek | `#D9A05B` | 0,45 × 0,3 | `item_bread` | Standart öğün. |
| Pişmiş Et | `#A0522D` | 0,45 × 0,35 | `item_cooked_meat` | Fırında pişmiş et. |
| Ocak Ustası Eti | `#D98C3A` | 0,45 × 0,35 | `item_hearth_meat` | Pişmiş et + sıcak ton. |
| Çiğ Balık | `#7FA7C9` | 0,5 × 0,25 | `item_raw_fish` | Tutulan balık. |
| Pişmiş Balık | `#C98A5A` | 0,5 × 0,25 | `item_cooked_fish` | Fırında pişmiş balık. |
| Sebze | `#7BB661` | 0,4 × 0,4 | `item_vegetable` | Tarla ve yabani sebze ürünü. |
| Meyve | `#E0703A` | 0,35 × 0,35 | `item_fruit` | Meyve çalısı ürünü. |
| Tahıl | `#E8C95A` | 0,4 × 0,45 | `item_grain` | Tahıl ekini (fırında ekmek olur). |
| Tohum | `#9C7A3C` | 0,3 × 0,25 | `item_seed` | Tarla tohumu. |
| Su Kovası | `#4A90D9` | 0,3 × 0,35 | `item_water_bucket` | Sulama ve yangın söndürme. |
| Kafatası | `#E6DFC8` | 0,4 × 0,35 | `item_skull` | Taşınabilir kafatası (kırılır, Can XP). |
| Altın | `#FFD700` | 0,3 × 0,3 | `item_gold_coin` | Altın para (para birimi). |
| Yıpranmamış Parşömen | `#F3E9D2` | 0,35 × 0,45 | `item_scroll_unworn` | Kağıt 1: yıpranmamış. |
| Yazılı Parşömen | `#E3D3A8` | 0,35 × 0,45 | `item_scroll_written` | Kağıt 2: yazılı. |
| Çok Eski Parşömen | `#BFA77A` | 0,35 × 0,45 | `item_scroll_old` | Kağıt 3: çok eski. |
| Çalışma Nektarı | `#E2A33B` | 0,25 × 0,3 | `item_nectar_work` | Gece Kandili özü. |
| Adım Nektarı | `#7BC67E` | 0,25 × 0,3 | `item_nectar_step` | Gece Kandili özü. |
| Savunma Nektarı | `#8FB3D9` | 0,25 × 0,3 | `item_nectar_defense` | Gece Kandili özü. |
| Saldırı Nektarı | `#D9534F` | 0,25 × 0,3 | `item_nectar_attack` | Gece Kandili özü. |
| Bilgi Nektarı | `#9B7FD1` | 0,25 × 0,3 | `item_nectar_knowledge` | Gece Kandili özü. |

**Binalar** (9)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Kuyu | `#4F6D8C` | 1 × 1 | `bld_well` | Su: yangın söndürme ve sulama. |
| Tarla | `#8B6B3E` | 3 × 3 | `bld_field` | Büyüme evreleri: sürülmüş, filiz, olgun, kurumuş, karlı. |
| Depo | `#8D6E4C` | 2 × 1,6 | `bld_storage` | Erzak ve malzeme deposu. |
| Çit | `#A0784A` | 1 × 0,7 | `bld_fence` | Herkesi durdurur; koyun ağılı. |
| Kapı | `#C49A5A` | 1 × 0,8 | `bld_gate` | Köylüler geçer, hayvanlar geçemez. |
| Kamp Ateşi | `#C8602A` | 0,9 × 0,5 | `bld_campfire` | Kamp ateşi (görüntü). |
| Meşale Direği | `#6B4A2A` | 0,25 × 1,4 | `bld_torch_pole` | Meşale direği (görüntü). |
| Fırın | `#B5651D` | 2 × 1,8 | `bld_bakery` | Ekmek, pişmiş et ve balık, altın eritme; içi ısı kaynağı. |
| Ağ | `#7A8A9A` | 0,9 × 0,5 | `bld_net` | Ağ ve Kanca (Balıkçılık 20). |

**Doğa, yerler ve nesneler** (27)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Çadır | `#8B7355` | 1,6 × 1,2 | `stray_tent` | Başıboş savaşçıların çadırı. |
| Goblin Evi | `#5A4A3A` | 2 × 1,6 | `goblin_house` | Çamur ve kemikten ev (yedek: Goblin_House.png koyu kemik tonu). |
| Gözcü Kulesi | `#5A4A3A` | 1,2 × 2,6 | `goblin_tower` | Ağaç gövdesi gözcü kulesi, tepesinde küçük ateş. |
| Yanık Halka | `#2E2A26` | 3 × 0,3 | `burnt_ring` | Yok edilen obanın kalıntısı. |
| Kızıl Göl | `#7A1E1E` | 6 × 1 | `red_lake` | Bataklığın ortasında kan rengi su. |
| Yankı | `#6A6A7A` | 1 × 1 | `scream_echo` | İlk Ölümün Çığlığı işareti. |
| Gece Kandili | `#E2A33B` | 0,35 × 0,5 | `lantern_work` | Çiçek 1 (Çalışma özü rengi). |
| Gece Kandili | `#7BC67E` | 0,35 × 0,5 | `lantern_step` | Çiçek 2 (Adım özü rengi). |
| Gece Kandili | `#8FB3D9` | 0,35 × 0,5 | `lantern_defense` | Çiçek 3 (Savunma özü rengi). |
| Gece Kandili | `#D9534F` | 0,35 × 0,5 | `lantern_attack` | Çiçek 4 (Saldırı özü rengi). |
| Gece Kandili | `#9B7FD1` | 0,35 × 0,5 | `lantern_knowledge` | Çiçek 5 (Bilgi özü rengi). |
| Meyve | `#E0703A` | 0,25 × 0,25 | `fruit_on_bush` | Olgun meyve çalısının meyveleri. |
| Dev Kafatası | `#E6DFC8` | 3 × 2,6 | `giant_skull` | 8-10 köylü boyunda kafatası (taşınamaz). |
| Mühürlü Küp | `#4A3A2A` | 0,7 × 0,9 | `sealed_jar` | Ağzı katranlı koyu toprak küp. |
| Gümüş Söğütlü Pınar | `#C7CED6` | 3 × 3 | `silver_willow_spring` | Keşif bölgesi. |
| Yaşayanların Tepesi | `#5E7A4A` | 6 × 4 | `hill_of_the_living` | Sarmaşıklı, nefes alan tepe. |
| Tahıl Ekini | `#6FA35A` | 2,6 × 0,9 | `crop_grain` | Tarladaki tahıl: filiz, büyüyen, olgun (altın), kurumuş, karlı. |
| Sebze Ekini | `#4F8F3A` | 2,6 × 0,7 | `crop_vegetable` | Tarladaki sebze: filiz, büyüyen, olgun, kurumuş, karlı. |
| Dev Kemik Yığını | `#E3DCC6` | 2,4 × 1,2 | `giant_bone_pile` | Taşınamaz; yerinde kırılır. |
| Kırık Silah | `#7A776E` | 0,15 × 0,7 | `broken_weapon` | Düello yerinde toprağa eğik saplanmış kırık silah. |
| Mezar Toprağı | `#4E3B2C` | 0,8 × 0,25 | `grave_soil` | Kırılan küpten dökülen toprak. |
| Harabe | `#9A968E` | 2 × 1,8 | `ruin_building` | Terk edilmiş krallığın yıkık binası (yedek: bina asset'i soluk gri). |

**Konuşma balonu simgeleri** (21)

| Etiket | Renk | Boyut (hücre) | Kimlik | Ne için |
|---|---|---|---|---|
| Kitap | `#8B5A2B` | 0,22 × 0,22 | `sym_book` | Balon simgesi. |
| Ampul | `#FFE066` | 0,22 × 0,22 | `sym_bulb` | Balon simgesi. |
| Yukarı Ok | `#6FCF6F` | 0,22 × 0,22 | `sym_up_arrow` | Balon simgesi. |
| Yıldız | `#FFD700` | 0,22 × 0,22 | `sym_star` | Balon simgesi. |
| Kalem | `#3A3A3A` | 0,22 × 0,22 | `sym_pen` | Balon simgesi. |
| Gülen Yüz | `#FFD24D` | 0,22 × 0,22 | `sym_smile` | Balon simgesi. |
| Kara Bulut | `#4A4A5A` | 0,22 × 0,22 | `sym_dark_cloud` | Balon simgesi. |
| Tik | `#3FAF4F` | 0,22 × 0,22 | `sym_check` | Balon simgesi. |
| Zzz | `#7F8FBF` | 0,22 × 0,22 | `sym_zzz` | Balon simgesi. |
| Ünlem | `#E53935` | 0,22 × 0,22 | `sym_exclamation` | Balon simgesi. |
| Kalp | `#E0436B` | 0,22 × 0,22 | `sym_heart` | Balon simgesi. |
| Kırık Kalp | `#9E2F4A` | 0,22 × 0,22 | `sym_broken_heart` | Balon simgesi. |
| Çapraz Kılıçlar | `#9E9E9E` | 0,22 × 0,22 | `sym_crossed_swords` | Balon simgesi. |
| Nota | `#6A5ACD` | 0,22 × 0,22 | `sym_note` | Balon simgesi. |
| Altın Para | `#FFD700` | 0,22 × 0,22 | `sym_coin` | Balon simgesi. |
| Kızgın Yüz | `#D84315` | 0,22 × 0,22 | `sym_angry` | Balon simgesi. |
| Soru İşareti | `#5C6BC0` | 0,22 × 0,22 | `sym_question` | Balon simgesi. |
| Çarpı | `#7C8463` | 0,22 × 0,22 | `sym_cross` | Balon simgesi (bozuk yemek). |

## Belgelerden ayrıldığım yerler ve kararlar

Belgelerdeki sayılar esas alındı; oyunun gerçek ölçeğiyle çakışan yerlerde aşağıdakileri değiştirdim. Hepsi Inspector'dan
belgedeki değere çevrilebilir.
- **Kadim Dev Beyaz Koyun**: görsel boyu x6 (belge x20; harita ölçeğinde x20 ekranı kaplıyor).
- **Bina canları**: mevcut binaların canları (Kale 2000 ...) inşaat ve vuruş ölçeğiyle uyumlu kalsın diye korundu; Kukla
  belgedeki 10d10+45'i kullanır. Yeni placeholder binaların canları aynı ölçekte seçildi.
- **Fırın tarifleri** toplu yapılır (3 tahıl + 3 odun → 3 ekmek gibi); döngü başına 3 odun (Ateş Bekçisi 2) kuralı böyle
  karşılanır. Altın eritme: 1 cevher + 3 odun → 1 Altın.
- **Gülümseyen Şövalye** düellocunun silahıyla dövüşür ve ölmez: ölümcül darbede pes eder (düello kazanılmış sayılır).
  Başka biri araya girerse düello bozulur ve gider.
- **Sağırlık**: oyuncunun saldırı emri, alanda 3 darbe biriktirince tükenir. Emri olmayan birim her dalgada d6 atar: 1–3
  rastgele yürür, 4–5 iki saniye takılır, 6 Sağırlık'a saldırır.
- **Göç** (belgede sayı yoktu, benim kuralım): 2d6+4 günde bir bakılır; evde boş yatak varsa, köyün ruh hali ortalaması
  tavanların %50'sinin üstündeyse ve goblin baskını yoksa 1d2 göçmen gelir.
- **Harabeler**: yıkık olanlar gerçek bina (onarılınca krallığın olur; onarım bedeli normal onarımdır, %50 uygulanmadı);
  sağlam olanlar bina değil, bir kez yağmalanan **Harabe** yeridir (%20 parşömen).
- **Meyve çalıları**: Çalı 1 ve Çalı 3. Balkabağı ve kırmızı mantar yabani sebzedir.
- **Başıboş savaşçılar** katılınca asker sayılır (askerlerin açlık kuralı onlara da uygulanır).
- **Yaşayanların Tepesi** kitabı açılan, vurulabilen bir nesnedir (vurulunca herkes 5 sn sersemler). Mühürlü Küpler
  yalnız hikâyede: haritada küp yok (kon18).
- **Tek tohum**: "Tohum" hem tahıl hem sebze tarlasına ekilir (tarla başına seçilir).
- **Kışla** (Archery.png) eğitim vermez: teçhizat kuşanma yeridir; bütün eğitimler Okul'dadır.
- **Pazar yeri yok**: tüccarlar Kale'nin çevresinde dolaşır. **Ahır yok**: koyunlar Çit + Kapı ağıllarında tutulur.
- Rakip krallıklar ve sesler sonraya bırakıldı.

## Haritayı ayarlamak

Neredeyse her şey Inspector'dan değiştirilebilir:

| Nerede | Ne var |
|---|---|
| `Assets/Data/World/MapGenerationSettings` | Boyut (1800x800), seed, kara oranı (%40), kıyı şekli, göller, nehirler, göletler, biyom yerleşimi, biyomlar arası objeler (altın madeni, kafatası + kemik, sudaki taşlar), başlangıç alanı |
| `Assets/Data/World/Biomes/*` | Her biyomun zemin tile'ları, hareket hızı (bataklık x0.25), haritadaki payı ve bölge sayısı, referans haritada nasıl yerleşeceği (`Reference Placement`), komşu kuralları, içindeki su, spawn kuralları |
| `Assets/Data/World/Spawnables/*` | Her objenin sprite'ları (ya da placeholder kimliği), kapladığı hücreler, **can zarı**, verdiği kaynak, yanıcılık, ağacın kütüğü, yiyeceklerin tokluğu ve tazeliği |
| `Assets/Data/World/MovementSettings` | Su kuralları (karadan itibaren ilk **5 su hücresinde** x0.5), etkileşim yarıçapı, saydamlık |
| `Assets/Data/World/WorldRules` | Takvim, gün evreleri (yalnız ad), yangın, bozulma, tarım, olay takvimi, göç |
| `Assets/Data/Goblins/GoblinSettings` | Goblin türleri, seviye, davranış, gruplar, kamplar, Son Yargı, Ana, kart |
| `Assets/Data/Special/SpecialSettings` | Gülümseyen Şövalye, Tanrının Merhameti, başıboş savaşçılar, dev koyun, keşif yerleri, yeni dünyanın yer sayıları |
| `Assets/Data/Visuals/PlaceholderCatalog`, `EffectLibrary` | Placeholder kareleri; efekt sheet'leri |

Her spawn kuralının **Placement** bölümünde: yoğunluk (1000 hücre başına) veya sabit sayı, **toplam min-max sınırı**
(`Limit Count` / `Count Limit`), **hiç çıkmama ihtimali** (`Absent Chance`), haritadan haritaya miktar farkı
(`Amount Variation`), **küme boyutu** (`Cluster Size` min-max) ve küme yarıçapı. Örn. balkabağı: Grass2 + Grass3'te,
tüm haritada 150-300 adet, 1-4'lük kümeler.

Notlar:
- Bataklık ağaçları şimdilik mevcut ağaçlarla yoğun şekilde dolduruluyor; bataklık ağacı asset'i gelince `Swamp` biyomundaki
  "Swamp Trees" kuralının varyantları değiştirilecek.
- Kemiklerin yanında çıkan kafatası kuralı kapalı; taşınabilir Kafatası ve dev kafatasları dünyanın yerleriyle gelir. Eski
  "Skull" objesi aslında bir tabela (`Signpost`, "Kafatası Tabelası") — haritada doğmuyor, sadece developer araçlarıyla konabiliyor.

Ayar değişiklikleri orijinal haritayı değiştirmez: yeni ayarları haritada görmek için **Bake Original Map** gerekir.

**World** objesindeki **MapGenerator** Inspector'ında:
- **Preview Layout**: sadece arazi + biyomları hızlıca hesaplar, resmini ve istatistikleri (kara %, her biyomun %'si ve bölge sayısı) gösterir.
- **Preview New Seed** → beğenince **Use Seed** ile seed'i ayarlara yaz, sonra **Bake Original Map**.
- **Build In Scene / Clear**: haritayı (orijinal + düzenlenmiş dosya) editörde gösterir / siler.

## Kontroller

- **WASD / ok tuşları**: kamera, **Shift**: hızlı, **fare tekerleği**: zoom (imlece doğru), **orta tuş sürükle**: kaydır
- **Sol tık / sürükle**: seç, **Shift**: seçime ekle, **sağ tık**: yürüt (objeye sağ tık: eylem menüsü; düşmana sağ tık:
  saldır). Birimler ızgara üzerinde yol bulur (engellerin, suyun ve sisin çevresinden dolaşır); seçili birimin hedefi gösterilir.
- **Sol tık** tüccar / özel varlık / keşif yeri: dükkân / kitap. **Sağ tık** goblin: menüden Goblin kartını aç.
- **1 / 2 / 3 / 4**: hız x1 / x2 / x10 / x24, **Boşluk**: duraklat / devam (okuma ekranı açıkken Boşluk ekranı kapatır).
- **B**: İnşa menüsü, **Esc / sağ tık**: yerleştirmeyi iptal, **Esc**: açık pencereyi kapat.
- **F1**: Geliştirici / Default mod (editörde ve development build'de).
- Geliştirici modunda **F2**: Geliştirici Araçları paneli (geliştirici modunda inşa bedava, objeler iç içe geçebilir; fare
  panelin üzerindeyken harita zoom olmaz). Fare bir panelin / düğmenin üzerindeyken araçlar haritaya bir şey yapmaz:
  - **Seç**: seçim Default moddaki gibi; **Del** seçilenleri siler, sağ tık menüsünde Yok et / Taşı (Geliştirici).
  - **Vur**, **Yok et** (tık veya **basılı tutup sürükle** = fırça ile sil), **Yerleştir** (liste alfabetik; seçilen objenin
    yarı saydam kopyası fareyi izler; tık veya sürükle = fırça ile boya). Ganimetler iç içe binmez, **yığınlanır**. Bir fırça
    darbesi tek geri alma adımıdır.
  - **Köylüler**: meslek seç (Köylü, Kılıç Askeri, Mızrak Askeri, Okçu, Rahip), haritaya tıkla = o meslekte yeni
    karakter (statları zarla).
  - **Taşı**: objeye tık veya **sürükleyerek kutu içine al**, sonra yeni yerine tıkla (grup düzeni korunur).
  - Kısayollar: **Ctrl + sol tık** vur, **Ctrl + sağ tık** yok et, **sağ tık / Esc** aracı bırak.
  - **Geri al / Yinele / Haritayı orijinale döndür / Kayıt klasörünü aç / Yeni oyun başlat** (yukarıda).

`Assets/Tiny Swords Old/Deco` görselleri gerçek adlarıyla: Mushroom_Red_Small/Medium/Big, Rock, Rock_old1/2,
Bush_Green_Small/Medium/Big, Grass_Green_Small/Big, Pumpkin_Small/Big, Bone1/2, Signpost1/2, Scarecrow
(**Create Default Map Assets** eski 01..18 adlarını otomatik değiştirir).

## Kod yapısı (`Assets/Scripts`)

- `World/Generation`: Unity'den bağımsız, deterministik harita üretim çekirdeği. Sıralı pass'ler:
  Referans harita: `ReferenceTerrainPass → LakePass → DrainagePass → RiverPass → BiomeLayoutPass → WetlandPass → LandBalancePass`
  (procedural modda ilk adım `LandmassPass`). `Reference/AzgaarMapParser` .map dosyasını okur.
  Yeni bir adım eklemek için `MapGenerationPass`'ten türetip pipeline'a ekleyin. `ObjectPlacementPlanner` objelerin yerini seçer.
- `World/Persistence`: `MapSnapshot` (donmuş harita verisi), `MapChangeHistory` (değişiklikleri kaydeder, geri al / yinele,
  düzenlenmiş haritayı yükler), `EditedMapFile` (JSON dosyası). Objeleri değiştiren her sistem (`WorldObject` /
  `ResourceNode` olayları üzerinden) otomatik kaydedilir.
- `World/Data`: ScriptableObject'ler (`MapGenerationSettings`, `OriginalMapAsset`, `BiomeDefinition`, `SpawnableDefinition`,
  `BuildingDefinition`, `GroundTileSet`, `GameplaySettings`) ve spawn kuralları.
- `World/Runtime`: `MapGenerator`, `TilemapPainter`, `MapObjectSpawner`, `MapPreviewTexture`.
- `World/Buildings`: `Building` (taslak / inşaat / tam / yıkık evreleri, tamir, hasar, içeridekiler, kule, envanter, fırın,
  maden, renk), `BridgeRules`, `BuildingInventory`, `GameClock`, `SmokeEmitter`; `Features`: binaya takılan davranışlar
  (`FieldPlot` tarla, `FencePiece` çit / kapı, `FuelFire` kamp ateşi / meşale direği alevi, `BakeryFire` fırın).
- `World/Objects`: `WorldObject → ResourceNode → TreeResource / StumpObject / GoldMineResource / Building`, `DecorationObject`.
- `World/Fire`, `World/Nature`, `World/Features`: yangın (`FireSystem`), bozulma (`Spoilage`), toplanabilirler
  (`Gatherable`), kemikler (`Bones`), Gece Kandili (`NightLantern`), dünyanın adlı yerleri (`WorldFeatures`).
- `Core`: `GameModeManager` (Developer / Default mod), `Dice` / `DiceSpec`, `GameCalendar`, `TimeControl` (hız, duraklatma),
  `WorldRules`, `Tr` (Türkçe adlar).
- `Game`: `GameSystems` (bütün sistemleri başlatır), `GameSession` (renk, dünya seed'i, sayaçlar), `PlayerColor`,
  `EventCalendar`, `WorldFeatureGenerator` (yeni dünyanın yerleri).
- `Characters`: `Villager` (+ `Combat`, `Feedback`, `Life`, `Progress` parçaları), `StatBlock`, `StatSettings`,
  `CharacterSettings`, `StatEffects`, `Milestones`, `CombatRules` (d20 + isabet ≥ AC, kritik, kurtulma zarları), `Mood`,
  `Titles`, `Graveyard`, `JournalLines`, `WorkRewards`, `CharacterBrain` (rutin), `WorkGivers`, `TrainingService` (okul),
  `Designations`, `CharacterSave`, `StartingPartySpawner` (+ `StatRoller`), `DevNumbers`.
- `Goblins`: `Goblin` (+ `Movement`), `GoblinBrain`, `GoblinDirector`, `GoblinCamps`, `Bosses`, `Gifts` / `GiftEffects` /
  `SheepGifts`, `GrukCipher`, `GoblinConversions`, `Explosions`, `GoblinNoGo`, `GoblinSettings`.
- `Lore`: `ScrollDatabase` (+ `.Data`), `LoreDatabase.Data`, `Archive`, `ScrollDrops` (+ `ScrollObject`), `ScrollEffects`.
- `Economy`: `Merchants`, `Reputation`, `Mercenaries`, `RoadsideTrust`, `RedMerchant`.
- `Special`: `Ozan`, `SpecialBeing`, `SmilingKnight`, `OldestTale`, `MercyBeings`, `StrayWarriors`, `Migration`,
  `SpecialSheep`, `Zones`, `BookSubjects`, `SpecialSettings`.
- `Visuals`: `PlaceholderCatalog` / `PlaceholderVisual`, `Effects`, `FogOfWar`, `BodyLanguage`, `SpeechBubbles`
  (+ `SpeechBubbleArt`), `HandItem`, `TorchLight` (+ `HeldTorch`), `ShoreLife`, `ScreenShake`, `WorldText`.
- `Animals`: `Sheep`, `SheepHerds`. `Map`: `MapData`, `MapSorting`. `World/Navigation`: `GridPathfinder` (A*, adım adım)
  ve `PathService` (her karede sınırlı arama).
- `Units`: hareket, seçim, yol göstergesi, `BodySpacing` (üst üste binmeme), `LootCarrier`, `NpcFigure`, `StatusEffects`,
  `Combat`, `Units/Jobs` (vuruş,
  inşa, saldırı + ok, binaya girme, taşıma, rutin işleri, `WorldJobs`: sulama, söndürme, odun koyma, kuşanma, balık...).
- `Interaction`: eylem menüsü (`ObjectCommandController`), `BuildMenuController`, `BuildingWindows`, `CharacterWindows`
  (liste, kitap, Gün Planı, İşler, Okul), `Hud`, `NewGameFlow`, `BookSetup`, `SpecialBookWindow`, `GoblinCardWindow`,
  `LoreWindows` (okuma ekranı, Arşiv), `ShopWindow`, `PaperUi`, `DevInteractionController`. `Camera`: RTS kamera.
  `Editor`: menüler, varsayılan asset kurucu (`DefaultMapAssetsBuilder` + `.Kon15` ... `.Kon21`; yeni sürümde kendiliğinden
  çalışır), MapGenerator Inspector'ı.

Kodlar ve yorumlar İngilizce, oyundaki yazılar Türkçe yazılır.

## Çalışma düzeni

- Çalışmaya başlamadan önce: `git pull`
- Her iş için ayrı branch açın, bitince GitHub'da Pull Request ile `main`'e birleştirin.
- **Aynı sahneyi (.unity) veya prefab'ı aynı anda iki kişi düzenlemesin**; Unity sahne dosyalarında
  çakışma çözmek çok zordur. Kim hangi sahnede çalışıyorsa önceden haber versin.
