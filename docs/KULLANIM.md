# Kullanım kılavuzu

Roller: Öğrenci, Öğretim Elemanı, Bölüm Başkanı, Bölüm Başkan Yardımcısı ve Fakülte Sekreteri. Öğrenciden sorumlu öğretim elemanı ekranlarda "sorumlu personel" olarak geçer. Her kullanıcı yalnızca kendi rolünün işlemlerini yapabilir; kapsam dışı kayıtlar hiç görünmez.
Uç noktaların listesi için [API.md](API.md) dosyasına bakın.

## Ortak işlemler

- Giriş sayfasında iki sekme vardır: **Öğrenci** ve **Personel**. Fakülte sekreteri, bölüm başkanı ve sorumlu personel aynı Personel sekmesinden kendi kurumsal e-postası ve şifresiyle girer; rolü hesabından belirlenir.
- **Rol değiştirme:** Bölüm başkanı ve başkan yardımcısı sağ üstteki kullanıcı menüsünden "Rol değiştir" ile öğretim elemanı görünümüne geçer ve geri döner. Başkan rolünde bölümün tamamını, öğretim elemanı rolünde yalnızca kendi öğrencilerini görür.
- Üst çubuktaki **bildirim kutusu** (zil) izin kullanımı ve iadesi, plan düzenleme talebi ve düzeltmesi gibi olayları gösterir.
- **Program dönemleri:** Her yıl yeni dönem başlatılır. Bütün roller üst çubuktan ya da ana sayfadan geçmiş bir dönemi seçerek o yılın kayıtlarını aynen görür; geçmiş dönemde değişiklik yapılamaz. Öğrenci yalnızca kayıtlı olduğu dönemleri ve kendi kayıtlarını görür.
- **Kayıt olma yoktur.** Bilgiler, fakültede İŞKUR kapsamında çalışan öğrenciler için bilgi işlemden alınır:
  - Öğrenci, **öğrenci e-postası ve OBİS şifresiyle** giriş yapar. Öğrenci hesabını Fakülte Sekreteri "Öğrenciler > Öğrenci ekle" ile açar. OBİS şifresi bu sistemde değiştirilmez; OBİS'te değişirse sekreter öğrencinin sayfasından yeni şifreyi girer.
  - Personel **kurumsal e-postası ve şifresiyle** giriş yapar. Personel hesabını Fakülte Sekreteri "Tanımlar ve Hesaplar > Personel hesapları" ile açar. Personel şifresini kendisi değiştirir; unutursa "Şifremi unuttum" ile sıfırlama bağlantısı alır.
- Hiçbir kayıt silinmez. Yanlış girilen kayıt gerekçeyle geri alınır veya iptal edilir; geçmiş korunur.
- Önemli işlemler denetim kaydına yazılır. Kayıtlarda kişisel veri tutulmaz.

## Öğrenci

