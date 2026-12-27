using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Data.Context;

namespace IskurAuto.API.Infrastructure;

/// <summary>
/// Geliştirme ortamı için çok sayıda gerçekçi ama UYDURMA kayıt üretir: her bölümde öğrenciler, birim ve sorumlu
/// personel atamaları, ders günleri, aylık planlar, karekodla devam kayıtları, izinler, devamsızlıklar, görevler,
/// bildirimler, ilişik kesmeler ve duyurular. Hem etkin dönem (2026-2027) hem arşiv dönemler (2024-2025, 2025-2026) doldurulur;
/// böylece her rolün her ekranı ve arşiv görünümü dolu görünür.
/// T.C. kimlik ve IBAN değerleri algoritmaya uygun üretilir ama hiçbir gerçek kişiye ait değildir.
/// Üretim sabit tohumla yapılır: her kurulumda aynı veri oluşur.
/// </summary>
internal sealed class DemoDataGenerator
{
    private static readonly string[] MaleNames =
    {
        "Ahmet", "Mehmet", "Mustafa", "Ali", "Hüseyin", "Hasan", "İbrahim", "Yusuf", "Ömer", "Murat", "Emre", "Burak", "Furkan",
        "Enes", "Berkay", "Kaan", "Onur", "Serkan", "Tolga", "Umut", "Barış", "Cem", "Doğukan", "Eren", "Halil", "İsmail",
        "Kerem", "Oğuzhan", "Recep", "Salih", "Taha", "Yasin", "Batuhan", "Alperen", "Muhammed", "Selim", "Fatih", "Abdullah"
    };

    private static readonly string[] FemaleNames =
    {
        "Ayşe", "Fatma", "Zeynep", "Elif", "Merve", "Büşra", "Esra", "Kübra", "Seda", "Tuğba", "Gizem", "Ece", "İrem",
        "Selin", "Derya", "Sena", "Melike", "Nisa", "Rabia", "Hatice", "Emine", "Şeyma", "Beyza", "Damla", "Ceren", "Aslı",
        "Gamze", "Hilal", "Sude", "Yağmur", "Zehra", "Nur", "Berra", "Eda", "Dilara", "Buse"
    };

    private static readonly string[] Surnames =
    {
        "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan",
        "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek", "Polat", "Korkmaz", "Erdoğan", "Güneş", "Aksoy",
        "Tekin", "Bulut", "Keskin", "Ünal", "Karaca", "Uçar", "Tunç", "Sarı", "Kocabaş", "Akın", "Ateş", "Bozkurt", "Kaplan",
        "Taş", "Erdem", "Altun", "Gündüz", "Toprak", "Sezer", "Durmaz", "Konya", "Karakoç", "Duman", "Çakır", "Uysal"
    };

    private static readonly string[] PhoneOperators = { "530", "531", "532", "533", "535", "536", "537", "538", "541", "542", "543", "544", "545", "505", "506", "507", "551", "552", "553", "554", "555" };

    /// <summary>Şubesi olan bankaların EFT kodları (Ziraat, Halkbank, Vakıfbank, Akbank, Garanti, İş Bankası, Yapı Kredi).</summary>
    private static readonly string[] BankCodes = { "00010", "00012", "00015", "00046", "00062", "00064", "00067" };

    private static readonly (string Title, string Description)[] TaskTemplates =
    {
        ("Laboratuvar envanter sayımı", "Laboratuvardaki cihazların seri numaralarıyla listelenmesi."),
        ("Arşiv dosyalarının düzenlenmesi", "Bölüm arşivindeki dosyaların yıllara göre sıralanıp etiketlenmesi."),
        ("Ders programı panosunun güncellenmesi", "Koridordaki ders programı ve duyuru panolarının güncellenmesi."),
        ("Kütüphane raf düzeni", "İade edilen kitapların raflara yerleştirilmesi ve raf etiketlerinin kontrolü."),
        ("Atölye güvenlik formları", "Atölye girişindeki güvenlik bilgilendirme formlarının yenilenmesi."),
        ("Sınav salonu oturma planı", "Ara sınav haftası için salon oturma planlarının hazırlanması."),
        ("Mezun anketi verilerinin girilmesi", "Kâğıt anket formlarındaki yanıtların tabloya aktarılması."),
        ("Bilgisayar kurulum listesi", "Laboratuvar bilgisayarlarına kurulacak yazılımların listelenmesi."),
        ("Etkinlik afişlerinin asılması", "Fakülte etkinlik afişlerinin binadaki panolara asılması."),
        ("Demirbaş etiketleme", "Yeni gelen demirbaşların etiketlenip kayıt defterine işlenmesi."),
        ("Numune etiketleme", "Malzeme laboratuvarındaki numunelerin etiketlenip dosyalanması."),
        ("Staj evraklarının taranması", "Staj defteri ve formlarının taranarak klasörlere kaydedilmesi."),
        ("Toplantı salonu hazırlığı", "Bölüm kurulu toplantısı için salonun ve sunum düzeninin hazırlanması."),
        ("Elektrik panosu malzeme listesi", "Laboratuvardaki pano ve kablo malzemelerinin sayımı."),
        ("Web sayfası duyuru taslakları", "Bölüm web sayfasında yayımlanacak duyuruların taslak metinlerinin hazırlanması.")
    };

