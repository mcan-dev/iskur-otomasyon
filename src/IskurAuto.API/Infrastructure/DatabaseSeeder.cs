using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Interfaces;
using IskurAuto.Data.Context;
using IskurAuto.Service.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace IskurAuto.API.Infrastructure;

/// <summary>
/// Başlangıç verisi. API projesinde durur çünkü parola özetleme (Service) ile veritabanı (Data)
/// bilgisini bir araya getirir; bu iki katmanı birleştirebilen tek yer "composition root"tur.
/// </summary>
public static class DatabaseSeeder
{
    /// <summary>Yalnızca geliştirme ortamı için herkesçe bilinen demo hesap parolası. ÜRETİMDE ÇALIŞTIRILMAZ.</summary>
    public const string DemoPassword = "Demo1234!";

    /// <summary>
    /// Demo verisi: bölümler, birimler, her rolden bir kullanıcı ve iki öğrenci.
    /// İkinci öğrenci başka bir bölümde olduğundan "bölüm başkanı yalnızca kendi bölümünü görür"
    /// kuralı arayüzde elle denenebilir. Tüm TC/IBAN değerleri algoritmayla GEÇERLİ ama uydurmadır.
    /// </summary>
    public static async Task SeedDemoDataAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IskurAutoDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        if (await db.Departments.AnyAsync()) return;   // veri varsa dokunma

        // Binlerce kayıt eklenirken her erişimde değişiklik taraması yapılmasın; kaydetmeden önce bir kez taranır.
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        var bm = new Department { Name = "Bilgisayar Mühendisliği", Code = "BM" };
        var eem = new Department { Name = "Elektrik-Elektronik Mühendisliği", Code = "EEM" };
        var mak = new Department { Name = "Makine Mühendisliği", Code = "MAK" };
        var mek = new Department { Name = "Mekatronik Mühendisliği", Code = "MEK" };
        var met = new Department { Name = "Metalurji ve Malzeme Mühendisliği", Code = "MET" };
        db.Departments.AddRange(bm, eem, mak, mek, met);

        db.Holidays.AddRange(
            // 2024-2025 dönemi (arşiv)
            new Holiday { Date = new DateOnly(2024, 10, 29), Name = "Cumhuriyet Bayramı" },
            new Holiday { Date = new DateOnly(2025, 1, 1), Name = "Yılbaşı" },
            new Holiday { Date = new DateOnly(2025, 3, 31), Name = "Ramazan Bayramı 2. gün" },
            new Holiday { Date = new DateOnly(2025, 4, 1), Name = "Ramazan Bayramı 3. gün" },
            new Holiday { Date = new DateOnly(2025, 4, 23), Name = "Ulusal Egemenlik ve Çocuk Bayramı" },
            new Holiday { Date = new DateOnly(2025, 5, 1), Name = "Emek ve Dayanışma Günü" },
            new Holiday { Date = new DateOnly(2025, 5, 19), Name = "Atatürk'ü Anma, Gençlik ve Spor Bayramı" },
            new Holiday { Date = new DateOnly(2025, 6, 5), Name = "Kurban Bayramı arifesi" },
            new Holiday { Date = new DateOnly(2025, 6, 6), Name = "Kurban Bayramı 1. gün" },
            new Holiday { Date = new DateOnly(2025, 6, 9), Name = "Kurban Bayramı 4. gün" },
            // 2025-2026 dönemi (arşiv)
            new Holiday { Date = new DateOnly(2025, 10, 29), Name = "Cumhuriyet Bayramı" },
            new Holiday { Date = new DateOnly(2026, 1, 1), Name = "Yılbaşı" },
            new Holiday { Date = new DateOnly(2026, 3, 20), Name = "Ramazan Bayramı 1. gün" },
            new Holiday { Date = new DateOnly(2026, 4, 23), Name = "Ulusal Egemenlik ve Çocuk Bayramı" },
            new Holiday { Date = new DateOnly(2026, 5, 1), Name = "Emek ve Dayanışma Günü" },
            new Holiday { Date = new DateOnly(2026, 5, 19), Name = "Atatürk'ü Anma, Gençlik ve Spor Bayramı" },
            new Holiday { Date = new DateOnly(2026, 5, 26), Name = "Kurban Bayramı arifesi" },
            new Holiday { Date = new DateOnly(2026, 5, 27), Name = "Kurban Bayramı 1. gün" },
            new Holiday { Date = new DateOnly(2026, 5, 28), Name = "Kurban Bayramı 2. gün" },
            new Holiday { Date = new DateOnly(2026, 5, 29), Name = "Kurban Bayramı 3. gün" },
            // 2026-2027 dönemi (etkin)
            new Holiday { Date = new DateOnly(2026, 10, 29), Name = "Cumhuriyet Bayramı" },
            new Holiday { Date = new DateOnly(2027, 1, 1), Name = "Yılbaşı" },
            new Holiday { Date = new DateOnly(2027, 4, 23), Name = "Ulusal Egemenlik ve Çocuk Bayramı" },
            new Holiday { Date = new DateOnly(2027, 5, 1), Name = "Emek ve Dayanışma Günü" },
            new Holiday { Date = new DateOnly(2027, 5, 19), Name = "Atatürk'ü Anma, Gençlik ve Spor Bayramı" });

        var dekanlik = new WorkUnit { Name = "Dekanlık", Description = "Dekanlık ofisi" };
        var sekreter = new WorkUnit { Name = "Fakülte Sekreteri" };
        var lab = new WorkUnit { Name = "Bilgisayar Laboratuvarı" };
        var kutuphane = new WorkUnit { Name = "Kütüphane", Description = "Merkez kütüphane", IsExternal = true };
        var ogrenciIsleri = new WorkUnit { Name = "Öğrenci İşleri", Description = "Fakülte öğrenci işleri bürosu" };
        var bolumSekreterligi = new WorkUnit { Name = "Bölüm Sekreterlikleri" };
        var atolye = new WorkUnit { Name = "Atölyeler", Description = "Makine ve mekatronik atölyeleri" };
        var malzemeLab = new WorkUnit { Name = "Malzeme Laboratuvarı" };
        var bilgiIslem = new WorkUnit { Name = "Bilgi İşlem", Description = "Bilgi İşlem Daire Başkanlığı", IsExternal = true };
        db.WorkUnits.AddRange(dekanlik, sekreter, lab, kutuphane, ogrenciIsleri, bolumSekreterligi, atolye, malzemeLab, bilgiIslem);

        // Her kullanıcı için aynı demo parolası; her seferinde farklı salt ile ayrı özetlenir.
        // Parola özetleme bilerek yavaştır (PBKDF2, 600.000 tur). Yüzlerce demo hesabı için her seferinde ayrı özet
        // üretmek ilk açılışı dakikalarca uzatıyordu; herkesçe bilinen demo parolası için tek özet yeterlidir.
        var demoHash = hasher.Hash(DemoPassword);
        string Hash() => demoHash;

        // Personel: Selçuk Üniversitesi Teknoloji Fakültesi web sitesinde (telefon rehberi ve bölüm personel/yönetim
        // sayfaları) yayımlanan unvan, ad, kurumsal e-posta ve yönetim görevleri. Bölüm başkanı ve başkan yardımcıları aynı
        // zamanda öğretim elemanıdır: tek hesapla girip rol değiştirirler. Sicil numaraları örnektir; şifreler yalnızca geliştirme içindir.
        User Staff(string name, string registry, string email, UserRole role, Department? dept = null, bool active = true)
            => new() { FullName = name, RegistryNumber = registry, Email = email, PasswordHash = Hash(), Role = role, Department = dept, IsActive = active };