1. **Profil ve IBAN:** Telefon ve IBAN kendi ekranından güncellenir. IBAN öğrencinin kendisine ait olmalıdır: hesap sahibi adı soyadı kayıtlı adla aynı yazılır ve "Bu IBAN bana aittir" onaylanır. Yalnızca şubesi olan bankaların hesapları kabul edilir; Enpara, Colendi, Hayat Finans gibi şubesiz dijital bankalar ve Papara gibi elektronik para hesapları reddedilir.
2. **Ders programı:** Dersli günler işaretlenir ve her gün için öğleden önce, öğleden sonra ya da tam gün seçilir. Her öğrencinin dersi olduğundan en az bir ders günü zorunludur; ders programı kaydedilmeden çalışma günü seçilemez. Dönemde bir kez kaydetmek yeterlidir; program değişirse güncellenebilir. IBAN kaydedilmeden ders günü ve plan kaydedilemez.
3. **Aylık plan:**
   - Her hafta 1–3 gün, ayda en fazla 14 gün seçilir. Hafta, perşembe gününün düştüğü aya sayılır; sınav dönemi haftalarında en az gün şartı aranmaz.
   - **Tam gün dersi olan gün çalışma günü olarak seçilemez.**
   - Renkler: yarım gün dersli günü seçerseniz **sarı**, boş (dersi olmayan) günü seçerseniz **yeşil** görünür. Aynı hafta içinde tamamen boş bir gün varken yarım gün dersli günü seçtiyseniz, seçmediğiniz boş gün **kırmızı** yanar. Hafta sonu, tatil ve tam gün dersli günler de kırmızıdır ve seçilemez.
   - Üniversite hayatı boyunca en fazla **140 iş günü** çalışılabilir. Çalışılan ve kalan gün plan ekranında ve profilde görünür; sınırı aşan plan kaydedilmez.
   - Plan önce **taslak** olarak kaydedilebilir, ayın 5'ine kadar **gönderilir**. Planlar onaylanmaz: sekreter reddetmezse gönderilen plan, ayı başlayınca kendiliğinden geçerli olur. Taslak plan izin ve devam için geçerli değildir.
   - Fakülte sekreteri ayı başlamamış planı notla **reddedebilir**: plan geçersiz olur, o aydaki izinler iade edilir; öğrenci planı düzenleyip ayın 5'ine kadar yeniden gönderir.
   - Süren ayın planı için notla **düzenleme isteyebilir**: öğrenci notu görür, planı düzenleyip **yeniden gönderir** (son tarih geçmiş olsa da). Yeniden gönderilene kadar mevcut plan geçerlidir. Sekreter planı notla **düzeltebilir** de; plandan çıkarılan günlerdeki izinler iptal edilir ve hak iade edilir. Plan geçmişi (her gönderim, talep ve düzeltme) saklanır.
4. **İzin:**
   - İzin sayfasında o ayın çalışma takvimi açılır. Yalnızca **gönderilmiş plandaki çalışma günleri** seçilebilir; çalışma günü olmayan ve geçmiş günler seçilemez.
   - **İzin gerekçesi** listeden seçilir (kişisel mazeret, sağlık, ailevi, resmî işlem, sınav, diğer); serbest açıklama yazılmaz.
   - İzin **onay beklemez**: "İzin Al" denince hemen geçerli olur; sorumlu personel (yoksa bölüm başkanı) bildirim alır.
   - **Son ay kuralı:** Program bitiş tarihinin bulunduğu ayda izin hakkının tamamı kullanılamaz; ayarlanan asgari bakiye (varsayılan 1 gün) kalmalıdır.
   - Ayda en az bir gün çalışmak zorunludur; ayın bütün çalışma günleri için izin alınamaz.
   - Tek bir izin hakkı vardır (varsayılan yılda 10 gün); izinler ve devamsızlıklar aynı haktan düşer. Hak bitince kalan 0'dır, eksiye düşmez. Gelecekteki bir izin öğrenci tarafından iptal edilebilir.
5. **Devam:** Fakültedeki monitörde sabah mesai başlangıcında ve akşam mesai bitişinde karekod gösterilir; telefonla okutulur: kamera açılarak ya da karekodun fotoğrafı çekilerek. Okutulamazsa karekodun altındaki 6 haneli kod yazılır. Karekod 30 saniyede bir değişir. **Yalnızca çalışma günü olan günlerde** okutulabilir; plan dışı günde, izinliyken veya saat dışında okutma reddedilir ve sebebi yazılır.
6. **Karşılaştırma ve saatler:** Planlanan ve gerçekleşen günler, çalışma saati ve kalan izin hakkı görünür.
7. **Görevler:** Sorumlu personelin verdiği görevler ve notlar izlenir.

## Öğretim elemanı (sorumlu personel)

- Kendi öğrencilerinin planlarını, devamlarını, izinlerini ve çalışma saatlerini görür; izinleri görür ama onaylamaz (izin onay gerektirmez).
- **Kim ne zaman çalışıyor:** Öğrencilerinin hangi gün çalıştığını günlere göre görür.
- Görev verir, değerlendirme yazar, bölüm başkanına devamsızlık bildirimi gönderir.

## Bölüm başkanı ve başkan yardımcısı