    private static readonly string[] EvaluationNotes =
    {
        "Zamanında ve eksiksiz teslim edildi.", "Özenli çalıştı, teşekkür ederiz.", "Liste düzenli hazırlandı.",
        "Küçük eksikler vardı, tamamlandı.", "Beklenenden hızlı bitirildi.", "Titiz ve dikkatli bir çalışma oldu."
    };

    private readonly IskurAutoDbContext _db;
    private readonly Random _rng = new(20262027);
    private readonly Func<string> _hash;
    private readonly User _admin;
    private readonly IReadOnlyList<Department> _departments;
    private readonly IReadOnlyList<WorkUnit> _units;
    private readonly IReadOnlyDictionary<Department, User> _heads;
    private readonly IReadOnlyDictionary<Department, List<User>> _advisors;
    private readonly DateOnly _today;
    private readonly HashSet<string> _nationalIds = new();
    private readonly HashSet<DateOnly> _holidays;
    private readonly Dictionary<DateOnly, AttendanceSession> _sessions = new();
    private int _sequence = 100;
    private readonly Dictionary<Department, int> _advisorCursor = new();

    /// <summary>Her öğretim elemanının her dönemde en az bir izin, bir devamsızlık bildirimi olsun diye izlenir.</summary>
    private readonly HashSet<(User Advisor, int Year)> _covered = new();

    public DemoDataGenerator(IskurAutoDbContext db, Func<string> hash, User admin, IReadOnlyList<Department> departments,
        IReadOnlyList<WorkUnit> units, IReadOnlyDictionary<Department, User> heads, IReadOnlyDictionary<Department, List<User>> advisors,
        DateOnly today)
    {
        _db = db;
        _hash = hash;
        _admin = admin;
        _departments = departments;
        _units = units;
        _heads = heads;
        _advisors = advisors;
        _today = today;
        db.ChangeTracker.DetectChanges();
        _holidays = db.Holidays.Local.Select(h => h.Date).ToHashSet();
        foreach (var s in db.StudentProfiles.Local) _nationalIds.Add(s.NationalId);
        foreach (var s in db.AttendanceSessions.Local.Where(x => x.DepartmentId == null && x.Department == null))
            _sessions.TryAdd(s.Date, s);
    }

    private sealed class Generated
    {
        public required StudentProfile Profile { get; init; }
        public required User Advisor { get; init; }
        public required WorkUnit Unit { get; init; }
        public DateOnly Start { get; init; }
        public HashSet<DayOfWeek> FullDayCourses { get; } = new();
        public DateOnly? End { get; set; }
    }

    // ─── Dönemler ──────────────────────────────────────────────────────────

    /// <summary>Etkin dönem: her bölümde öğrenci, eylülden bugüne planlar ve kayıtlar; bugün çalışanlar da olur.</summary>
    public List<StudentProfile> SeedActiveTerm(ProgramTerm term, IReadOnlyList<StudentProfile> returning)
    {
        // Bölümün aktif sorumlu personel sayısı kadar (en az 8) öğrenci: her sorumlu personelin öğrencisi olur.
        var perDepartment = _departments
            .Select(d => Math.Max(8, _advisors.TryGetValue(d, out var l) ? l.Count + 1 : 8)).ToArray();
        var students = new List<Generated>();
        for (var i = 0; i < _departments.Count; i++)
            for (var n = 0; n < perDepartment[Math.Min(i, perDepartment.Length - 1)]; n++)
                students.Add(NewStudent(term, _departments[i], RandomStart(new DateOnly(2026, 9, 1), 25), null));

        // Geçen dönemden devam eden öğrenciler: aynı hesap, yeni dönem kaydı.
        foreach (var old in returning)
            students.Add(NewStudent(term, old.Department, RandomStart(new DateOnly(2026, 9, 1), 10), old));

        var current = new DateOnly(_today.Year, _today.Month, 1);
        var lastMonth = current < new DateOnly(2027, 6, 1) ? current : new DateOnly(2027, 6, 1);
        var nearLimit = students.OrderBy(_ => _rng.Next()).Take(5).ToList();
        var exhausted = nearLimit.Take(2).ToList();

        // Kendi isteğiyle ayrılan bir öğrenci (iş buldu): kayıtları kalır, katılımı kapanır.
        var leaver = students.First(g => !nearLimit.Contains(g) && g.Start.Month == 9);
        var leftOn = new DateOnly(2026, 11, 13);
        if (leftOn < _today) leaver.End = leftOn;

        foreach (var g in students)
        {
            var leaveTarget = exhausted.Contains(g) ? 8 : nearLimit.Contains(g) ? _rng.Next(5, 7) : _rng.Next(0, 3);
            var absenceTarget = exhausted.Contains(g) ? 2 : nearLimit.Contains(g) ? 2 : (_rng.NextDouble() < 0.3 ? 1 : 0);
            SeedHistory(g, new DateOnly(2026, 9, 1), lastMonth, leaveTarget, absenceTarget, activeTerm: true);
        }
        if (leaver.End is { } end)
            Terminate(leaver, end, TerminationBasis.StudentRequest, "Öğrenci özel sektörde işe başladığı için kendi isteğiyle ayrıldı.");

        return students.Select(g => g.Profile).ToList();
    }

