# API başvurusu

Bu dosya controller'lardan çıkarılmıştır. Ayrıntılı istek/yanıt şemaları için Development ortamında Swagger ana sayfasını açın.

Tüm istekler (giriş ve şifre sıfırlama hariç) `Authorization: Bearer <token>` başlığı ister. Hatalar tek biçimde döner: `400` doğrulama (`errors` alanıyla), `401` oturum yok, `403` yetki yok, `404` kayıt yok ya da kapsam dışı, `409` çakışma.
Roller: **Fakülte** = Fakülte Sekreteri (`FacultyAdmin`), **Bölüm Başkanı** = Bölüm Başkanı ve Bölüm Başkan Yardımcısı (`DepartmentHead`; yardımcının yetkisi başkanla aynıdır), **Sorumlu personel** = Öğretim Elemanı (`Advisor`), **Öğrenci** (`Student`). Sistemde kayıt olma yoktur.

## Program dönemi ve bildirimler

Geçmiş bir dönemi görüntülemek için her isteğe `X-Donem: <dönem id>` başlığını ekler. Başlık yoksa etkin
dönem kullanılır; öğrenci yalnızca kendi kayıtlarını görür. Arşiv dönemde yapılan her değişiklik 403 döner.

| Yöntem | Adres | Yetki | Açıklama |
|---|---|---|---|
| GET | `/api/terms` | Giriş yapmış herkes | Program dönemleri; öğrenci yalnızca kayıtlı olduklarını görür (akademik yıl, `label`: "2026-2027"); etkin olan `isActive: true`. |
| POST | `/api/terms` | Fakülte | `{ year, name?, startDate, endDate, dailyWage? }`: yeni dönemi başlatır, önceki dönem arşive geçer. |
| PUT | `/api/terms/active` | Fakülte | Etkin dönemin adı, tarihleri ve günlük ücreti. |
| GET | `/api/notifications` | Giriş yapmış herkes | Bildirim kutusu (`unreadOnly` isteğe bağlı) ve okunmamış sayısı. |
| POST | `/api/notifications/{id}/read` · `/api/notifications/read-all` | Giriş yapmış herkes | Okundu işaretler. |
| GET | `/api/announcements` | Fakülte | Seçili dönemde yayımlanan duyurular (hedef ve alıcı sayısıyla). |
| GET | `/api/announcements/me` | Giriş yapmış herkes | Bana ulaşan duyurular. |
| POST | `/api/announcements` | Fakülte | `{ title, body, audience: Everyone/Students/Staff, departmentIds[], workUnitIds[] }`; bölüm/birim boşsa tüm fakülte. |