- Bölümündeki tüm öğrencileri, planları, devamları, izinleri ve devamsızlıkları görür.
- **Sorumlu personel atama:** Öğrenci listesinde birden çok öğrenciyi işaretleyip tek işlemde, sorumlu personelin **sicil numarasıyla** atar. Önceki atama geçmişte kalır.
- **Kim ne zaman çalışıyor:** Günlere göre çalışanları ve **geçmiş yıllarda** (ör. 2025) çalışanları görür.
- Çalışılan ve kalan iş günü (140 gün) bilgisini öğrenci sayfasında görür.
- Karekod ekranı ve oturumları yalnızca fakülte sekreteri tarafından yönetilir.

## Fakülte Sekreteri

Fakültedeki tüm kayıtları görür ve düzenler (süper yetkili).

- **Öğrenci listesi:** Yeni dönem açılırken ya da "Öğrenciler > Listeden ekle" ile İŞKUR'da çalışacak öğrencilerin Excel/CSV listesi yüklenir. Ad soyad, öğrenci no ve bölüm sütunları gerekir; T.C. kimlik no ve telefon varsa okunur. Bölümler eşleştirilir, eksikler ekranda tamamlanır, öğrenciler bölümlerine eklenir. Yeni hesapların ilk şifreleri bir kez indirilen dosyadadır; önceki dönemde çalışan öğrencinin hesabı korunur. Çalışma birimi sonra toplu atanır. Tek öğrenci için "Tek öğrenci ekle" kullanılır.
- **Öğrenci bilgileri:** Ad, numara, T.C. kimlik no, bölüm, öğrenim, kayıt yılı, telefon ve IBAN'ı öğrenci kendi profilinden günceller; hangi bilginin değiştiği sekretere bildirim olarak gelir. Bölüm değişirse sorumlu personel ataması kapanır, sekreter yeniden atar. Sekreter yalnızca giriş yapamayan öğrenciye "Yeni giriş şifresi ver" ile şifre verir.
- **İmza çizelgesi:** Fakülte dışı birim (Tanımlar > Çalışma birimleri'nde işaretlenir) ve ay seçilince birimin öğrencileri listelenir, "İmza listesini indir" ile Excel alınır. Günler öğrencinin planından gelir: çalışma günleri boş, diğer günler taralıdır. İmzalı liste dönünce "İmzaları işle" ile bugüne kadarki çalışma günleri topluca saat ve ödemeye yazılır. İmzası eksik gün önce Devamsızlık sayfasına girilir; o gün işlenmez.
- **Ana sayfa:** Bugün çalışan öğrenciler (hafta sonu ve tatilde sıradaki çalışma günü, arşivde dönemin son çalışma günü), hızlı duyuru formu, bekleyen plan işlemleri, son alınan izinler. Dönem geçişi ve "Yeni dönem aç" üst çubuktaki dönem menüsündedir.
- **Görev verme:** Öğrenci kutusuna tıklayınca liste açılır; birden çok öğrenci ya da "Tümünü seç" ile hepsi seçilip aynı görev tek seferde verilir.
- **Bölüm yönetimi:** "Tanımlar ve Hesaplar > Bölüm yönetimi" sekmesinden her bölümün başkanını ve yardımcılarını belirler.
- **Duyurular:** "Duyurular" sayfasından ya da ana sayfadan duyuru yayımlar. Kime (herkes / öğrenciler / personel) ve kapsam (tüm fakülte ya da seçili bölüm ve çalışma birimleri) seçilir. Duyuru alıcıların bildirim kutusuna düşer, ana sayfalarında ve Duyurular sayfasında görünür.
- **IBAN:** Personel ekranlarında (sorumlu personel, bölüm başkanı ve sekreter) IBAN kısıtlı gösterilir (TR40••••01). Tam IBAN yalnızca sekreterin indirdiği Excel/CSV dökümünde yer alır.
- **Program dönemleri:** Dönemler akademik yıldır (ör. 2026-2027, eylül–haziran). "Tanımlar ve Hesaplar > Program dönemleri" sekmesinden yeni dönemi başlatır; etkin dönem 2026-2027 ise varsayılan olarak 2027-2028 dönemi (1 Eylül – 30 Haziran) gelir. Personel, bölüm, birim, tatil ve ayarlar aynen kalır; öğrenciler ve tüm işlemler yeni dönemde sıfırdan başlar. Önceki dönem silinmez, arşive geçer.
- **Personel hesapları:** Personel açar (kurumsal e-posta ile giriş), düzenler, pasif yapar.
- **Toplu atama:** Öğrenciler ekranında bölüm seçince o bölümün öğrencileri listelenir; birden çok öğrenci işaretlenip tek işlemde çalışma birimine ve/veya sorumlu personele (sicil no ile) atanır.
- **Çalışma planları:** Gönderilen planları izler; başlamamış ayın planını notla reddeder, süren ay için notla düzenleme ister ya da planı takvim üzerinde notla düzeltir. Plan geçmişini görür. Geçmişe yönelik düzeltme yapılamaz: geçmiş ayların planları yalnızca görüntülenir, içinde bulunulan ayda da bugünden önceki günler değiştirilemez.
- **İzin:** İzinleri onaylamaz; tüm izinleri ve ana sayfadaki "İzin bildirimleri"ni izler, gerektiğinde bir izni gerekçesiz ya da notla **iptal eder**. Genel izin hakkını ve son ay kuralını ayarlardan, öğrenciye özel toplam izin gün sayısını öğrencinin İzin sekmesinden **gerekçeyle** belirler (önceki/yeni değer ve gerekçe geçmişte görünür).
- **Mesai karekod ekranı:** Sabah ve akşam karekod saatlerini belirler. Monitörde bu ekran açık bırakılır; saat aralığı içinde karekod kendiliğinden görünür ve 30 saniyede bir değişir. Karekodun altında bilgisayardan giriş için 6 haneli bir kod da gösterilir (karekodla birlikte yenilenir); öğrenci bilgisayardan "Karekod ile Devam > Bilgisayardan giriş" alanına bu kodu yazar.
- **Kim ne zaman çalışıyor:** Sayfanın üstünde bugün çalışan öğrenciler (geldi / bekleniyor / izinli sayılarıyla) öne çıkar; altında önümüzdeki günler, istenirse geçmiş günler listelenir. "Dönemlere göre" sekmesi seçilen akademik yılda çalışanları gösterir.
- **Kim ne zaman çalışıyor:** Günlere ve yıllara göre çalışan öğrenciler.
- **Raporlar:** **Ödeme özeti** (T.C. kimlik no, öğrenci no, ad soyad, telefon, IBAN, çalışma saati, ödenecek tutar), **çalışma tarihleri** (öğrenci başına tek satır, ayın günleri yan yana: 1 çalıştı, 0 çalışmadı), **detaylı puantaj** (1 çalıştı, İ izinli, G gelmedi), ay sonu icmali, aylık/yıllık çalışma, izin ve devamsızlık; Excel ve CSV olarak indirilir. Günlük ücret "Program dönemleri" sekmesinden değiştirilir.
- **Devamsızlık, ilişik kesme, denetim kayıtları:** Önceki gibi.

## Sık karşılaşılan durumlar

| Durum | Ne yapılır |
|---|---|
| Öğrenci giriş yapamıyor | Öğrenci e-postası ve OBİS şifresiyle girmeli. OBİS şifresi değiştiyse sekreter yeni şifreyi öğrencinin sayfasından girer. |
| Personel giriş yapamıyor | Sicil numarasıyla girmeli; şifreyi unuttuysa "Şifremi unuttum". "Hesabınız aktif değil" yazıyorsa sekreter hesabı aktif yapar. |
| Öğrenci bir günü seçemiyor | Tam gün dersli gün, hafta sonu veya tatil seçilemez. 140 iş günü sınırı dolmuş olabilir. |
| İzin alınamıyor | O ay için gönderilmiş plan olmalı; yalnızca çalışma günleri seçilir; ayın tüm çalışma günleri izinle kapatılamaz; izin hakkı yetmiyor olabilir. |
| Karekod reddedildi | Bugün onaylı planda çalışma günü olmalı, öğrenci izinli olmamalı ve karekod saatleri içinde okutulmalı. |
| IBAN kabul edilmiyor | Hesap sahibi adı öğrencinin adıyla aynı olmalı; dijital banka ve Papara gibi hesaplar kabul edilmez. |