    /// <summary>Arşiv dönem (ör. 2025-2026): eylülden hazirana tam yıl; dönem sonunda tüm katılımlar kapanır.</summary>
    public List<StudentProfile> SeedArchiveTerm(ProgramTerm term)
    {
        var y = term.Year;
        // Bölümün öğretim elemanı sayısından bir fazla: arşivde de her öğretim elemanının öğrencisi olur.
        var perDepartment = _departments.Select(d => Math.Max(8, _advisors.TryGetValue(d, out var l) ? l.Count + 1 : 8)).ToArray();
        var students = new List<Generated>();
        for (var i = 0; i < _departments.Count; i++)
            for (var n = 0; n < perDepartment[Math.Min(i, perDepartment.Length - 1)]; n++)
            {
                // Bir kısmı şubatta (bahar yarıyılı) katıldı.
                var start = _rng.NextDouble() < 0.4 ? RandomStart(new DateOnly(y + 1, 2, 16), 10) : RandomStart(new DateOnly(y, 9, 15), 20);
                students.Add(NewStudent(term, _departments[i], start, null));
            }

        var nearLimit = students.OrderBy(_ => _rng.Next()).Take(4).ToList();
        var dropped = students.Where(g => !nearLimit.Contains(g) && g.Start < new DateOnly(y, 10, 1)
            && students.Count(x => x.Advisor == g.Advisor) > 1).DistinctBy(g => g.Advisor).Take(2).ToList();
        var dropInfo = new List<(Generated G, DateOnly Date, TerminationBasis Basis, string Note)>();
        if (dropped.Count > 0) dropInfo.Add((dropped[0], new DateOnly(y + 1, 3, 27), TerminationBasis.StudentRequest, "Öğrenci yurt dışı değişim programına katıldığı için ayrıldı."));
        if (dropped.Count > 1) dropInfo.Add((dropped[1], new DateOnly(y + 1, 1, 8), TerminationBasis.Other, "Mezuniyet nedeniyle programdan ayrıldı."));
        foreach (var d in dropInfo) d.G.End = d.Date;

        foreach (var g in students)
        {
            var leaveTarget = nearLimit.Contains(g) ? _rng.Next(7, 9) : _rng.Next(1, 6);
            var absenceTarget = nearLimit.Contains(g) ? 2 : _rng.Next(0, 2);
            SeedHistory(g, new DateOnly(y, 9, 1), new DateOnly(y + 1, 6, 1), leaveTarget, absenceTarget, activeTerm: false);
        }
        foreach (var d in dropInfo) Terminate(d.G, d.Date, d.Basis, d.Note);

        foreach (var g in students.Where(g => g.End is null))
        {
            g.End = new DateOnly(y + 1, 6, 30);
            CloseParticipation(g, g.End.Value, $"{y}-{y + 1} program dönemi sona erdi.");
        }
        return students.Select(g => g.Profile).ToList();
    }

    /// <summary>
    /// Bu dönemin elle tanımlı öğrencilerinin geçen dönemin bahar yarıyılındaki kaydı: aynı hesap, ayrı dönem kaydı.
    /// Yalnızca bahar yarıyılı doldurulur; iki dönemin toplamı 140 günlük üst sınırın altında kalır.
    /// </summary>
    public void SeedPreviousTermFor(ProgramTerm term, IReadOnlyList<StudentProfile> current)
    {
        var y = term.Year;
        foreach (var profile in current)
        {
            var g = NewStudent(term, profile.Department, RandomStart(new DateOnly(y + 1, 2, 16), 10), profile);
            // Sorumlu öğretim elemanı geçen dönem de aynı kişiydi.
            if (profile.AdvisorAssignments.OrderByDescending(a => a.StartDate).FirstOrDefault()?.AdvisorUser is { } advisor)
            {
                g.Profile.AdvisorAssignments.First().AdvisorUser = advisor;
                g = new Generated { Profile = g.Profile, Advisor = advisor, Unit = g.Unit, Start = g.Start };
            }
            SeedHistory(g, new DateOnly(y, 9, 1), new DateOnly(y + 1, 6, 1), _rng.Next(1, 5), _rng.Next(0, 2), activeTerm: false);
            g.End = new DateOnly(y + 1, 6, 30);
            CloseParticipation(g, g.End.Value, $"{y}-{y + 1} program dönemi sona erdi.");
        }
    }

    // ─── Öğrenci ───────────────────────────────────────────────────────────