        var admin = Staff("Hasan Ünal", "100001", "hasanunal@selcuk.edu.tr", UserRole.FacultyAdmin);
        var head = Staff("Prof. Dr. Fatih Başçiftçi", "200001", "basciftci@selcuk.edu.tr", UserRole.DepartmentHead, bm);
        var headEem = Staff("Prof. Dr. İsmail Sarıtaş", "200002", "isaritas@selcuk.edu.tr", UserRole.DepartmentHead, eem);
        var headMak = Staff("Prof. Dr. Süleyman Neşeli", "200003", "sneseli@selcuk.edu.tr", UserRole.DepartmentHead, mak);
        var headMek = Staff("Doç. Dr. Ali Yaşar", "200004", "aliyasar@selcuk.edu.tr", UserRole.DepartmentHead, mek);
        var headMet = Staff("Prof. Dr. Mustafa Acarer", "200005", "macarer@selcuk.edu.tr", UserRole.DepartmentHead, met);
        var advisor = Staff("Dr. Öğr. Üyesi Selahattin Alan", "300001", "salan@selcuk.edu.tr", UserRole.DeputyHead, bm);
        var oldAdvisor = Staff("Dr. Öğr. Üyesi Züleyha Yılmaz Acar", "300002", "zuleyhayilmaz@selcuk.edu.tr", UserRole.DeputyHead, bm);
        var advisorMak = Staff("Doç. Dr. Mustafa Kuntoğlu", "300003", "mkuntoglu@selcuk.edu.tr", UserRole.Advisor, mak);
        var advisorEem = Staff("Dr. Öğr. Üyesi Özcan Çataltaş", "300004", "ozcancataltas@selcuk.edu.tr", UserRole.DeputyHead, eem);
        var advisorMek = Staff("Dr. Öğr. Üyesi Hüseyin Doğan", "300005", "huseyindogan@selcuk.edu.tr", UserRole.DeputyHead, mek);
        var advisorMet = Staff("Doç. Dr. Emin Salur", "300006", "esalur@selcuk.edu.tr", UserRole.DeputyHead, met);
        // Pasif personel örneği: fakülte sekreteri aktif edene kadar giriş yapamaz ("Hesabınız aktif değil").
        var pending = Staff("Dr. Öğr. Üyesi Uğur Taşkıran", "300007", "utaskiran@selcuk.edu.tr", UserRole.Advisor, eem, active: false);
        var pendingMak = Staff("Doç. Dr. Eyüb Canlı", "300008", "ecanli@selcuk.edu.tr", UserRole.Advisor, mak, active: false);
        // Fakültenin diğer akademik personeli (telefon rehberi ve bölüm personel sayfaları, selcuk.edu.tr, Aralık 2026):
        // unvan, ad ve kurumsal e-posta gerçektir; sicil numaraları örnektir.
        var extraStaff = new[]
        {
            Staff("Prof. Dr. Abdullah Engin Özçelik", "300009", "eozcelik@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Adem Alpaslan Altun", "300010", "altun@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Prof. Dr. Adnan Berber", "300011", "aberber@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Ahmet Ali Sertkaya", "300012", "asertkaya@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Hasan Aydoğan", "300013", "haydogan@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Hasan Erdinç Koçer", "300014", "ekocer@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Prof. Dr. Hayrettin Düzcükoğlu", "300015", "hayduzcukoglu@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Hayri Arabacı", "300016", "hayriarabaci@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Prof. Dr. Mehmet Çunkaş", "300017", "mcunkas@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Prof. Dr. Muhammet Serdar Başçıl", "300018", "serdar.bascil@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Prof. Dr. Murat Ciniviz", "300019", "mciniviz@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Mustafa Acaroğlu", "300020", "mustafaacaroglu@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Nurcan Akduran", "300021", "nurcan.akduran@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Prof. Dr. Nurettin Doğan", "300022", "nurettin.dogan@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Prof. Dr. Recai Kuş", "300023", "rekus@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Refik Polat", "300024", "refik.polat@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Şakir Taşdemir", "300025", "stasdemir@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Prof. Dr. Şerafettin Ekinci", "300026", "sekinci@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Prof. Dr. Humar Kahramanlı Örnek", "300027", "hkahramanli@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Adem Gölcük", "300028", "adem.golcuk@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Ahmet Cevahir Çınar", "300029", "accinar@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Gökhan Arıcı", "300030", "arici@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Doç. Dr. Gül Nihal Güğül", "300031", "gul.gugul@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Halil Erdi Gülcan", "300032", "halil.gulcan@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Doç. Dr. Hakan Terzioğlu", "300033", "hterzioglu@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. Harun Sepetçioğlu", "300034", "harunsepet@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Doç. Dr. Havva Demirpolat", "300035", "hdemirpolat@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Doç. Dr. Hulusi Karaca", "300036", "hkaraca@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. İlkay Çınar", "300037", "ilkay.cinar@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. İlker Ali Özkan", "300038", "ilkerozkan@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Kemal Tütüncü", "300039", "ktutuncu@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. Kürşad Uçar", "300040", "kucar@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. Mehmet Akif Şahman", "300041", "asahman@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. Mehmet Turan Demirci", "300042", "turandemirci@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Doç. Dr. Murat Köklü", "300043", "mkoklu@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Onur İnan", "300044", "oinan@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Yavuz Selim Taşpınar", "300045", "ytaspinar@selcuk.edu.tr", UserRole.Advisor, mek),
            Staff("Doç. Dr. Yunus Emre Acar", "300046", "yacar@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Doç. Dr. Tahir Sağ", "300047", "tahirsag@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Doç. Dr. Güzin Özmen", "300048", "gozmen@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Dr. Öğr. Üyesi Ali Çetinkaya", "300049", "ali.cetinkaya@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Dr. Öğr. Üyesi Bahar Sayın Kul", "300050", "bsayin@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Dr. Öğr. Üyesi Esra Kaya Erdoğan", "300051", "esrakaya@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Dr. Öğr. Üyesi Fehmi Sevilmiş", "300052", "fehmisevilmis@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Dr. Öğr. Üyesi Halit Sübütay", "300053", "halit.subutay@selcuk.edu.tr", UserRole.DeputyHead, met),
            Staff("Dr. Öğr. Üyesi Hasan Hüseyin Çevik", "300054", "hasanhcevik@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Dr. Öğr. Üyesi İbrahim Demirci", "300055", "ibrahim.demirci@selcuk.edu.tr", UserRole.Advisor, mek),
            Staff("Dr. Öğr. Üyesi İbrahim Uyanık", "300056", "iuyanik@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Dr. Öğr. Üyesi Okan Uyar", "300057", "okanuyar@selcuk.edu.tr", UserRole.Advisor, mek),
            Staff("Dr. Öğr. Üyesi Osman Acar", "300058", "osmanacar@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Dr. Öğr. Üyesi Osman Özer", "300059", "osman.ozer@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Dr. Öğr. Üyesi Sema Servi", "300060", "semaservi@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Dr. Öğr. Üyesi Ziya Özçelik", "300061", "zozcelik@selcuk.edu.tr", UserRole.DeputyHead, mek),
            Staff("Öğr. Gör. Dr. Enes Yücel", "300062", "enes.yucel@selcuk.edu.tr", UserRole.Advisor, eem),
            Staff("Öğr. Gör. Mustafa Gökmen", "300063", "gokmen@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Arş. Gör. Dr. Salih Bilal Çetinkal", "300064", "bilal.cetinkal@selcuk.edu.tr", UserRole.Advisor, met),
            Staff("Arş. Gör. Dr. Musa Doğan", "300065", "musa.dogan@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Arş. Gör. Ahmet Erharman", "300066", "ahmet.erharman@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Arş. Gör. Ayşe Sena Yamaner", "300067", "aysesena.yamaner@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Arş. Gör. Burak Tezcan", "300068", "btezcan@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Arş. Gör. Gülnihal Uykun", "300069", "gulnihal.uykun@selcuk.edu.tr", UserRole.Advisor, bm),
            Staff("Arş. Gör. Ramazan Baran", "300070", "ramazan.baran@selcuk.edu.tr", UserRole.Advisor, mak),
            Staff("Arş. Gör. Yusuf Eryeşil", "300071", "yusuf.eryesil@selcuk.edu.tr", UserRole.Advisor, bm),
        };
        db.Users.AddRange(admin, head, advisor, oldAdvisor, advisorMak, pending, pendingMak, advisorEem, headEem, headMak, headMek, headMet, advisorMek, advisorMet);
        db.Users.AddRange(extraStaff);