## Kimlik doğrulama

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| POST | `/api/auth/login` | Herkese açık | `{ username, password, kind }`. `kind: Student`: öğrenci e-postası + OBİS şifresi. `kind: Staff`: kurumsal e-posta + şifre; fakülte sekreteri, bölüm başkanı ve sorumlu personel aynı türle girer, rol hesaptan gelir. Öğrenci hesabı Personel türüyle (ya da tersi) girmeye çalışırsa 403. Etkin dönemde kaydı olmayan öğrenci yalnızca geçmiş dönemlerini görür; hiç kaydı yoksa 403. |
| POST | `/api/auth/switch-role` | Giriş yapmış herkes | `{ role }`: kişinin kendi görevleri arasında geçiş (`availableRoles`); yeni jeton döner. |
| GET | `/api/auth/me` | Giriş yapmış herkes | Giriş yapmış kullanıcının kendi hesap bilgileri (personelde `registryNumber`). |
| POST | `/api/auth/forgot-password` | Herkese açık | Personel için sıfırlama bağlantısını e-postayla gönderir; alan e-posta ya da sicil numarası olabilir. Öğrenciye e-posta gitmez (OBİS şifresi OBİS'ten yenilenir). Yanıt her durumda 204'tür. |
| POST | `/api/auth/reset-password` | Herkese açık | E-postadaki bağlantıdaki jetonla yeni şifre belirler. Bağlantı tek kullanımlık ve 30 dakika geçerlidir. |
| POST | `/api/auth/change-password` | Personel | Kendi şifresini değiştirir. Öğrenci için 403 (OBİS şifresi). |

## Öğrenciler

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/students/me` | Öğrenci | Öğrencinin kendi profili (TC ve IBAN ham görünür). |
| PUT | `/api/students/me` | Öğrenci | Telefon ve IBAN. IBAN öğrencinin kendisine ait olmalı: `ibanHolderName` kayıtlı adla aynı ve `confirmOwnIban: true`; şubesiz dijital bankalar (Enpara Bank 00157, Colendi 00158, Fups 00159, Ziraat Dinamik 00160, Hayat Finans 00212, T.O.M. 00213, Dünya Katılım 00214) ve elektronik para kuruluşları (008xx/009xx, ör. Papara) reddedilir. |
| GET | `/api/students` | Fakülte, Bölüm Başkanı, Sorumlu personel | Öğrenci arama/filtreleme (belge madde 10). Sonuç rolün kapsamıyla otomatik sınırlanır. Listede T.C. kimlik no maskelidir.  |
| GET | `/api/students/{id}` | Giriş yapmış herkes | Öğrenci detayı, tüm geçmişiyle. Ham TC/IBAN yalnızca fakülte yönetimine ve öğrencinin kendisine gösterilir; yönetimin ham veriye erişimi denetim kaydına yazılır.  |
| POST | `/api/students` | Fakülte | Bilgi işlemden gelen bilgilerle öğrenci hesabı açar (`email` öğrenci e-postası, `obisPassword`). |
| PUT | `/api/students/me/identity` | Öğrenci | Kendi kayıt bilgileri: ad, numara, TC, bölüm, öğrenim, kayıt yılı. Değişen alanların adı sekretere bildirilir. Bölüm değişirse sorumlu personel ataması kapanır. |
| PUT | `/api/students/{id}/password` | Fakülte | `{ newPassword }`: giriş yapamayan öğrenciye yeni şifre. |
| POST | `/api/students/import/preview` | Fakülte | `multipart/form-data` `file` (.xlsx/.csv, en çok 5 MB), `?newTerm=true`: yerleştirme listesini okur ve denetler; kaydetmez. |
| POST | `/api/students/import/check` | Fakülte | Ekranda düzeltilen satırları yeniden denetler; kaydetmez. |
| POST | `/api/students/import` | Fakülte | Sorunsuz satırları etkin döneme ekler. `accountsFile`: yeni hesapların ilk şifreleri (Excel, base64), yalnızca bu yanıtta. |
| POST | `/api/students/bulk-assign` | Fakülte, Bölüm Başkanı | `{ studentIds, workUnitId?, advisorUserId? / advisorRegistryNumber? }`: seçilen öğrencileri tek işlemde birime ve/veya sorumlu personele atar. Birim atamasını yalnızca fakülte yapar. Atanamayanlar nedenleriyle döner. |
| POST | `/api/students/{id}/end-participation` | Fakülte | Öğrencinin program katılımını sonlandırır (kayıt silinmez, pasif olur). |
| POST | `/api/students/{id}/start-participation` | Fakülte | Pasif öğrenciyi yeni bir katılım dönemiyle programa yeniden dahil eder. |
| PUT | `/api/students/{id}/leave-allowance` | Fakülte | `{ days, reason }`: öğrenciye özel izin hakkı (gün); `days` boşsa genel hak geçerli olur. `reason` zorunlu; önceki/yeni değer ve gerekçe saklanır, öğrenciye bildirim gider. |
| GET | `/api/students/{id}/leave-allowance/history` | Personel | İzin hakkı değişiklik geçmişi. |
| PUT | `/api/students/{id}/unit` | Fakülte | Öğrenciyi bir çalışma birimine atar; önceki atama geçmişe taşınır. |
| PUT | `/api/students/{id}/advisor` | Fakülte, Bölüm Başkanı | Sorumlu personel atar: `advisorRegistryNumber` (sicil no) ya da `advisorUserId`. Önceki atama geçmişe taşınır. Bölüm başkanı yalnızca kendi bölümü için. |

## Personel hesapları

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/department-management` | Fakülte | Bölümlerin başkanı, yardımcıları ve seçilebilecek öğretim elemanları. |
| PUT | `/api/department-management/{departmentId}` | Fakülte | `{ headUserId, deputyUserIds[] }`: başkanı ve en fazla 3 yardımcıyı belirler. |
| GET | `/api/users` | Fakülte, Bölüm Başkanı | Personel listesi. `role`, `departmentId`, `isActive`, `registryNumber` ile süzülür. Bölüm başkanı yalnızca kendi bölümündekileri görür. |
| POST | `/api/users` | Fakülte | Personel hesabı oluşturur; `registryNumber` (sicil no, benzersiz) zorunludur. |
| PUT | `/api/users/{id}` | Fakülte | Personel bilgilerini düzenler (ad, sicil no, e-posta, rol, bölüm, isteğe bağlı yeni şifre). |
| PUT | `/api/users/{id}/active` | Fakülte | Personel hesabını aktif/pasif yapar (hesap silinmez). |

## Bölümler

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/departments` | Herkese açık | Bölüm listesi. Pasif bölümler (includeInactive=true) yalnızca fakülte yönetimine görünür.  |
| POST | `/api/departments` | Fakülte |  |
| PUT | `/api/departments/{id}` | Fakülte |  |

## Çalışma birimleri

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/work-units` | Fakülte |  |
| POST | `/api/work-units` | Fakülte |  |
| PUT | `/api/work-units/{id}` | Fakülte |  |

## Denetim kayıtları

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/audit-logs` | Fakülte |  |

## Aylık çalışma planı

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/work-plans/me/calendar` | Öğrenci | Öğrencinin kendi takvimi: her gün için renk, etiket ve seçim durumu. |
| GET | `/api/work-plans/me` | Öğrenci | Öğrencinin belirli bir aya ait planı. |
| GET | `/api/work-plans/me/history` | Öğrenci | Öğrencinin geçmiş dahil tüm planları. |
| PUT | `/api/work-plans/me` | Öğrenci | `{ year, month, days, studentNote?, submit }`. `submit: false` taslak kaydeder (izin ve devam üretmez), `true` gönderir. Gönderilen plan değiştirilemez; sekreter düzenleme isterse yeniden gönderilir (durum `Resubmitted`). |
| GET | `/api/work-plans` | Fakülte, Bölüm Başkanı, Sorumlu personel | Personel için ay bazında plan listesi. Sonuç rolün kapsamıyla sınırlanır. |
| GET | `/api/work-plans/{id}` | Giriş yapmış herkes |  |
| GET | `/api/work-plans/students/{studentId}/calendar` | Fakülte, Bölüm Başkanı, Sorumlu personel | Belirli bir öğrencinin takvimi (personel). |
| PUT | `/api/work-plans/students/{studentId}` | Fakülte | Sekreterin notlu plan düzeltmesi (`correctionNote` gönderilmiş planda zorunlu) ya da öğrenci adına plan girişi. Plandan çıkarılan günlerdeki izinler iptal edilir ve hak iade edilir; devam kaydı olan gün çıkarılamaz (409). |
| POST | `/api/work-plans/{id}/revision-request` | Fakülte | `{ note }`: planı geri çevirir. Ay başlamadıysa plan `Rejected` olur ve yeniden gönderilene kadar geçersizdir (izinler iade edilir); ay başladıysa `RevisionRequested` olur ve mevcut plan geçerli kalır. Plan onayı yoktur. |
| GET | `/api/work-plans/me/lifetime` | Öğrenci | Üniversite hayatı boyunca çalışılabilecek 140 iş gününden çalışılan, planlarda bekleyen ve kalan gün. Plan kaydı bu sınırı aşarsa 400 döner. |
| GET | `/api/work-plans/students/{studentId}/lifetime` | Fakülte, Bölüm Başkanı, Sorumlu personel | Aynı bilgi, öğrencinin sorumluları için. |

Tam gün dersli gün çalışma günü olarak seçilemez. Takvim renkleri: yarım gün dersli seçilen gün sarı, boş seçilen gün yeşil; aynı haftada yarım gün dersli gün seçilip boş gün seçilmemişse o boş gün kırmızı.

## Ders günleri

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/students/me/course-days` | Öğrenci |  |
| PUT | `/api/students/me/course-days` | Öğrenci | Her gün için `FullDay`, `Morning` veya `Afternoon` seçilir. IBAN kayıtlı değilse `Iban` alan hatası döner. En az bir gün zorunludur. Ders programı kaydedilmeden plan kaydı `CourseDays` alan hatası döner. |

## Takvim (tatil ve sınav dönemi)

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/calendar/holidays` | Giriş yapmış herkes |  |
| POST | `/api/calendar/holidays` | Fakülte |  |
| DELETE | `/api/calendar/holidays/{id}` | Fakülte |  |
| GET | `/api/calendar/exam-periods` | Giriş yapmış herkes |  |
| POST | `/api/calendar/exam-periods` | Fakülte |  |
| DELETE | `/api/calendar/exam-periods/{id}` | Fakülte |  |

## İzin

İzin onay beklemez: öğrenci gönderilmiş planındaki çalışma günlerinden seçer, kayıt hemen geçerli olur ve sekreter bilgilendirilir. Her gün ayrı bir kayıttır. Tür ve gerekçe yoktur, açıklama isteğe bağlıdır. Ayın bütün çalışma günleri için izin alınamaz.

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/leaves/me/balance` | Öğrenci | Yıllık izin hakkı, kullanılan (izin + devamsızlık) ve kalan. |
| GET | `/api/leaves/me` | Öğrenci | Öğrencinin izinleri. |
| GET | `/api/leaves/me/calendar` | Öğrenci | `year`, `month`: ayın günleri; gönderilmiş plandaki ve geçmemiş çalışma günleri `canSelect: true`. |
| POST | `/api/leaves/me` | Öğrenci | `{ days: [tarih...], reason }` (`reason`: Personal, Health, Family, Official, Exam, Other; serbest açıklama yoktur). Programın son ayında hakkın tamamı kullanılamaz (`lastMonthMinRemainingDays`). Aynı ayın çalışma günleri olmalı; geçmiş gün, plan dışı gün, ayın tüm çalışma günleri ve kalan hakkı aşan seçim reddedilir. |
| POST | `/api/leaves/me/{id}/cancel` | Öğrenci | Gelecekteki kendi iznini iptal eder. |
| GET | `/api/leaves` | Fakülte, Bölüm Başkanı, Sorumlu personel | `year`, `month`, `status`, `studentId`, `departmentId`. Öğrencinin sorumluları görür (kapsam rolden gelir). |
| GET | `/api/leaves/{id}` | Giriş yapmış herkes | Kapsam dışıysa 404. |
| POST | `/api/leaves/{id}/cancel` | Fakülte | İzni iptal eder (`note` isteğe bağlı). Onaylama adımı yoktur. |
| GET | `/api/leaves/students/{studentId}/balance` | Fakülte, Bölüm Başkanı, Sorumlu personel | |
| GET | `/api/leaves/alerts` | Fakülte, Bölüm Başkanı, Sorumlu personel | İzin veya devamsızlık sınırına yaklaşan ya da sınırı aşan öğrenciler. |

## Devamsızlık

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/absences/me` | Öğrenci |  |
| GET | `/api/absences` | Fakülte, Bölüm Başkanı, Sorumlu personel |  |
| POST | `/api/absences` | Fakülte |  |
| POST | `/api/absences/{id}/revoke` | Fakülte | Hatalı kaydı gerekçesiyle geri alır; kayıt silinmez. |

## İzin ayarları

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/settings/leave` | Fakülte, Bölüm Başkanı, Sorumlu personel |  |
| PUT | `/api/settings/leave` | Fakülte |  |

## Karekodla devam

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/attendance/schedule` | Giriş yapmış herkes | Sabah (giriş) ve akşam (çıkış) karekod saatleri. |
| PUT | `/api/attendance/schedule` | Fakülte | Karekod saatlerini belirler. |
| GET | `/api/attendance/display` | Fakülte | Monitör ekranı: saat aralığı içindeyse fakülte geneli oturumu kendiliğinden açar ve 30 saniyede bir değişen karekodu döner; dışındaysa sıradaki saati yazar. Hafta sonu ve tatilde kapalıdır. |
| POST | `/api/attendance/sessions` | Fakülte | Ek (elle) oturum. |
| GET | `/api/attendance/sessions` | Fakülte |  |
| POST | `/api/attendance/sessions/{id}/close` | Fakülte |  |
| GET | `/api/attendance/sessions/{id}/qr` | Fakülte | Ekranda gösterilecek güncel karekod. `refreshAtUtc` geçince yeniden istenmelidir. |
| POST | `/api/attendance/check-in` | Öğrenci | `{ token }` (telefonla okutulan karekod) ya da `{ code }` (elle giriş: ekrandaki 6 haneli kod, 30 sn geçerli). |
| GET | `/api/attendance/me` | Öğrenci |  |
| GET | `/api/attendance/me/comparison` | Öğrenci |  |
| GET | `/api/attendance` | Fakülte, Bölüm Başkanı, Sorumlu personel | Günlük (date), aylık (year+month) veya yıllık (year) devam kayıtları. |
| GET | `/api/attendance/students/{studentId}/comparison` | Fakülte, Bölüm Başkanı, Sorumlu personel | Planlanan çalışma günleri ile gerçekleşen devamın karşılaştırması. |
| POST | `/api/attendance/manual` | Fakülte | Okutamayan öğrenci için gerekçeli elle kayıt. |
| POST | `/api/attendance/{id}/void` | Fakülte | Hatalı kaydı gerekçeyle iptal eder (kayıt silinmez). |

## Kim ne zaman çalışıyor

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/signature-sheets/{workUnitId}` | Fakülte | `year`, `month`: fakülte dışı birimin öğrencileri, çalışma günü ve işlenen imza sayıları. `/export` imza listesi Excel dosyasını verir. |
| POST | `/api/signature-sheets/{workUnitId}/record` | Fakülte | `year`, `month`: imzalı liste dönünce bugüne kadarki çalışma günlerini topluca devam kaydına işler; izinli ve devamsız günler atlanır. |
| GET | `/api/work-roster` | Fakülte, Bölüm Başkanı, Sorumlu personel | `year`, `month`, `departmentId`: her gün gönderilmiş plana göre çalışan öğrenciler ve durumları (Planlı, Çalıştı, İzinli, Kayıt yok). |
| GET | `/api/work-roster/year` | Fakülte, Bölüm Başkanı | `year`: o yıl çalışan öğrenciler (geçmiş yıllar dahil), planlanan/çalışılan/izinli gün. |

## Görevler ve değerlendirme

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| POST | `/api/tasks/bulk` | Fakülte, Bölüm Başkanı, Sorumlu personel | `{ studentIds[], title, description?, dueDate }`: aynı görevi birden çok öğrenciye verir. |
| POST | `/api/tasks` | Fakülte, Bölüm Başkanı, Sorumlu personel |  |
| GET | `/api/tasks` | Fakülte, Bölüm Başkanı, Sorumlu personel |  |
| GET | `/api/tasks/me` | Öğrenci |  |
| GET | `/api/tasks/{id}` | Giriş yapmış herkes | Görev ve tüm değerlendirme geçmişi. |
| POST | `/api/tasks/{id}/evaluations` | Sorumlu personel | Sorumlu personel not ekler ve/veya görev durumunu günceller. Önceki kayıtlar korunur. |

## Devamsızlık bildirimleri

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| POST | `/api/absence-notices` | Sorumlu personel |  |
| GET | `/api/absence-notices` | Fakülte, Bölüm Başkanı, Sorumlu personel |  |
| POST | `/api/absence-notices/{id}/read` | Bölüm Başkanı |  |

## Raporlar

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| GET | `/api/reports/{kind}` | Fakülte |  |
| GET | `/api/reports/{kind}/export` | Fakülte |  |

`kind`: MonthlyWork, YearlyWork, LeaveAndAbsence, Advisor, StudentList, NearLeaveLimit, TerminationReview,
MonthlyStatement (ay sonu dökümü / icmal: planlanan, gerçekleşen, izinli, gelmedi, saat; T.C. ve IBAN içerir),
DetailedTimesheet (detaylı puantaj: her gün 1 = çalıştı, İ = izinli, G = gelmedi; plansız gün boş),
PaymentSummary (ödeme özeti: T.C. kimlik no, öğrenci no, ad soyad, telefon, IBAN, çalışma saati, ödenecek tutar = çalışılan gün × dönemin günlük ücreti),
WorkDates (öğrenci başına tek satır; ayın her günü 1 ya da 0). Ödeme özetinde `year` ve `month` verilmezse dönemin tamamı alınır.

## İlişik kesme kararları

| Yöntem | Adres | Kim | Açıklama |
|---|---|---|---|
| POST | `/api/terminations` | Fakülte | Kararı kaydeder ve öğrencinin program katılımını sonlandırır. |
| GET | `/api/terminations` | Fakülte, Bölüm Başkanı |  |