    private Generated NewStudent(ProgramTerm term, Department department, DateOnly start, StudentProfile? previous)
    {
        StudentProfile profile;
        if (previous is not null)
        {
            profile = new StudentProfile
            {
                ProgramTerm = term, User = previous.User, NationalId = previous.NationalId, Iban = previous.Iban,
                StudentNumber = previous.StudentNumber, IsEveningEducation = previous.IsEveningEducation, Department = department, RegistrationYear = previous.RegistrationYear
            };
        }
        else
        {
            var female = _rng.NextDouble() < 0.45;
            var first = female ? Pick(FemaleNames) : Pick(MaleNames);
            if (_rng.NextDouble() < 0.12) first += " " + (female ? Pick(FemaleNames) : Pick(MaleNames));
            var registration = 2022 + _rng.Next(0, 5);
            if (registration > term.Year) registration = term.Year;
            var deptIndex = Math.Max(0, IndexOf(department)) + 1;
            var number = $"{registration % 100:00}{deptIndex}{_sequence++:000000}";
            profile = new StudentProfile
            {
                ProgramTerm = term,
                User = new User
                {
                    FullName = $"{first} {Pick(Surnames)}", Email = $"{number}@ogr.selcuk.edu.tr", PhoneNumber = Phone(),
                    PasswordHash = _hash(), Role = UserRole.Student
                },
                NationalId = NationalId(), Iban = Iban(), StudentNumber = number, IsEveningEducation = _sequence % 5 == 0, Department = department, RegistrationYear = registration
            };
        }
        profile.Participations.Add(new ProgramParticipation { StartDate = start });

        var advisors = _advisors.TryGetValue(department, out var list) && list.Count > 0 ? list : _advisors.Values.First(l => l.Count > 0);
        // Sorumlu personele sırayla dağıtılır: her öğretim elemanının öğrencisi olur, kimse boşta kalmaz.
        _advisorCursor.TryGetValue(department, out var cursor);
        var advisor = advisors[cursor % advisors.Count];
        _advisorCursor[department] = cursor + 1;
        var unit = _units[_rng.Next(_units.Count)];
        var head = _heads.TryGetValue(department, out var h) ? h : _admin;
        profile.UnitAssignments.Add(new StudentUnitAssignment { WorkUnit = unit, StartDate = start, AssignedByUser = _admin });
        profile.AdvisorAssignments.Add(new AdvisorAssignment { AdvisorUser = advisor, StartDate = start, AssignedByUser = head });

        // Ders günleri: bir ya da iki gün (öğleden önce / sonra ya da tam gün).
        var courseDays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
            .OrderBy(_ => _rng.Next()).Take(_rng.Next(1, 3)).ToList();
        var generated = new Generated { Profile = profile, Advisor = advisor, Unit = unit, Start = start };
        foreach (var d in courseDays)
        {
            var session = new[] { CourseSession.FullDay, CourseSession.Morning, CourseSession.Afternoon }[_rng.Next(3)];
            if (session == CourseSession.FullDay) generated.FullDayCourses.Add(d);
            _db.StudentCourseDays.Add(new StudentCourseDay { StudentProfile = profile, DayOfWeek = d, Session = session });
        }

        _db.StudentProfiles.Add(profile);
        return generated;
    }