        // Program dönemleri akademik yıldır: 2024-2025 ve 2025-2026 arşivde (yalnızca görüntülenir), 2026-2027 etkin.
        var term2024 = new ProgramTerm
        {
            Year = 2024, Name = "2024-2025 Dönemi", StartDate = new DateOnly(2024, 9, 1), EndDate = new DateOnly(2025, 6, 30),
            DailyWage = 1083m, IsActive = false, ArchivedAt = new DateTime(2025, 7, 1, 9, 0, 0, DateTimeKind.Utc)
        };
        var term2025 = new ProgramTerm
        {
            Year = 2025, Name = "2025-2026 Dönemi", StartDate = new DateOnly(2025, 9, 1), EndDate = new DateOnly(2026, 6, 30),
            DailyWage = 1375m, IsActive = false, ArchivedAt = new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Utc)
        };
        var term2026 = new ProgramTerm
        {
            Year = 2026, Name = "2026-2027 Dönemi", StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2027, 6, 30),
            DailyWage = 1375m, IsActive = true
        };
        db.ProgramTerms.AddRange(term2024, term2025, term2026);
        CurrentTerm = term2026;

        var start = clock.Today.AddDays(-60);

        // Mehmet 2025 döneminde de programdaydı: aynı hesap, her dönem için ayrı öğrenci kaydı (2025 kaydı arşivde).
        var mehmet = NewStudent("Mehmet Öztürk", "230000001@ogr.selcuk.edu.tr", "05321234567",
            "12345678950", "TR400006200000000000000001", "230000001", bm, 2023, new DateOnly(2026, 9, 1), Hash());
        var elif = NewStudent("Elif Yıldız", "240000002@ogr.selcuk.edu.tr", "05329876543",
            "23456789138", "TR130006200000000000000002", "240000002", mak, 2024, start, Hash());
        db.StudentProfiles.AddRange(mehmet, elif);

        // Mehmet'in birim ve sorumlu personel geçmişi: eski satırlar kapalı, güncel olan açık.
        mehmet.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = kutuphane, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 9, 30), AssignedByUser = admin });
        mehmet.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = lab, StartDate = new DateOnly(2026, 10, 1), AssignedByUser = admin });
        mehmet.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = oldAdvisor, StartDate = new DateOnly(2026, 9, 1), EndDate = new DateOnly(2026, 9, 30), AssignedByUser = head });
        mehmet.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisor, StartDate = new DateOnly(2026, 10, 1), AssignedByUser = head });

        elif.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = kutuphane, StartDate = start, AssignedByUser = admin });
        elif.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorMak, StartDate = start, AssignedByUser = admin });

        SeedHistory(db, admin, advisor, advisorMak, advisorMek, advisorMet, advisorEem, head, headEem, headMak, headMek, headMet, mehmet, elif, bm, eem, mak, mek, met, dekanlik, sekreter, lab, kutuphane, clock.Today, hashFactory: Hash);
        Seed2025Archive(db, admin, oldAdvisor, advisorMak, head, mehmet, bm, mak, kutuphane, lab, term2025, Hash);

        // Her bölümde çok sayıda gerçekçi (uydurma) öğrenci ve her iki dönemin bütün kayıtları.
        var departments = new[] { bm, eem, mak, mek, met };
        var allStaff = db.Users.Local.Where(u => u.Role != UserRole.Student).ToList();
        var heads = new Dictionary<Department, User> { [bm] = head, [eem] = headEem, [mak] = headMak, [mek] = headMek, [met] = headMet };
        var advisorsByDept = departments.ToDictionary(d => d, d => allStaff.Where(u => UserRoles.CanAdvise(u.Role) && u.IsActive && u.Department == d).ToList());
        var units = new[] { dekanlik, sekreter, lab, kutuphane, ogrenciIsleri, bolumSekreterligi, atolye, malzemeLab, bilgiIslem };
        var generator = new DemoDataGenerator(db, Hash, admin, departments, units, heads, advisorsByDept, clock.Today);
        generator.SeedArchiveTerm(term2024);
        generator.FillGaps(db.StudentProfiles.Local.Where(s => s.ProgramTerm == term2025).ToList(), new DateOnly(2025, 9, 1));
        // Elle tanımlı öğrencilerin çoğu geçen dönemin bahar yarıyılında da programdaydı: kendi hesaplarıyla
        // girdiklerinde geçen yılki planlarını ve kayıtlarını görürler.
        var handStudents = db.StudentProfiles.Local.Where(s => s.ProgramTerm == term2026).ToList();
        generator.SeedPreviousTermFor(term2025, handStudents.Where(s => s != mehmet && s.RegistrationYear <= 2025).ToList());
        var archiveStudents = generator.SeedArchiveTerm(term2025);
        var returning = archiveStudents
            .Where(s => s.Participations.Any(p => p.StartDate >= new DateOnly(2026, 2, 1)) && s.RegistrationYear <= 2024)
            .Take(25).ToList();
        var activeStudents = generator.SeedActiveTerm(term2026, returning);
        generator.FillGaps(handStudents, new DateOnly(2026, 9, 1));

        generator.SeedAnnouncements(term2024, db.StudentProfiles.Local.Where(s => s.ProgramTerm == term2024).ToList(), allStaff, new (DateOnly, string, string, AnnouncementAudience, Department?, WorkUnit?)[]
        {
            (new DateOnly(2024, 9, 16), "2024-2025 İŞKUR Gençlik Programı başladı", "Programa kabul edilen öğrencilerimiz aylık çalışma planlarını her ayın ilk iş gününe kadar göndermelidir.", AnnouncementAudience.Everyone, null, null),
            (new DateOnly(2024, 12, 23), "Yarıyıl sonu çalışma düzeni", "Final haftasında sınavı olan öğrenciler planlı günleri için \"Sınav\" gerekçesiyle izin alabilir.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2025, 3, 3), "Bahar yarıyılı plan incelemesi", "Sorumlu personelin dikkatine: mart planlarında ders günleriyle çakışan günleri kontrol ediniz.", AnnouncementAudience.Staff, null, null),
            (new DateOnly(2025, 6, 16), "Dönem sonu", "2024-2025 program dönemi 30 Haziran'da sona erecektir.", AnnouncementAudience.Everyone, null, null),
        }, notifyLatest: 0);
        generator.SeedAnnouncements(term2025, db.StudentProfiles.Local.Where(s => s.ProgramTerm == term2025).ToList(), allStaff, new (DateOnly, string, string, AnnouncementAudience, Department?, WorkUnit?)[]
        {
            (new DateOnly(2025, 9, 15), "2025-2026 İŞKUR Gençlik Programı başladı", "Programa kabul edilen öğrencilerimiz çalışma planlarını her ayın ilk iş gününe kadar sisteme girmelidir. Karekod okutma saatleri 08:00-09:00 arasıdır.", AnnouncementAudience.Everyone, null, null),
            (new DateOnly(2025, 11, 3), "Ara sınav haftasında çalışma düzeni", "Ara sınav haftasında sınavı olan öğrenciler o günler için izin alabilir. İzin gerekçesi olarak \"Sınav\" seçilmelidir.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2025, 12, 22), "Kütüphane sayımı", "Kütüphanede çalışan öğrencilerimiz 29 Aralık haftası yıl sonu kitap sayımında görev alacaktır.", AnnouncementAudience.Students, null, kutuphane),
            (new DateOnly(2026, 2, 9), "Bahar yarıyılı planları", "Bahar yarıyılı ders programınız kesinleştikten sonra ders günlerinizi güncellemeyi unutmayın.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2026, 4, 14), "Plan onay takvimi", "Sorumlu personelin dikkatine: mayıs ayı planları 5 Mayıs'a kadar incelenmelidir.", AnnouncementAudience.Staff, null, null),
            (new DateOnly(2026, 6, 15), "Dönem sonu", "2025-2026 program dönemi 30 Haziran'da sona erecektir. Haziran puantajları 3 Temmuz'da ödeme birimine gönderilecektir.", AnnouncementAudience.Everyone, null, null),
        }, notifyLatest: 0);
        generator.SeedAnnouncements(term2026, db.StudentProfiles.Local.Where(s => s.ProgramTerm == term2026).ToList(), allStaff, new (DateOnly, string, string, AnnouncementAudience, Department?, WorkUnit?)[]
        {
            (new DateOnly(2026, 9, 7), "2026-2027 dönemine hoş geldiniz", "Programa yeni katılan öğrencilerimiz IBAN bilgilerini Profilim sayfasından girmeli ve ders günlerini kaydetmelidir. Ders günleri bir kez kaydedildikten sonra değiştirmediğiniz sürece aynen kalır.", AnnouncementAudience.Everyone, null, null),
            (new DateOnly(2026, 9, 21), "Karekod okutma saatleri", "Sabah karekodu 08:00-09:00, akşam karekodu 16:30-17:30 arasında mesai ekranında gösterilmektedir. Karekod 30 saniyede bir yenilenir.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2026, 10, 12), "Bilgisayar laboratuvarı kullanım düzeni", "Laboratuvarda görevli öğrencilerimiz ders saatlerinde laboratuvar girişindeki kayıt defterini tutacaktır.", AnnouncementAudience.Everyone, null, lab),
            (new DateOnly(2026, 10, 26), "Bilgisayar Mühendisliği öğrencilerine", "Bölüm sekreterliğinde görevlendirilecek iki öğrenci için başvurular 30 Ekim'e kadar sorumlu personele yapılabilir.", AnnouncementAudience.Students, bm, null),
            (new DateOnly(2026, 11, 2), "Ara sınav haftası", "2-13 Kasım ara sınav haftasında sınavı olan öğrenciler planlı günleri için \"Sınav\" gerekçesiyle izin alabilir.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2026, 11, 16), "Aralık planlarının incelenmesi", "Sorumlu personel ve bölüm başkanlarının dikkatine: aralık planlarında düzenleme gereken öğrencilere not yazarak düzenleme isteyiniz.", AnnouncementAudience.Staff, null, null),
            (new DateOnly(2026, 11, 30), "Aralık ayı çalışma planları", "Aralık ayı planlarını henüz göndermeyen öğrencilerimizin 5 Aralık'a kadar göndermesi gerekmektedir. Yılbaşı (1 Ocak) resmî tatildir.", AnnouncementAudience.Students, null, null),
            (new DateOnly(2026, 12, 1), "Kütüphane yıl sonu sayımı", "Kütüphanede çalışan öğrencilerimiz 21-25 Aralık tarihlerinde yıl sonu sayımında görev alacaktır.", AnnouncementAudience.Everyone, null, kutuphane),
        }, notifyLatest: 2);

        db.ChangeTracker.DetectChanges();
        await db.SaveChangesAsync();
        db.ChangeTracker.AutoDetectChangesEnabled = true;

        logger.LogWarning(
            "DEMO VERİSİ oluşturuldu. Tüm demo hesapların şifresi '{Password}'. Bu yalnızca geliştirme içindir. " +
            "Personel (kurumsal e-posta ile, Personel sekmesi): hasanunal@selcuk.edu.tr (fakülte sekreteri), " +
            "basciftci@selcuk.edu.tr (bölüm başkanı BM), salan@selcuk.edu.tr (bölüm başkan yardımcısı BM), mkoklu@selcuk.edu.tr (öğretim elemanı BM). " +
            "Öğrenci: 230000001@ogr.selcuk.edu.tr, 240000002@ogr.selcuk.edu.tr", DemoPassword);
    }

    /// <summary>
    /// Örnek geçmiş: aynı öğrencinin farklı ay ve yıllardaki planları, izin, devam, görev ve ilişik kesme kaydı.
    /// Vize gösteriminde "aylar ve yıllar birbirinden ayrı kayıtlardır" görülebilsin diye eklenir.
    /// </summary>
    private static void SeedHistory(IskurAutoDbContext db, User admin, User advisor, User advisorMak, User advisorMek, User advisorMet, User advisorEem, User head,
        User headEem, User headMak, User headMek, User headMet,
        StudentProfile mehmet, StudentProfile elif, Department bm, Department eem, Department mak, Department mek, Department met,
        WorkUnit dekanlik, WorkUnit sekreter, WorkUnit lab, WorkUnit kutuphane, DateOnly today, Func<string> hashFactory)
    {
        static DateOnly D(int y, int m, int d) => new(y, m, d);

        // Bu ekler fakülte genelindeki filtreleri (bölüm, sorumlu personel, durum) denemek içindir.
        var burak = NewStudent("Burak Şahin", "250000003@ogr.selcuk.edu.tr", "05331112233",
            "10000000146", "TR830006200000000000000003", "250000003", bm, 2025, D(2026, 9, 1), hashFactory());
        var selin = NewStudent("Selin Çelik", "260000004@ogr.selcuk.edu.tr", "05344445566",
            "11111111110", "TR560006200000000000000004", "260000004", eem, 2026, D(2026, 9, 15), hashFactory());
        var kerem = NewStudent("Kerem Aydın", "230000005@ogr.selcuk.edu.tr", "05355556677",
            "10000000214", "TR290006200000000000000005", "230000005", bm, 2023, D(2026, 9, 1), hashFactory());
        // Mekatronik ve Metalurji bölümlerinden de öğrenci bulunsun diye (beş bölümün hepsinde kayıt olur).
        var ahmet = NewStudent("Ahmet Kılıç", "250000006@ogr.selcuk.edu.tr", "05366667788",
            "10000000382", "TR020006200000000000000006", "250000006", mek, 2025, D(2026, 9, 2), hashFactory());
        var fatma = NewStudent("Fatma Güneş", "240000007@ogr.selcuk.edu.tr", "05377778899",
            "10000000450", "TR720006200000000000000007", "240000007", met, 2024, D(2026, 9, 1), hashFactory());
        db.StudentProfiles.AddRange(burak, selin, kerem, ahmet, fatma);
        ahmet.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = kutuphane, StartDate = D(2026, 9, 2), AssignedByUser = admin });
        ahmet.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorMek, StartDate = D(2026, 9, 2), AssignedByUser = admin });
        fatma.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = lab, StartDate = D(2026, 9, 1), AssignedByUser = admin });
        fatma.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorMet, StartDate = D(2026, 9, 1), AssignedByUser = admin });

        selin.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = sekreter, StartDate = D(2026, 9, 15), AssignedByUser = admin });
        selin.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorEem, StartDate = D(2026, 9, 15), AssignedByUser = headEem });

        burak.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = dekanlik, StartDate = D(2026, 9, 1), AssignedByUser = admin });
        burak.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisor, StartDate = D(2026, 9, 1), AssignedByUser = admin });

        // Programdan ayrılan öğrenci: kayıtları silinmez, katılım dönemi kapanır.
        var keremPart = kerem.Participations.First();
        keremPart.EndDate = D(2026, 11, 20);
        keremPart.EndReason = "İlişik kesme: devamsızlık sınırının aşılması";
        db.TerminationDecisions.Add(new TerminationDecision
        {
            StudentProfile = kerem, Basis = TerminationBasis.Other, DecisionDate = D(2026, 11, 20),
            Note = "Devamsızlık nedeniyle ilişik kesildi.", LeaveDaysUsed = 5, AbsenceDays = 5,
            DecidedByUser = admin, CreatedAt = new DateTime(2026, 11, 20, 11, 0, 0, DateTimeKind.Utc)
        });
        foreach (var day in new[] { D(2026, 9, 15), D(2026, 9, 22), D(2026, 9, 29), D(2026, 10, 6), D(2026, 10, 13) })
            db.Absences.Add(new Absence { StudentProfile = kerem, Date = day, Type = AbsenceType.Unexcused, RecordedByUser = admin });

        // Mehmet'in dört ayrı planı: iki farklı yıl, iki farklı ay.
        MonthlyWorkPlan Plan(StudentProfile s, int year, int month, WorkPlanStatus status, string? note, string? review, params int[] days)
        {
            var saved = new DateTime(year, month, 1, 7, 30, 0, DateTimeKind.Utc);
            var plan = new MonthlyWorkPlan
            {
                StudentProfile = s, Year = year, Month = month, Status = status, StudentNote = note,
                LastSavedAt = saved, SubmittedAt = status.IsEffective() ? saved : null,
                ReviewNote = review
            };
            if (review is not null)
            {
                plan.ReviewedByUser = admin;
                plan.ReviewedAt = new DateTime(year, month, 3, 9, 0, 0, DateTimeKind.Utc);
            }
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { Date = D(year, month, d) });
            db.WorkPlans.Add(plan);
            return plan;
        }

        Plan(mehmet, 2026, 9, WorkPlanStatus.Submitted, null, null, 7, 9, 14, 16, 21, 23);
        var mehmetOct = Plan(mehmet, 2026, 10, WorkPlanStatus.Submitted, "Salı ve perşembe günleri dersim var.", null, 5, 7, 12, 14, 19, 21, 26, 28);
        var elifOct = Plan(elif, 2026, 10, WorkPlanStatus.Submitted, "Pazartesi öğleden sonra dersim var.", null, 5, 7, 12, 14, 19, 21);
        var ahmetOct = Plan(ahmet, 2026, 10, WorkPlanStatus.Submitted, null, null, 5, 7, 12, 14, 19, 21);
        Plan(fatma, 2026, 9, WorkPlanStatus.Submitted, null, null, 8, 10, 15, 17, 22, 24);
        var fatmaOct = Plan(fatma, 2026, 10, WorkPlanStatus.Submitted, "Salı günleri dersim var.", null, 5, 7, 12, 14);
        var burakOct = Plan(burak, 2026, 10, WorkPlanStatus.RevisionRequested, null, "Haftada en fazla 3 gün seçilebilir, planı yeniden düzenleyin.", 5, 6, 7, 8, 9);
        burakOct.Revisions.Add(new WorkPlanRevision { Action = WorkPlanAction.Submitted, Days = "2026-10-05,2026-10-06,2026-10-07,2026-10-08,2026-10-09", DayCount = 5, ByUser = burak.User, CreatedAt = new DateTime(2026, 10, 1, 7, 30, 0, DateTimeKind.Utc) });
        burakOct.Revisions.Add(new WorkPlanRevision { Action = WorkPlanAction.RevisionRequested, Note = burakOct.ReviewNote, Days = "2026-10-05,2026-10-06,2026-10-07,2026-10-08,2026-10-09", DayCount = 5, ByUser = admin, CreatedAt = new DateTime(2026, 10, 3, 9, 0, 0, DateTimeKind.Utc) });
        db.Notifications.Add(new Notification
        {
            RecipientUser = burak.User, Type = NotificationType.PlanRevisionRequested, Title = "Planınız için düzenleme istendi",
            Message = "Ekim 2026 planınızı düzenleyip yeniden gönderin. Not: " + burakOct.ReviewNote, Link = "/plan", CreatedAt = new DateTime(2026, 10, 3, 9, 0, 0, DateTimeKind.Utc)
        });

        db.StudentCourseDays.AddRange(
            new StudentCourseDay { StudentProfile = mehmet, DayOfWeek = DayOfWeek.Tuesday, Session = CourseSession.FullDay },
            new StudentCourseDay { StudentProfile = mehmet, DayOfWeek = DayOfWeek.Thursday, Session = CourseSession.Afternoon });

        // İzinler: öğrencinin seçtiği çalışma günleri (onay beklemez).
        db.LeaveRequests.AddRange(
            new LeaveRequest
            {
                StudentProfile = mehmet, Status = LeaveStatus.Approved,
                StartDate = D(2026, 10, 12), EndDate = D(2026, 10, 12), DaysCounted = 1, Reason = LeaveReason.Family,
                AppliedOn = D(2026, 10, 8)
            },
            new LeaveRequest
            {
                StudentProfile = mehmet, Status = LeaveStatus.Approved,
                StartDate = D(2026, 9, 23), EndDate = D(2026, 9, 23), DaysCounted = 1, Reason = LeaveReason.Official,
                AppliedOn = D(2026, 9, 21)
            },
            new LeaveRequest
            {
                StudentProfile = elif, Status = LeaveStatus.Approved,
                StartDate = D(2026, 10, 26), EndDate = D(2026, 10, 27), DaysCounted = 2,
                Reason = LeaveReason.Health, AppliedOn = D(2026, 10, 21)
            });

        db.Absences.Add(new Absence { StudentProfile = burak, Date = D(2026, 10, 14), Type = AbsenceType.Unexcused, Note = "Gelmedi, haber vermedi.", RecordedByUser = admin });
        db.AbsenceNotices.Add(new AbsenceNotice
        {
            StudentProfile = burak, Date = D(2026, 10, 14), Message = "Öğrenci bugün çalışma planına rağmen gelmedi.",
            AdvisorUser = advisor, CreatedAt = new DateTime(2026, 10, 14, 15, 0, 0, DateTimeKind.Utc)
        });

        // Devam: Ekim 2026'da dört oturum; Mehmet 12'sinde izinli olduğundan kaydı yok.
        var sessions = new Dictionary<int, AttendanceSession>();
        foreach (var d in new[] { 5, 7, 12, 14, 19, 21 })
            sessions[d] = new AttendanceSession
            {
                Date = D(2026, 10, d), StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0),
                Title = "Günlük devam oturumu", SecretKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)),
                CreatedByUser = admin
            };
        db.AttendanceSessions.AddRange(sessions.Values);

        void CheckIn(StudentProfile s, MonthlyWorkPlan plan, int day) => db.AttendanceRecords.Add(new AttendanceRecord
        {
            StudentProfile = s, AttendanceSession = sessions[day], Date = D(2026, 10, day),
            CheckedInAt = new DateTime(2026, 10, day, 6, 12, 0, DateTimeKind.Utc),
            WorkPlanDay = plan.Days.First(x => x.Date == D(2026, 10, day))
        });
        CheckIn(mehmet, mehmetOct, 14); CheckIn(mehmet, mehmetOct, 19); CheckIn(mehmet, mehmetOct, 21);
        CheckIn(elif, elifOct, 19); CheckIn(elif, elifOct, 21);
        CheckIn(mehmet, mehmetOct, 7);
        foreach (var day in new[] { 5, 7, 12, 14, 19 }) CheckIn(ahmet, ahmetOct, day);
        CheckIn(fatma, fatmaOct, 5); CheckIn(fatma, fatmaOct, 12);

        SeedExtras(db, admin, advisor, advisorMak, head, mehmet, elif, burak, selin, kerem, ahmet, mehmetOct, elifOct, sessions);

        // Görev ve değerlendirme: tamamlanmış bir görev (notuyla) ve açık bir görev.
        var done = new StudentTask
        {
            StudentProfile = mehmet, Title = "Laboratuvar envanter sayımı",
            Description = "Bilgisayar laboratuvarındaki cihazların sayımı ve listesi.",
            AssignedDate = D(2026, 10, 5), DueDate = D(2026, 10, 16), AssignedByUser = advisor,
            Status = StudentTaskStatus.Completed, StatusChangedAt = new DateTime(2026, 10, 15, 16, 0, 0, DateTimeKind.Utc)
        };
        done.Evaluations.Add(new TaskEvaluation
        {
            AuthorUser = advisor, Note = "Zamanında ve eksiksiz teslim edildi.", NewStatus = StudentTaskStatus.Completed,
            CreatedAt = new DateTime(2026, 10, 15, 16, 0, 0, DateTimeKind.Utc)
        });
        db.StudentTasks.AddRange(done, new StudentTask
        {
            StudentProfile = mehmet, Title = "Dönem sonu raporu hazırlığı", Description = "Dönem boyunca yapılan işlerin kısa özeti.",
            AssignedDate = D(2026, 10, 19), DueDate = D(2026, 11, 5), AssignedByUser = advisor
        });

        db.ExamPeriods.Add(new ExamPeriod { Name = "2026-2027 Güz dönemi ara sınavları", StartDate = D(2026, 11, 2), EndDate = D(2026, 11, 13) });

        SeedAllRoles(db, admin, advisor, advisorMak, advisorMek, advisorMet, advisorEem, head, headEem, headMak, headMek, headMet,
            mehmet, elif, burak, selin, ahmet, fatma, bm, eem, mak, mek, met, dekanlik, sekreter, lab, kutuphane, today, hashFactory);
    }

    /// <summary>
    /// Dört rolün (sekreter, bölüm başkanı, sorumlu personel, öğrenci) ve beş bölümün hiçbir ekranı boş kalmasın diye
    /// her öğrenciye ders günü, izin, devamsızlık, bildirim, görev ve (Kasım için) plan ekler.
    /// </summary>
    private static void SeedAllRoles(IskurAutoDbContext db, User admin, User advisor, User advisorMak, User advisorMek, User advisorMet,
        User advisorEem, User head, User headEem, User headMak, User headMek, User headMet,
        StudentProfile mehmet, StudentProfile elif, StudentProfile burak, StudentProfile selin, StudentProfile ahmet, StudentProfile fatma,
        Department bm, Department eem, Department mak, Department mek, Department met,
        WorkUnit dekanlik, WorkUnit sekreter, WorkUnit lab, WorkUnit kutuphane, DateOnly today, Func<string> hashFactory)
    {
        static DateOnly D(int y, int m, int d) => new(y, m, d);
        static DateTime T(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

        // Rapor ekranları dolu görünsün diye beş bölümden beş öğrenci daha: Ekim ve Kasım'da onaylı plan,
        // karekodla devam kayıtları, izinli ve devamsız günler. (Kimlik ve IBAN değerleri geçerli biçimde ama uydurmadır.)
        var zeynep = NewStudent("Zeynep Acar", "300000011@ogr.selcuk.edu.tr", "05381110011", "30000001172", "TR450006200000000000000008", "300000011", bm, 2024, D(2026, 9, 1), hashFactory());
        var emre = NewStudent("Emre Demir", "310000022@ogr.selcuk.edu.tr", "05382220022", "31000002220", "TR180006200000000000000009", "310000022", eem, 2025, D(2026, 9, 2), hashFactory());
        var berkay = NewStudent("Berkay Sönmez", "320000033@ogr.selcuk.edu.tr", "05383330033", "32000003378", "TR880006200000000000000010", "320000033", mak, 2024, D(2026, 9, 1), hashFactory());
        var merve = NewStudent("Merve Tuna", "330000044@ogr.selcuk.edu.tr", "05384440044", "33000004426", "TR610006200000000000000011", "330000044", mek, 2025, D(2026, 9, 2), hashFactory());
        var oguz = NewStudent("Oğuz Kara", "340000055@ogr.selcuk.edu.tr", "05385550055", "34000005574", "TR340006200000000000000012", "340000055", met, 2026, D(2026, 9, 15), hashFactory());
        db.StudentProfiles.AddRange(zeynep, emre, berkay, merve, oguz);

        void Assign(StudentProfile s, User advisorUser, WorkUnit unit, User by, DateOnly since)
        {
            s.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = unit, StartDate = since, AssignedByUser = admin });
            s.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorUser, StartDate = since, AssignedByUser = by });
        }
        Assign(zeynep, advisor, lab, head, D(2026, 9, 1));
        Assign(emre, advisorEem, kutuphane, headEem, D(2026, 9, 2));
        Assign(berkay, advisorMak, sekreter, headMak, D(2026, 9, 1));
        Assign(merve, advisorMek, dekanlik, headMek, D(2026, 9, 2));
        Assign(oguz, advisorMet, lab, headMet, D(2026, 9, 15));

        MonthlyWorkPlan ApprovedPlan(StudentProfile s, int year, int month, params int[] days)
        {
            var plan = new MonthlyWorkPlan
            {
                StudentProfile = s, Year = year, Month = month, Status = WorkPlanStatus.Submitted,
                LastSavedAt = T(year, month, 1, 8), SubmittedAt = T(year, month, 1, 8)
            };
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { Date = D(year, month, d) });
            db.WorkPlans.Add(plan);
            return plan;
        }

        // Oturumlar: Ekim'de 5, 7, 12, 14, 19, 21; Kasım'da 2, 3 ve 4 (yoksa eklenir).
        AttendanceSession SessionOn(int month, int day)
        {
            var date = D(2026, month, day);
            var existing = db.AttendanceSessions.Local.FirstOrDefault(x => x.Date == date && x.DepartmentId == null && x.Department == null);
            if (existing is not null) return existing;
            var created = new AttendanceSession
            {
                Date = date, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0), Title = "Günlük devam oturumu",
                SecretKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)), CreatedByUser = admin
            };
            db.AttendanceSessions.Add(created);
            return created;
        }
        void Attend(StudentProfile s, MonthlyWorkPlan plan, int month, params int[] days)
        {
            foreach (var d in days)
                db.AttendanceRecords.Add(new AttendanceRecord
                {
                    StudentProfile = s, AttendanceSession = SessionOn(month, d), Date = D(2026, month, d),
                    CheckedInAt = T(2026, month, d, 6, 10 + d % 40), WorkPlanDay = plan.Days.First(x => x.Date == D(2026, month, d))
                });
        }

        var zOct = ApprovedPlan(zeynep, 2026, 10, 5, 7, 12, 14, 19, 21);
        Attend(zeynep, zOct, 10, 5, 7, 12, 14, 19);
        var zNov = ApprovedPlan(zeynep, 2026, 11, 2, 4, 17, 19, 24, 26);
        Attend(zeynep, zNov, 11, 2, 4);

        var eOct = ApprovedPlan(emre, 2026, 10, 5, 7, 12, 14, 19, 21);
        Attend(emre, eOct, 10, 5, 12, 14, 21);
        var eNov = ApprovedPlan(emre, 2026, 11, 3, 4, 10, 12, 17, 19);
        Attend(emre, eNov, 11, 3, 4);

        var bOct = ApprovedPlan(berkay, 2026, 10, 5, 7, 12, 14);
        Attend(berkay, bOct, 10, 5, 7, 12, 14);
        var bNov = ApprovedPlan(berkay, 2026, 11, 2, 3, 9, 11, 16, 18);
        Attend(berkay, bNov, 11, 2, 3);

        var mOct = ApprovedPlan(merve, 2026, 10, 7, 12, 14, 19, 21);
        Attend(merve, mOct, 10, 7, 12, 19);
        var mNov = ApprovedPlan(merve, 2026, 11, 4, 6, 11, 13, 18, 20);
        Attend(merve, mNov, 11, 4);

        var oOct = ApprovedPlan(oguz, 2026, 10, 5, 7, 12, 14, 19, 21);
        Attend(oguz, oOct, 10, 5, 7, 12, 14, 19, 21);
        db.WorkPlans.Add(new MonthlyWorkPlan
        {
            StudentProfile = oguz, Year = 2026, Month = 11, Status = WorkPlanStatus.Draft, LastSavedAt = T(2026, 11, 3, 9),
            Days = { new WorkPlanDay { Date = D(2026, 11, 3) }, new WorkPlanDay { Date = D(2026, 11, 5) }, new WorkPlanDay { Date = D(2026, 11, 17) },
                     new WorkPlanDay { Date = D(2026, 11, 19) }, new WorkPlanDay { Date = D(2026, 11, 24) }, new WorkPlanDay { Date = D(2026, 11, 26) } }
        });

        // Mevcut öğrencilerin Kasım'daki ilk günleri: karekodla devam kaydı.
        var plansByStudent = db.WorkPlans.Local.Where(x => x.Year == 2026 && x.Month == 11 && x.Status.IsEffective()).ToList();
        MonthlyWorkPlan? NovPlan(StudentProfile s) => plansByStudent.FirstOrDefault(x => x.StudentProfile == s);
        if (NovPlan(mehmet) is { } mehmetNov) Attend(mehmet, mehmetNov, 11, 3);
        if (NovPlan(selin) is { } selinNov) Attend(selin, selinNov, 11, 3);
        if (NovPlan(ahmet) is { } ahmetNov) Attend(ahmet, ahmetNov, 11, 4);
        if (NovPlan(burak) is { } burakNov) Attend(burak, burakNov, 11, 4);

        // İzin ve devamsızlık: zeynep 21 Ekim'de izinli (planlı gün), berkay 9 Kasım ve emre 12 Kasım için izinli.
        db.LeaveRequests.AddRange(
            new LeaveRequest
            {
                StudentProfile = zeynep, Status = LeaveStatus.Approved,
                StartDate = D(2026, 10, 21), EndDate = D(2026, 10, 21), DaysCounted = 1, Reason = LeaveReason.Health,
                AppliedOn = D(2026, 10, 15)
            },
            new LeaveRequest
            {
                StudentProfile = berkay, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 9), EndDate = D(2026, 11, 9), DaysCounted = 1, Reason = LeaveReason.Official,
                AppliedOn = D(2026, 11, 2)
            },
            new LeaveRequest
            {
                StudentProfile = emre, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 12), EndDate = D(2026, 11, 12), DaysCounted = 1, Reason = LeaveReason.Family,
                AppliedOn = D(2026, 11, 3)
            },
            new LeaveRequest
            {
                StudentProfile = merve, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 18), EndDate = D(2026, 11, 18), DaysCounted = 1, Reason = LeaveReason.Other,
                AppliedOn = D(2026, 11, 4)
            });
        db.Absences.AddRange(
            new Absence { StudentProfile = merve, Date = D(2026, 10, 14), Type = AbsenceType.Unexcused, Note = "Gelmedi, haber vermedi.", RecordedByUser = admin });

        // Ders günleri: takvimde "Dersli gün" olarak görünür.
        db.StudentCourseDays.AddRange(
            new StudentCourseDay { StudentProfile = elif, DayOfWeek = DayOfWeek.Monday, Session = CourseSession.Afternoon },
            new StudentCourseDay { StudentProfile = burak, DayOfWeek = DayOfWeek.Wednesday, Session = CourseSession.FullDay },
            new StudentCourseDay { StudentProfile = selin, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning },
            new StudentCourseDay { StudentProfile = ahmet, DayOfWeek = DayOfWeek.Tuesday, Session = CourseSession.Morning },
            new StudentCourseDay { StudentProfile = fatma, DayOfWeek = DayOfWeek.Tuesday, Session = CourseSession.FullDay },
            new StudentCourseDay { StudentProfile = zeynep, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning },
            new StudentCourseDay { StudentProfile = emre, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Afternoon },
            new StudentCourseDay { StudentProfile = berkay, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning },
            new StudentCourseDay { StudentProfile = merve, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Afternoon },
            new StudentCourseDay { StudentProfile = oguz, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning });

        // Kasım için yeni gönderilmiş planlar (fakülte "Çalışma Planları" ekranı ve ana sayfa sayacı dolu olsun).
        void PendingPlan(StudentProfile s, string? note, params int[] days)
        {
            var plan = new MonthlyWorkPlan
            {
                StudentProfile = s, Year = 2026, Month = 11, Status = WorkPlanStatus.Submitted, StudentNote = note,
                LastSavedAt = T(2026, 11, 3, 8), SubmittedAt = T(2026, 11, 3, 8)
            };
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { Date = D(2026, 11, d) });
            db.WorkPlans.Add(plan);
        }
        PendingPlan(elif, "Pazartesi öğleden sonra dersim var.", 3, 5, 17, 19, 24, 26);
        PendingPlan(fatma, "Salı günleri dersim var.", 4, 6, 18, 20, 25, 27);

        // İzinler: her bölümde onaylı, bekleyen ve (bazılarında) reddedilmiş talep.
        db.LeaveRequests.AddRange(
            new LeaveRequest
            {
                StudentProfile = ahmet, Status = LeaveStatus.Approved,
                StartDate = D(2026, 10, 26), EndDate = D(2026, 10, 26), DaysCounted = 1, Reason = LeaveReason.Official,
                AppliedOn = D(2026, 10, 20)
            },
            new LeaveRequest
            {
                StudentProfile = ahmet, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 18), EndDate = D(2026, 11, 18), DaysCounted = 1, Reason = LeaveReason.Health,
                AppliedOn = D(2026, 11, 3)
            },
            new LeaveRequest
            {
                StudentProfile = fatma, Status = LeaveStatus.Approved,
                StartDate = D(2026, 10, 14), EndDate = D(2026, 10, 14), DaysCounted = 1, Reason = LeaveReason.Family,
                AppliedOn = D(2026, 10, 9)
            },
            new LeaveRequest
            {
                StudentProfile = fatma, Status = LeaveStatus.Cancelled,
                StartDate = D(2026, 10, 19), EndDate = D(2026, 10, 20), DaysCounted = 2, Reason = LeaveReason.Personal,
                AppliedOn = D(2026, 10, 15), CancelledByUser = admin, CancelledAt = T(2026, 10, 16, 9),
                CancelNote = "Sekreter tarafından iptal edildi: plan değişikliği yapıldı."
            },
            new LeaveRequest
            {
                StudentProfile = elif, Status = LeaveStatus.Approved,
                StartDate = D(2026, 9, 16), EndDate = D(2026, 9, 16), DaysCounted = 1, Reason = LeaveReason.Exam,
                AppliedOn = D(2026, 9, 10)
            },
            new LeaveRequest
            {
                StudentProfile = selin, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 10), EndDate = D(2026, 11, 10), DaysCounted = 1, Reason = LeaveReason.Personal,
                AppliedOn = D(2026, 11, 3)
            },
            new LeaveRequest
            {
                StudentProfile = burak, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 12), EndDate = D(2026, 11, 12), DaysCounted = 1, Reason = LeaveReason.Health,
                AppliedOn = D(2026, 11, 2)
            });

        // Devamsızlıklar (planlı günde devam kaydı bulunmayan günler) ve her sorumlu personelden bölüm başkanına bildirim.
        db.Absences.AddRange(
            new Absence { StudentProfile = ahmet, Date = D(2026, 10, 21), Type = AbsenceType.Unexcused, Note = "Yoklamada görünmedi.", RecordedByUser = admin },
            new Absence { StudentProfile = fatma, Date = D(2026, 10, 7), Type = AbsenceType.HealthReport, Note = "Sağlık raporu sonradan getirildi.", RecordedByUser = admin },
            new Absence { StudentProfile = elif, Date = D(2026, 10, 7), Type = AbsenceType.Unexcused, Note = "Çalışma yerine gelmedi.", RecordedByUser = admin });

        db.AbsenceNotices.AddRange(
            new AbsenceNotice { StudentProfile = elif, Date = D(2026, 10, 7), Message = "Öğrenci 7 Ekim'de çalışma yerine gelmedi.", AdvisorUser = advisorMak, CreatedAt = T(2026, 10, 7, 14) },
            new AbsenceNotice { StudentProfile = ahmet, Date = D(2026, 10, 21), Message = "Öğrenci 21 Ekim'de planlı olduğu halde görünmedi.", AdvisorUser = advisorMek, CreatedAt = T(2026, 10, 21, 15) },
            new AbsenceNotice { StudentProfile = fatma, Date = D(2026, 10, 7), Message = "Öğrenci rahatsızlığı nedeniyle gelemedi, rapor bekleniyor.", AdvisorUser = advisorMet, CreatedAt = T(2026, 10, 7, 13), ReadAt = T(2026, 10, 8, 9), ReadByUser = headMet },
            new AbsenceNotice { StudentProfile = selin, Date = D(2026, 10, 15), Message = "Öğrenci üst üste devamsızlık yaptı, izin hakkı doldu.", AdvisorUser = advisorEem, CreatedAt = T(2026, 10, 15, 16) });

        // Görevler: her bölümde en az bir görev; tamamlanmış olanlarda değerlendirme notu da vardır.
        StudentTask Task(StudentProfile s, User by, string title, string description, DateOnly given, DateOnly due, StudentTaskStatus status, string? note)
        {
            var t = new StudentTask
            {
                StudentProfile = s, Title = title, Description = description, AssignedDate = given, DueDate = due, AssignedByUser = by,
                Status = status
            };
            if (status != StudentTaskStatus.Open)
            {
                t.StatusChangedAt = T(due.Year, due.Month, due.Day, 15);
                t.Evaluations.Add(new TaskEvaluation { AuthorUser = by, Note = note ?? "Değerlendirildi.", NewStatus = status, CreatedAt = T(due.Year, due.Month, due.Day, 15) });
            }
            return t;
        }
        db.StudentTasks.AddRange(
            Task(selin, advisorEem, "Elektrik panosu envanteri", "Laboratuvardaki pano ve kablo malzemelerinin sayımı.", D(2026, 10, 19), D(2026, 11, 13), StudentTaskStatus.Open, null),
            Task(ahmet, advisorMek, "Mekatronik atölyesi bakım listesi", "Atölyedeki cihazların bakım takvimini çıkarma.", D(2026, 10, 5), D(2026, 10, 19), StudentTaskStatus.Completed, "Liste düzenli ve eksiksiz hazırlandı."),
            Task(ahmet, advisorMek, "Sensör deneyleri raporu", "Deney sonuçlarının kısa raporu.", D(2026, 10, 26), D(2026, 11, 12), StudentTaskStatus.Open, null),
            Task(fatma, advisorMet, "Numune etiketleme", "Metalografi numunelerinin etiketlenip dosyalanması.", D(2026, 10, 6), D(2026, 10, 20), StudentTaskStatus.Completed, "Etiketler doğru ve okunaklı."),
            Task(fatma, advisorMet, "Malzeme katalog taraması", "Tedarikçi kataloglarından fiyat listesi çıkarılması.", D(2026, 10, 21), D(2026, 11, 6), StudentTaskStatus.Open, null),
            Task(elif, advisorMak, "Atölye güvenlik formları", "Atölye girişindeki güvenlik formlarının güncellenmesi.", D(2026, 9, 14), D(2026, 9, 28), StudentTaskStatus.Completed, "Zamanında teslim edildi."),
            Task(burak, advisor, "Bilgisayar envanter kaydı", "Laboratuvar bilgisayarlarının envanter kaydı.", D(2026, 10, 27), D(2026, 11, 13), StudentTaskStatus.Open, null));

        // Karekod oturumları: bugünün oturumları (fakülte geneli ve BM bölümü) ile 3 Kasım'daki oturum.
        string Key() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
        if (!db.AttendanceSessions.Local.Any(x => x.Date == today && x.Department == null))
            db.AttendanceSessions.Add(new AttendanceSession { Date = today, StartTime = new TimeOnly(8, 30), EndTime = new TimeOnly(17, 30), Title = "Bugünkü devam oturumu (fakülte geneli)", SecretKey = Key(), CreatedByUser = admin });
        db.AttendanceSessions.AddRange(
            new AttendanceSession { Date = today, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(16, 0), Title = "Bilgisayar Mühendisliği devam oturumu", SecretKey = Key(), CreatedByUser = head, Department = bm });

        // Kayıt ve onay başvurularının izi.
        void Log(DateTime at, string email, string action, string entity, string? details)
            => db.AuditLogs.Add(new AuditLog { OccurredAt = at, UserId = null, UserEmail = email, Action = action, EntityName = entity, EntityId = null, Details = details, IpAddress = "127.0.0.1" });
        Log(T(2026, 11, 3, 8), elif.User.Email, "WorkPlan.Saved", nameof(MonthlyWorkPlan), "Kasım 2026 planı gönderildi, 6 gün seçildi");
        Log(T(2026, 11, 3, 8, 20), fatma.User.Email, "WorkPlan.Saved", nameof(MonthlyWorkPlan), "Kasım 2026 planı gönderildi, 6 gün seçildi");
        Log(T(2026, 10, 21, 10), ahmet.User.Email, "Leave.Requested", nameof(LeaveRequest), "26.10.2026 izin günü , gerekçe: Sağlık");
    }

    /// <summary>
    /// Her rolün her sayfasında ve butonunda veri görünsün diye eklenen tamamlayıcı kayıtlar:
    /// izinlerin tüm durumları, geri alınmış devamsızlık, okunmuş/okunmamış bildirim, iptal edilmiş devam,
    /// elle eklenmiş devam, tamamlanmamış görev, öğrenciye özel izin hakkı ve denetim izi.
    /// </summary>
    private static void SeedExtras(IskurAutoDbContext db, User admin, User advisor, User advisorMak, User head,
        StudentProfile mehmet, StudentProfile elif, StudentProfile burak, StudentProfile selin, StudentProfile kerem, StudentProfile ahmet,
        MonthlyWorkPlan mehmetOct, MonthlyWorkPlan elifOct, Dictionary<int, AttendanceSession> sessions)
    {
        static DateOnly D(int y, int m, int d) => new(y, m, d);
        static DateTime T(int y, int m, int d, int h, int min = 0) => new(y, m, d, h, min, 0, DateTimeKind.Utc);

        // Elif'e fakülte tarafından özel izin hakkı tanımlanmış.
        elif.LeaveDayAllowance = 12;

        // Burak izin hakkına yaklaşıyor: 3 + 5 gün izin ve 1 gün devamsızlık = 9 / 10.
        db.LeaveRequests.AddRange(
            new LeaveRequest
            {
                StudentProfile = burak, Status = LeaveStatus.Approved,
                StartDate = D(2026, 9, 8), EndDate = D(2026, 9, 10), DaysCounted = 3, Reason = LeaveReason.Family,
                AppliedOn = D(2026, 9, 4)
            },
            new LeaveRequest
            {
                StudentProfile = burak, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 23), EndDate = D(2026, 11, 27), DaysCounted = 5, Reason = LeaveReason.Health,
                AppliedOn = D(2026, 11, 19)
            },
            // Sekreterce ve öğrencinin kendisince iptal edilmiş izinler
            new LeaveRequest
            {
                StudentProfile = mehmet, Status = LeaveStatus.Cancelled,
                StartDate = D(2026, 10, 19), EndDate = D(2026, 10, 20), DaysCounted = 2, Reason = LeaveReason.Personal,
                AppliedOn = D(2026, 10, 15), CancelledByUser = admin, CancelledAt = T(2026, 10, 16, 11),
                CancelNote = "Sekreter tarafından iptal edildi: öğrenci o gün çalıştı."
            },
            new LeaveRequest
            {
                StudentProfile = mehmet, Status = LeaveStatus.Cancelled,
                StartDate = D(2026, 10, 28), EndDate = D(2026, 10, 28), DaysCounted = 1, Reason = LeaveReason.Health,
                AppliedOn = D(2026, 10, 20)
            },
            // Gelecek bir izin günü
            new LeaveRequest
            {
                StudentProfile = mehmet, Status = LeaveStatus.Approved,
                StartDate = D(2026, 11, 17), EndDate = D(2026, 11, 17), DaysCounted = 1, Reason = LeaveReason.Official,
                AppliedOn = D(2026, 10, 22)
            });

        // Geri alınmış bir devamsızlık ve okunmuş bir bildirim
        db.Absences.Add(new Absence
        {
            StudentProfile = mehmet, Date = D(2026, 10, 6), Type = AbsenceType.Unexcused, Note = "Yoklamada görünmedi.",
            RecordedByUser = admin, RevokedAt = T(2026, 10, 7, 9), RevokedByUser = admin,
            RevokeReason = "Öğrenci sağlık raporu getirdi; kayıt hatalıydı."
        });
        db.AbsenceNotices.Add(new AbsenceNotice
        {
            StudentProfile = mehmet, Date = D(2026, 10, 6), Message = "Öğrenci 6 Ekim'de çalışma yerinde görünmedi.",
            AdvisorUser = advisor, CreatedAt = T(2026, 10, 6, 14), ReadAt = T(2026, 10, 7, 8), ReadByUser = admin
        });

        // İptal edilmiş (5 Ekim) ve elle eklenmiş (Elif, 12 Ekim) devam kayıtları
        db.AttendanceRecords.Add(new AttendanceRecord
        {
            StudentProfile = mehmet, AttendanceSession = sessions[5], Date = D(2026, 10, 5), CheckedInAt = T(2026, 10, 5, 6, 20),
            WorkPlanDay = mehmetOct.Days.First(x => x.Date == D(2026, 10, 5)),
            VoidedAt = T(2026, 10, 6, 8), VoidedByUser = admin, VoidReason = "Başka bir öğrenci adına yanlışlıkla okutuldu."
        });
        db.AttendanceRecords.Add(new AttendanceRecord
        {
            StudentProfile = elif, AttendanceSession = sessions[12], Date = D(2026, 10, 12), CheckedInAt = T(2026, 10, 12, 7, 5),
            WorkPlanDay = elifOct.Days.First(x => x.Date == D(2026, 10, 12)),
            IsManual = true, ManualReason = "Telefonu arızalıydı, birimde görüldü.", CreatedByUser = admin
        });

        // Plan örnekleri: raporlar yalnızca onaylı planı saydığı için Kasım 2026 için onaylı planlar da vardır.
        MonthlyWorkPlan AddPlan(StudentProfile s, int year, int month, WorkPlanStatus status, string? note, params int[] days)
        {
            var plan = new MonthlyWorkPlan
            {
                StudentProfile = s, Year = year, Month = month, Status = status, StudentNote = note,
                LastSavedAt = T(year, month - 1, 20, 8), SubmittedAt = status.IsEffective() ? T(year, month - 1, 20, 8) : null
            };
            if (status == WorkPlanStatus.Resubmitted)
            {
                plan.ReviewedByUser = admin;
                plan.ReviewedAt = T(year, month - 1, 22, 9);
                plan.ReviewNote = "İlk haftaya bir gün daha ekleyin.";
            }
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { Date = D(year, month, d), IsLessonDay = s == mehmet && (D(year, month, d).DayOfWeek is DayOfWeek.Tuesday or DayOfWeek.Thursday), Note = null });
            db.WorkPlans.Add(plan);
            return plan;
        }
        AddPlan(selin, 2026, 10, WorkPlanStatus.Resubmitted, "İlk planım.", 6, 8, 13, 15, 20, 22);
        AddPlan(mehmet, 2026, 11, WorkPlanStatus.Submitted, null, 3, 5, 17, 19, 24, 26);
        AddPlan(selin, 2026, 11, WorkPlanStatus.Submitted, null, 3, 5, 10, 12, 17, 19);
        AddPlan(ahmet, 2026, 11, WorkPlanStatus.Submitted, null, 4, 6, 11, 13, 18, 20);
        var burakNov = AddPlan(burak, 2026, 11, WorkPlanStatus.Submitted, "Sınav haftalarında da gelebilirim.", 2, 4, 10, 12, 17, 19, 24, 26);

        // 2 Kasım Pazartesi: Burak'ın planlı günü; karekodla devam kaydı yapılmış.
        var novSession = new AttendanceSession
        {
            Date = D(2026, 11, 2), StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0),
            Title = "Günlük devam oturumu", SecretKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)),
            CreatedByUser = admin
        };
        db.AttendanceSessions.Add(novSession);
        db.AttendanceRecords.Add(new AttendanceRecord
        {
            StudentProfile = burak, AttendanceSession = novSession, Date = D(2026, 11, 2), CheckedInAt = T(2026, 11, 2, 6, 40),
            WorkPlanDay = burakNov.Days.First(x => x.Date == D(2026, 11, 2))
        });

        // Selin izin hakkını doldurdu: 6 gün izin + 1 gün izin (10 Kasım) + 3 gün devamsızlık = 10 / 10, kalan 0; yeni izin alamaz.
        db.LeaveRequests.Add(new LeaveRequest
        {
            StudentProfile = selin, Status = LeaveStatus.Approved,
            StartDate = D(2026, 10, 6), EndDate = D(2026, 10, 13), DaysCounted = 6, Reason = LeaveReason.Health,
            AppliedOn = D(2026, 10, 5)
        });
        foreach (var day in new[] { D(2026, 9, 22), D(2026, 9, 29), D(2026, 10, 15) })
            db.Absences.Add(new Absence { StudentProfile = selin, Date = day, Type = AbsenceType.Unexcused, Note = "Çalışma yerine gelmedi.", RecordedByUser = admin });

        // Görevler: tamamlanmayan ve açık
        var missed = new StudentTask
        {
            StudentProfile = burak, Title = "Arşiv dosyalarının taranması", Description = "2025 yılı yazışmalarının taranıp klasörlenmesi.",
            AssignedDate = D(2026, 9, 7), DueDate = D(2026, 9, 25), AssignedByUser = advisor,
            Status = StudentTaskStatus.NotCompleted, StatusChangedAt = T(2026, 9, 28, 13)
        };
        missed.Evaluations.Add(new TaskEvaluation
        {
            AuthorUser = advisor, Note = "Süre içinde yarısı tamamlanabildi.", NewStatus = StudentTaskStatus.NotCompleted, CreatedAt = T(2026, 9, 28, 13)
        });
        db.StudentTasks.AddRange(missed, new StudentTask
        {
            StudentProfile = elif, Title = "Yazılım laboratuvarı kurulum listesi", Description = "Laboratuvar bilgisayarlarına kurulacak programların listesi.",
            AssignedDate = D(2026, 10, 12), DueDate = D(2026, 10, 30), AssignedByUser = advisorMak
        });

        db.ExamPeriods.Add(new ExamPeriod { Name = "2025-2026 Bahar dönemi final sınavları", StartDate = D(2026, 6, 8), EndDate = D(2026, 6, 26) });

        // Denetim izi örnekleri
        void Log(DateTime at, User u, string action, string entity, int? id, string? details = null)
            => db.AuditLogs.Add(new AuditLog { OccurredAt = at, UserId = null, UserEmail = u.Email, Action = action, EntityName = entity, EntityId = id, Details = details, IpAddress = "127.0.0.1" });
        Log(T(2026, 10, 16, 11), admin, "Leave.Cancelled", nameof(LeaveRequest), null, "19.10.2026 izni iptal edildi");
        Log(T(2026, 10, 7, 9), admin, "Absence.Revoked", nameof(Absence), null, "06.10.2026 tarihli devamsızlık");
        Log(T(2026, 10, 6, 8), admin, "Attendance.Voided", nameof(AttendanceRecord), null, "Başka öğrenci adına okutulan kayıt iptal edildi");
        Log(T(2026, 10, 12, 8), admin, "Attendance.AddedManually", nameof(AttendanceRecord), null, "Telefonu arızalı olan öğrencinin devamı elle eklendi");
        Log(T(2026, 10, 14, 15), advisor, "AbsenceNotice.Sent", nameof(AbsenceNotice), null, "14.10.2026 tarihli devamsızlık bildirimi");
        Log(T(2026, 10, 3, 9), head, "Student.AdvisorAssigned", nameof(StudentProfile), null, "Sorumlu personel: Dr. Öğr. Üyesi Selahattin Alan (sicil 300001)");
        Log(T(2026, 9, 20, 10), admin, "Student.LeaveAllowanceChanged", nameof(StudentProfile), null, "Öğrenciye özel izin hakkı 12 gün olarak belirlendi. Gerekçe: Fakülte kararı");
        Log(T(2026, 10, 3, 9), admin, "WorkPlan.RevisionRequested", nameof(MonthlyWorkPlan), null, "Ekim 2026 planı için düzenleme istendi");
        Log(T(2026, 10, 22, 9), admin, "WorkPlan.Corrected", nameof(MonthlyWorkPlan), null, "Kasım 2026 planı sekreter tarafından düzeltildi, 6 gün");
        Log(T(2026, 10, 5, 13), selin.User, "Leave.Requested", nameof(LeaveRequest), null, "06.10.2026 - 13.10.2026 izin günleri , gerekçe: Sağlık");
        Log(T(2026, 10, 22, 8), mehmet.User, "Leave.Requested", nameof(LeaveRequest), null, "17.11.2026 izin günü , gerekçe: Sağlık");
        Log(T(2026, 11, 2, 9, 40), burak.User, "Attendance.CheckedIn", nameof(AttendanceRecord), null);
        Log(T(2026, 11, 20, 11), admin, "Termination.Recorded", nameof(TerminationDecision), null);
    }

    /// <summary>
    /// Üretimde ilk yönetici hesabını yapılandırmadan (user-secrets / ortam değişkeni) oluşturur:
    /// Bootstrap:AdminRegistryNumber, Bootstrap:AdminEmail ve Bootstrap:AdminPassword. Sistemde hiç FacultyAdmin yoksa çalışır.
    /// Neden: sistemde kayıt olma ekranı yoktur; ilk sekreter hesabı başka türlü oluşturulamaz.
    /// </summary>
    public static async Task EnsureBootstrapAdminAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        var registry = config["Bootstrap:AdminRegistryNumber"];
        var email = config["Bootstrap:AdminEmail"];
        var password = config["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(registry) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IskurAutoDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        if (await db.Users.AnyAsync(u => u.Role == UserRole.FacultyAdmin)) return;

        db.Users.Add(new User
        {
            FullName = "Sistem Yöneticisi",
            RegistryNumber = registry.Trim().ToUpperInvariant(),
            Email = email.Trim().ToLowerInvariant(),
            PasswordHash = hasher.Hash(password),
            Role = UserRole.FacultyAdmin
        });
        await db.SaveChangesAsync();
        logger.LogWarning("İlk sekreter hesabı oluşturuldu: sicil {Registry}. Giriş yaptıktan sonra şifreyi değiştirin.", registry);
    }

    /// <summary>Yeni öğrencilerin kaydedildiği (etkin) dönem; seed sırasında ayarlanır.</summary>
    private static ProgramTerm CurrentTerm = null!;

    /// <summary>
    /// 2025 dönemi (arşiv): Mehmet'in önceki yıl kaydı (aynı hesap) ve yalnızca o yıl katılan bir öğrenci. Dönem
    /// seçicisinden 2025 seçilince bu kayıtlar aynen görünür ama değiştirilemez; 140 günlük sınır dönemler boyunca sayılır.
    /// </summary>
    private static void Seed2025Archive(IskurAutoDbContext db, User admin, User advisor, User advisorMak, User head, StudentProfile mehmet2026,
        Department bm, Department mak, WorkUnit kutuphane, WorkUnit lab, ProgramTerm term2025, Func<string> hashFactory)
    {
        static DateOnly D(int y, int m, int d) => new(y, m, d);
        var closed = "2025-2026 program dönemi sona erdi.";

        var mehmet = new StudentProfile
        {
            ProgramTerm = term2025, User = mehmet2026.User, NationalId = mehmet2026.NationalId, Iban = mehmet2026.Iban,
            StudentNumber = mehmet2026.StudentNumber, Department = bm, RegistrationYear = mehmet2026.RegistrationYear
        };
        mehmet.Participations.Add(new ProgramParticipation { StartDate = D(2025, 9, 1), EndDate = D(2026, 6, 30), EndReason = closed });
        mehmet.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = kutuphane, StartDate = D(2025, 9, 1), AssignedByUser = admin });
        mehmet.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisor, StartDate = D(2025, 9, 1), AssignedByUser = head });

        var gizem = new StudentProfile
        {
            ProgramTerm = term2025,
            User = new User { FullName = "Gizem Yurt", Email = "220000099@ogr.selcuk.edu.tr", PhoneNumber = "05391234567", PasswordHash = hashFactory(), Role = UserRole.Student },
            NationalId = "22000099068", Iban = "TR070006200000000000000013", StudentNumber = "220000099", Department = mak, RegistrationYear = 2022
        };
        gizem.Participations.Add(new ProgramParticipation { StartDate = D(2025, 9, 15), EndDate = D(2026, 6, 30), EndReason = closed });
        gizem.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = lab, StartDate = D(2025, 9, 15), AssignedByUser = admin });
        gizem.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisorMak, StartDate = D(2025, 9, 15), AssignedByUser = admin });
        db.StudentProfiles.AddRange(mehmet, gizem);
        db.StudentCourseDays.AddRange(
            new StudentCourseDay { StudentProfile = mehmet, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Afternoon },
            new StudentCourseDay { StudentProfile = gizem, DayOfWeek = DayOfWeek.Friday, Session = CourseSession.Morning });

        MonthlyWorkPlan Plan(StudentProfile s, int month, params int[] days)
        {
            var at = new DateTime(2025, month, 1, 7, 30, 0, DateTimeKind.Utc);
            var plan = new MonthlyWorkPlan { StudentProfile = s, Year = 2025, Month = month, Status = WorkPlanStatus.Submitted, LastSavedAt = at, SubmittedAt = at };
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { Date = D(2025, month, d) });
            db.WorkPlans.Add(plan);
            return plan;
        }
        var mSep = Plan(mehmet, 9, 8, 10, 15, 17, 22, 24);
        var mOct = Plan(mehmet, 10, 6, 8, 13, 15, 20, 22, 27);
        var gOct = Plan(gizem, 10, 7, 9, 14, 16, 21, 23);

        var sessions = new Dictionary<DateOnly, AttendanceSession>();
        void Attend(StudentProfile s, MonthlyWorkPlan plan, params int[] days)
        {
            foreach (var d in days)
            {
                var date = D(2025, plan.Month, d);
                if (!sessions.TryGetValue(date, out var session))
                {
                    session = new AttendanceSession
                    {
                        Date = date, StartTime = new TimeOnly(8, 30), EndTime = new TimeOnly(9, 0), Title = "Sabah mesai karekodu",
                        SecretKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)), CreatedByUser = admin
                    };
                    sessions[date] = session;
                    db.AttendanceSessions.Add(session);
                }
                db.AttendanceRecords.Add(new AttendanceRecord
                {
                    StudentProfile = s, AttendanceSession = session, Date = date,
                    CheckedInAt = new DateTime(2025, plan.Month, d, 5, 40, 0, DateTimeKind.Utc), WorkPlanDay = plan.Days.First(x => x.Date == date)
                });
            }
        }
        Attend(mehmet, mSep, 8, 10, 15, 17, 22, 24);
        Attend(mehmet, mOct, 6, 8, 13, 15, 20, 22);
        Attend(gizem, gOct, 7, 9, 14, 21, 23);

        db.LeaveRequests.Add(new LeaveRequest
        {
            StudentProfile = mehmet, Status = LeaveStatus.Approved, StartDate = D(2025, 10, 27), EndDate = D(2025, 10, 27),
            DaysCounted = 1, Reason = LeaveReason.Exam, AppliedOn = D(2025, 10, 20)
        });
        db.LeaveRequests.Add(new LeaveRequest
        {
            StudentProfile = gizem, Status = LeaveStatus.Approved, StartDate = D(2025, 10, 16), EndDate = D(2025, 10, 16),
            DaysCounted = 1, Reason = LeaveReason.Health, AppliedOn = D(2025, 10, 13)
        });
        db.StudentTasks.Add(new StudentTask
        {
            StudentProfile = gizem, Title = "Laboratuvar envanter sayımı", Description = "Malzeme laboratuvarındaki cihazların listesi.",
            AssignedDate = D(2025, 10, 6), DueDate = D(2025, 10, 24), AssignedByUser = advisorMak,
            Status = StudentTaskStatus.Completed, StatusChangedAt = new DateTime(2025, 10, 23, 12, 0, 0, DateTimeKind.Utc)
        });
    }

    private static StudentProfile NewStudent(
        string fullName, string email, string phone, string nationalId, string iban, string studentNumber,
        Department department, int registrationYear, DateOnly start, string passwordHash)
    {
        var profile = new StudentProfile
        {
            ProgramTerm = CurrentTerm,
            User = new User { FullName = fullName, Email = email, PhoneNumber = phone, PasswordHash = passwordHash, Role = UserRole.Student },
            NationalId = nationalId,
            Iban = iban,
            StudentNumber = studentNumber,
            Department = department,
            RegistrationYear = registrationYear
        };
        profile.Participations.Add(new ProgramParticipation { StartDate = start });
        return profile;
    }
}