    /// <summary>Aylık planlar ve o planlara göre devam, izin ve devamsızlık kayıtları.</summary>
    private void SeedHistory(Generated g, DateOnly termStart, DateOnly lastMonth, int leaveTarget, int absenceTarget, bool activeTerm)
    {
        var fullDayCourses = g.FullDayCourses;
        var firstOfAdvisor = _covered.Add((g.Advisor, termStart.Year));
        if (firstOfAdvisor) (leaveTarget, absenceTarget) = (Math.Max(1, leaveTarget), Math.Max(1, absenceTarget));
        var allDays = new List<WorkPlanDay>();
        var plans = new List<MonthlyWorkPlan>();

        // Etkin dönemde gelecek ayın planı da girilmiş olur (çoğu gönderildi, bir kısmı taslak).
        var finalMonth = activeTerm && lastMonth < new DateOnly(2027, 6, 1) ? lastMonth.AddMonths(1) : lastMonth;
        for (var month = new DateOnly(termStart.Year, termStart.Month, 1); month <= finalMonth; month = month.AddMonths(1))
        {
            var isNext = month > lastMonth;
            if (isNext && _rng.NextDouble() < 0.12) break;      // gelecek ay planını henüz girmemiş
            var monthEnd = month.AddMonths(1).AddDays(-1);
            if (monthEnd < g.Start) continue;
            if (g.End is { } end && month > end) break;
            var from = g.Start > month ? g.Start : month;
            var to = g.End is { } until && until < monthEnd ? until : monthEnd;
            var days = PickDays(from, to, fullDayCourses);
            if (days.Count == 0) continue;

            var isCurrent = activeTerm && month.Year == _today.Year && month.Month == _today.Month;
            var status = WorkPlanStatus.Submitted;
            var roll = _rng.NextDouble();
            if (isCurrent && roll < 0.08) status = WorkPlanStatus.RevisionRequested;
            else if (isCurrent && roll < 0.16) status = WorkPlanStatus.Resubmitted;
            else if (!isCurrent && !isNext && roll < 0.06) status = WorkPlanStatus.Resubmitted;
            if (isNext) status = roll < 0.25 ? WorkPlanStatus.Draft : WorkPlanStatus.Submitted;

            var saved = Utc(isNext ? _today.AddDays(-_rng.Next(0, 6)) : month.AddDays(-_rng.Next(2, 6)), 9 + _rng.Next(0, 9), _rng.Next(0, 60));
            var plan = new MonthlyWorkPlan
            {
                StudentProfile = g.Profile, Year = month.Year, Month = month.Month, Status = status,
                LastSavedAt = saved, SubmittedAt = status == WorkPlanStatus.Draft ? null : saved,
                StudentNote = _rng.NextDouble() < 0.3 ? "Ders programıma göre seçtim." : null
            };
            foreach (var d in days) plan.Days.Add(new WorkPlanDay { MonthlyWorkPlan = plan, Date = d });
            var dayList = string.Join(",", days.Select(d => d.ToString("yyyy-MM-dd")));
            plan.Revisions.Add(new WorkPlanRevision
            {
                Action = status == WorkPlanStatus.Draft ? WorkPlanAction.DraftSaved : WorkPlanAction.Submitted,
                Days = dayList, DayCount = days.Count, ByUser = g.Profile.User, CreatedAt = saved
            });
            if (status is WorkPlanStatus.RevisionRequested or WorkPlanStatus.Resubmitted)
            {
                var note = Pick(new[]
                {
                    "Ders saatlerinizle çakışan günler var, lütfen düzenleyin.",
                    "Birimde o hafta yoğunluk var; haftada en fazla iki gün seçin.",
                    "Resmî tatil haftasında gün seçmişsiniz, kontrol edin."
                });
                plan.ReviewNote = note;
                plan.ReviewedByUser = _admin;
                plan.ReviewedAt = saved.AddDays(1);
                plan.Revisions.Add(new WorkPlanRevision { Action = WorkPlanAction.RevisionRequested, Note = note, Days = dayList, DayCount = days.Count, ByUser = _admin, CreatedAt = saved.AddDays(1) });
                if (status == WorkPlanStatus.Resubmitted)
                    plan.Revisions.Add(new WorkPlanRevision { Action = WorkPlanAction.Resubmitted, Days = dayList, DayCount = days.Count, ByUser = g.Profile.User, CreatedAt = saved.AddDays(2) });
            }
            _db.WorkPlans.Add(plan);
            plans.Add(plan);
            if (status != WorkPlanStatus.Draft) allDays.AddRange(plan.Days);
        }

        var past = allDays.Where(d => d.Date < _today).OrderBy(_ => _rng.Next()).ToList();
        var leaveDays = past.Take(Math.Min(leaveTarget, Math.Max(0, past.Count - 3))).ToList();
        var absenceDays = past.Except(leaveDays).Take(absenceTarget).ToList();
        var missing = past.Except(leaveDays).Except(absenceDays).Where(_ => _rng.NextDouble() < 0.015).ToList();

        foreach (var d in leaveDays) AddLeave(g, d.Date);
        foreach (var d in absenceDays) AddAbsence(g, d.Date, noticeRequired: firstOfAdvisor);

        // Gelecek bir izin günü (izin hakkı yetiyorsa).
        var future = allDays.Where(d => d.Date > _today).OrderBy(_ => _rng.Next()).FirstOrDefault();
        if (activeTerm && future is not null && leaveDays.Count + absenceDays.Count < 8 && _rng.NextDouble() < 0.3)
            AddLeave(g, future.Date);

        var skip = leaveDays.Concat(absenceDays).Concat(missing).Select(d => d.Date).ToHashSet();
        foreach (var d in allDays.Where(d => d.Date < _today && !skip.Contains(d.Date)))
            AddCheckIn(g, d);

        // Bugün: öğrencilerin bir kısmı sabah karekodu okuttu, diğerleri bekleniyor.
        var todays = allDays.FirstOrDefault(d => d.Date == _today);
        if (activeTerm && todays is not null && _rng.NextDouble() < 0.6)
            AddCheckIn(g, todays);

        SeedTasks(g, termStart, g.End ?? lastMonth.AddMonths(1).AddDays(-1));
    }

    /// <summary>
    /// Elle tanımlanmış örnek öğrencilerin (Mehmet, Burak, Zeynep…) boş kalan aylarını doldurur: planı olmayan her ay
    /// için gönderilmiş plan ve geçmiş günlerin karekod kayıtları. Var olan plan, izin ve devamsızlıklara dokunmaz;
    /// izin hakkını değiştirmemek için yeni izin ya da devamsızlık eklemez.
    /// </summary>
    public void FillGaps(IEnumerable<StudentProfile> profiles, DateOnly termStart)
    {
        _db.ChangeTracker.DetectChanges();
        var current = new DateOnly(_today.Year, _today.Month, 1);
        var lastMonth = current < new DateOnly(2027, 6, 1) ? current : new DateOnly(2027, 6, 1);
        foreach (var profile in profiles)
        {
            var participation = profile.Participations.OrderByDescending(p => p.StartDate).FirstOrDefault();
            if (participation is null) continue;
            // İlişiği kesilen örnek öğrencilerin (devamsızlık senaryosu) kayıtları olduğu gibi kalır.
            if (_db.TerminationDecisions.Local.Any(t => t.StudentProfile == profile)) continue;
            var advisor = profile.AdvisorAssignments.OrderByDescending(a => a.StartDate).FirstOrDefault()?.AdvisorUser;
            var unit = profile.UnitAssignments.OrderByDescending(a => a.StartDate).FirstOrDefault()?.WorkUnit;
            if (advisor is null || unit is null) continue;

            var g = new Generated { Profile = profile, Advisor = advisor, Unit = unit, Start = participation.StartDate, End = participation.EndDate };
            foreach (var c in _db.StudentCourseDays.Local.Where(c => c.StudentProfile == profile && c.Session == CourseSession.FullDay))
                g.FullDayCourses.Add(c.DayOfWeek);

            var plans = _db.WorkPlans.Local.Where(p => p.StudentProfile == profile).ToList();
            var busy = _db.LeaveRequests.Local.Where(l => l.StudentProfile == profile).Select(l => l.StartDate)
                .Concat(_db.Absences.Local.Where(a => a.StudentProfile == profile).Select(a => a.Date))
                .Concat(_db.AttendanceRecords.Local.Where(r => r.StudentProfile == profile).Select(r => r.Date))
                .ToHashSet();

            for (var month = new DateOnly(termStart.Year, termStart.Month, 1); month <= lastMonth; month = month.AddMonths(1))
            {
                if (plans.Any(p => p.Year == month.Year && p.Month == month.Month)) continue;
                var monthEnd = month.AddMonths(1).AddDays(-1);
                if (monthEnd < g.Start) continue;
                if (g.End is { } end && month > end) break;
                var from = g.Start > month ? g.Start : month;
                var to = g.End is { } until && until < monthEnd ? until : monthEnd;
                var days = PickDays(from, to, g.FullDayCourses).Where(d => !busy.Contains(d)).ToList();
                if (days.Count == 0) continue;

                var saved = Utc(month.AddDays(-3), 10, _rng.Next(0, 60));
                var plan = new MonthlyWorkPlan
                {
                    StudentProfile = profile, Year = month.Year, Month = month.Month, Status = WorkPlanStatus.Submitted,
                    LastSavedAt = saved, SubmittedAt = saved
                };
                foreach (var d in days) plan.Days.Add(new WorkPlanDay { MonthlyWorkPlan = plan, Date = d });
                plan.Revisions.Add(new WorkPlanRevision
                {
                    Action = WorkPlanAction.Submitted, Days = string.Join(",", days.Select(d => d.ToString("yyyy-MM-dd"))),
                    DayCount = days.Count, ByUser = profile.User, CreatedAt = saved
                });
                _db.WorkPlans.Add(plan);
                foreach (var d in plan.Days.Where(d => d.Date < _today && _rng.NextDouble() > 0.03))
                    AddCheckIn(g, d);
            }

            if (!_db.StudentTasks.Local.Any(t => t.StudentProfile == profile))
                SeedTasks(g, termStart, g.End ?? lastMonth.AddMonths(1).AddDays(-1));
        }
    }

    private List<DateOnly> PickDays(DateOnly from, DateOnly to, HashSet<DayOfWeek> busy)
    {
        var result = new List<DateOnly>();
        var preferred = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday }
            .Where(d => !busy.Contains(d)).OrderBy(_ => _rng.Next()).ToList();
        if (preferred.Count == 0) return result;
        var perWeek = Math.Min(preferred.Count, _rng.NextDouble() < 0.6 ? 3 : 2);
        var chosen = preferred.Take(perWeek).ToHashSet();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            if (!chosen.Contains(d.DayOfWeek) || _holidays.Contains(d)) continue;
            result.Add(d);
            if (result.Count >= 14) break;
        }
        return result;
    }

    private void AddCheckIn(Generated g, WorkPlanDay day)
    {
        if (!_sessions.TryGetValue(day.Date, out var session))
        {
            session = new AttendanceSession
            {
                Date = day.Date, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(17, 30), Title = "Günlük devam oturumu",
                SecretKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24)), CreatedByUser = _admin,
                ClosedAt = day.Date < _today ? Utc(day.Date, 15, 0) : null
            };
            _sessions[day.Date] = session;
            _db.AttendanceSessions.Add(session);
        }
        _db.AttendanceRecords.Add(new AttendanceRecord
        {
            StudentProfile = g.Profile, AttendanceSession = session, Date = day.Date, WorkPlanDay = day,
            CheckedInAt = Utc(day.Date, 5, _rng.Next(0, 55))     // yerel saatle 08:00-08:55
        });
    }

    private void AddLeave(Generated g, DateOnly date)
    {
        var reason = new[] { LeaveReason.Health, LeaveReason.Health, LeaveReason.Family, LeaveReason.Exam, LeaveReason.Official, LeaveReason.Personal, LeaveReason.Other }[_rng.Next(7)];
        var applied = date.AddDays(-_rng.Next(1, 8));
        if (applied < g.Start) applied = g.Start;
        if (applied > _today) applied = _today;      // ileri tarihli izin de en geç bugün alınmıştır
        _db.LeaveRequests.Add(new LeaveRequest
        {
            StudentProfile = g.Profile, Status = LeaveStatus.Approved, StartDate = date, EndDate = date, DaysCounted = 1,
            Reason = reason, AppliedOn = applied
        });
        if (date >= _today.AddDays(-10))
            _db.Notifications.Add(new Notification
            {
                RecipientUser = g.Advisor, Type = NotificationType.LeaveTaken, Title = "Öğrenciniz izin aldı",
                Message = $"{g.Profile.User.FullName} {date:dd.MM.yyyy} için izin aldı.", Link = "/izinler",
                ReadAt = _rng.NextDouble() < 0.5 ? Utc(_today, 7, 0) : null
            });
    }

    private void AddAbsence(Generated g, DateOnly date, bool noticeRequired = false)
    {
        var health = !noticeRequired && _rng.NextDouble() < 0.35;
        _db.Absences.Add(new Absence
        {
            StudentProfile = g.Profile, Date = date, Type = health ? AbsenceType.HealthReport : AbsenceType.Unexcused,
            Note = health ? "Sağlık raporu getirdi." : Pick(new[] { "Gelmedi, haber vermedi.", "Yoklamada görünmedi.", "Çalışma yerine gelmedi." }),
            RecordedByUser = _admin
        });
        if (!health)
            _db.AbsenceNotices.Add(new AbsenceNotice
            {
                StudentProfile = g.Profile, Date = date, AdvisorUser = g.Advisor, CreatedAt = Utc(date, 13, 0),
                Message = $"Öğrenci {date:dd.MM.yyyy} tarihinde planlı olduğu halde çalışma yerine gelmedi.",
                ReadAt = date < _today.AddDays(-14) ? Utc(date.AddDays(1), 8, 0) : null,
                ReadByUser = date < _today.AddDays(-14) ? (_heads.TryGetValue(g.Profile.Department, out var h) ? h : null) : null
            });
    }

    private void SeedTasks(Generated g, DateOnly termStart, DateOnly termEnd)
    {
        var count = _rng.Next(1, 4);
        var first = g.Start > termStart ? g.Start : termStart;
        var span = Math.Max(14, termEnd.DayNumber - first.DayNumber - 14);
        var isFirst = true;
        foreach (var (title, description) in TaskTemplates.OrderBy(_ => _rng.Next()).Take(count))
        {
            // İlk görev dönemin başında verilir: her öğrencinin görev ekranı dolu olur.
            var given = first.AddDays(_rng.Next(0, isFirst ? 21 : span));
            isFirst = false;
            var due = given.AddDays(_rng.Next(7, 18));
            var task = new StudentTask
            {
                StudentProfile = g.Profile, Title = title, Description = description, AssignedDate = given, DueDate = due,
                AssignedByUser = g.Advisor, Status = StudentTaskStatus.Open
            };
            if (due < _today)
            {
                var completed = _rng.NextDouble() < 0.85;
                task.Status = completed ? StudentTaskStatus.Completed : StudentTaskStatus.NotCompleted;
                task.StatusChangedAt = Utc(due, 12, 0);
                task.Evaluations.Add(new TaskEvaluation
                {
                    AuthorUser = g.Advisor, NewStatus = task.Status, CreatedAt = Utc(due, 12, 0),
                    Note = completed ? Pick(EvaluationNotes) : "Süresi içinde teslim edilmedi."
                });
            }
            if (given <= _today) _db.StudentTasks.Add(task);
        }
    }

    private void Terminate(Generated g, DateOnly date, TerminationBasis basis, string note)
    {
        g.End = date;
        CloseAll(g, date, basis == TerminationBasis.StudentRequest ? "İlişik kesme: öğrencinin isteği" : "İlişik kesme");
        var leaves = _db.LeaveRequests.Local.Count(l => l.StudentProfile == g.Profile && l.StartDate <= date);
        var absences = _db.Absences.Local.Count(a => a.StudentProfile == g.Profile && a.Date <= date);
        _db.TerminationDecisions.Add(new TerminationDecision
        {
            StudentProfile = g.Profile, Basis = basis, DecisionDate = date, Note = note, LeaveDaysUsed = leaves, AbsenceDays = absences,
            DecidedByUser = _admin, CreatedAt = Utc(date, 9, 0)
        });

    }

    /// <summary>
    /// Dönem arşive geçerken yalnızca katılım kapanır (uygulamadaki gibi); birim ve sorumlu personel ataması durur ki
    /// arşivde öğretim elemanı kendi öğrencilerini görebilsin.
    /// </summary>
    private static void CloseParticipation(Generated g, DateOnly end, string reason)
    {
        foreach (var p in g.Profile.Participations.Where(p => p.EndDate is null))
        {
            p.EndDate = end;
            p.EndReason = reason;
        }
    }

    private static void CloseAll(Generated g, DateOnly end, string reason)
    {
        CloseParticipation(g, end, reason);
        foreach (var u in g.Profile.UnitAssignments.Where(u => u.EndDate is null)) u.EndDate = end;
        foreach (var a in g.Profile.AdvisorAssignments.Where(a => a.EndDate is null)) a.EndDate = end;
    }

    // ─── Duyurular ─────────────────────────────────────────────────────────

    /// <summary>Dönemin duyuruları; alıcılar yayım anındaki öğrenci ve personelden belirlenir.</summary>
    public void SeedAnnouncements(ProgramTerm term, IReadOnlyList<StudentProfile> termStudents, IReadOnlyList<User> staff,
        IEnumerable<(DateOnly Date, string Title, string Body, AnnouncementAudience Audience, Department? Department, WorkUnit? Unit)> items,
        int notifyLatest)
    {
        var list = items.Where(i => i.Date <= _today).OrderBy(i => i.Date).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var (date, title, body, audience, department, unit) = list[i];
            var recipients = new HashSet<User>();
            var students = termStudents.Where(s => s.Participations.Any(p => p.StartDate <= date && (p.EndDate is null || p.EndDate >= date)));
            if (audience is AnnouncementAudience.Everyone or AnnouncementAudience.Students)
                foreach (var s in students.Where(s => (department is null && unit is null) || s.Department == department
                             || s.UnitAssignments.Any(u => u.WorkUnit == unit && u.StartDate <= date && (u.EndDate is null || u.EndDate >= date))))
                    recipients.Add(s.User);
            if (audience is AnnouncementAudience.Everyone or AnnouncementAudience.Staff)
            {
                foreach (var u in staff.Where(u => u.IsActive && u != _admin && ((department is null && unit is null) || u.Department == department)))
                    recipients.Add(u);
                if (unit is not null)
                    foreach (var s in students.Where(s => s.UnitAssignments.Any(u => u.WorkUnit == unit)))
                        foreach (var a in s.AdvisorAssignments.Where(a => a.StartDate <= date && (a.EndDate is null || a.EndDate >= date)))
                            recipients.Add(a.AdvisorUser);
            }
            if (recipients.Count == 0) continue;

            var announcement = new Announcement
            {
                ProgramTerm = term, Title = title, Body = body, Audience = audience, CreatedByUser = _admin,
                PublishedAt = Utc(date, 7, 30), RecipientCount = recipients.Count
            };
            if (department is not null) announcement.Targets.Add(new AnnouncementTarget { Department = department });
            if (unit is not null) announcement.Targets.Add(new AnnouncementTarget { WorkUnit = unit });
            foreach (var r in recipients) announcement.Recipients.Add(new AnnouncementRecipient { User = r });
            _db.Announcements.Add(announcement);

            if (i >= list.Count - notifyLatest)
                foreach (var r in recipients)
                    _db.Notifications.Add(new Notification
                    {
                        RecipientUser = r, Type = NotificationType.Announcement, Title = $"Duyuru: {title}",
                        Message = body.Length > 300 ? body[..297] + "..." : body, Link = "/duyurular"
                    });
        }
    }

    // ─── Yardımcılar ───────────────────────────────────────────────────────

    private DateOnly RandomStart(DateOnly from, int spreadDays)
    {
        var d = from.AddDays(_rng.Next(0, spreadDays));
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || _holidays.Contains(d)) d = d.AddDays(1);
        return d;
    }

    private int IndexOf(Department d)
    {
        for (var i = 0; i < _departments.Count; i++) if (_departments[i] == d) return i;
        return -1;
    }

    private T Pick<T>(IReadOnlyList<T> items) => items[_rng.Next(items.Count)];

    private string Phone() => $"0{Pick(PhoneOperators)}{_rng.Next(0, 10_000_000):0000000}";

    /// <summary>Resmî algoritmaya uygun (ama uydurma) T.C. kimlik numarası; aynı dönemde tekrar etmez.</summary>
    private string NationalId()
    {
        while (true)
        {
            var d = new int[11];
            d[0] = _rng.Next(1, 10);
            for (var i = 1; i < 9; i++) d[i] = _rng.Next(0, 10);
            var tenth = ((d[0] + d[2] + d[4] + d[6] + d[8]) * 7 - (d[1] + d[3] + d[5] + d[7])) % 10;
            d[9] = tenth < 0 ? tenth + 10 : tenth;
            d[10] = d.Take(10).Sum() % 10;
            var value = string.Concat(d);
            if (_nationalIds.Add(value)) return value;
        }
    }

    /// <summary>Şubeli bir bankanın koduyla, mod-97 kontrol haneleri doğru (ama uydurma) IBAN.</summary>
    private string Iban()
    {
        var bban = Pick(BankCodes) + "0" + string.Concat(Enumerable.Range(0, 16).Select(_ => _rng.Next(0, 10)));
        // TR = 29 27; kontrol hanesi: 98 - (BBAN + "292700") mod 97
        var remainder = 0;
        foreach (var ch in bban + "292700") remainder = (remainder * 10 + (ch - '0')) % 97;
        return $"TR{98 - remainder:00}{bban}";
    }

    private static DateTime Utc(DateOnly date, int hour, int minute) => new(date.Year, date.Month, date.Day, hour, minute, 0, DateTimeKind.Utc);
}
