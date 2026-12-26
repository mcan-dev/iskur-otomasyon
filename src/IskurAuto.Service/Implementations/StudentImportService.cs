using System.Collections.Concurrent;
using System.Security.Cryptography;
using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Import;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Reports;
using IskurAuto.Service.Validation;

namespace IskurAuto.Service.Implementations;

/// <summary>
/// İŞKUR'da çalışacak öğrencilerin listeden toplu eklenmesi. Öğrenciler listedeki bölümlerine yazılır;
/// çalışma birimi ve sorumlu personel sonradan atanır.
/// </summary>
public class StudentImportService : IStudentImportService
{
    private readonly IStudentRepository _students;
    private readonly IUserRepository _users;
    private readonly IDepartmentRepository _departments;
    private readonly IProgramTermRepository _terms;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;

    public StudentImportService(IStudentRepository students, IUserRepository users, IDepartmentRepository departments,
        IProgramTermRepository terms, IPasswordHasher hasher, IUnitOfWork uow, IClock clock, IAuditService audit, ICurrentUser current)
    {
        _students = students;
        _users = users;
        _departments = departments;
        _terms = terms;
        _hasher = hasher;
        _uow = uow;
        _clock = clock;
        _audit = audit;
        _current = current;
    }

    public async Task<StudentImportPreviewDto> PreviewAsync(byte[] content, string fileName, bool forNewTerm, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var departments = await ActiveDepartmentsAsync();
        var rows = PlacementListParser.Parse(SpreadsheetReader.Read(content, fileName), departments);
        return await CheckRowsAsync(rows, departments, forNewTerm, ct);
    }

    public async Task<StudentImportPreviewDto> CheckAsync(StudentImportRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        return await CheckRowsAsync(request.Rows, await ActiveDepartmentsAsync(), request.ForNewTerm, ct);
    }

    public async Task<StudentImportResultDto> ImportAsync(StudentImportRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var term = await _terms.GetActiveAsync(ct)
            ?? throw new ConflictException("Etkin program dönemi yok. Önce yeni dönemi açın.");

        var departments = await ActiveDepartmentsAsync();
        var preview = await CheckRowsAsync(request.Rows, departments, forNewTerm: false, ct);
        var ready = preview.Rows.Where(r => r.Problems.Count == 0).ToList();
        if (ready.Count == 0)
            throw new DomainValidationException(nameof(request.Rows), "Eklenebilecek öğrenci yok. Listedeki uyarıları düzeltin.");

        var accounts = (await _users.ListByEmailsAsync(ready.Select(r => StudentService.StudentEmail(r.StudentNumber)).ToList(), ct))
            .ToDictionary(u => u.Email);
        var previous = await _students.LatestProfilesAsync(accounts.Values.Select(u => u.Id).ToList(), ct);
        var usedNationalIds = ready.Where(r => r.NationalId is not null).Select(r => r.NationalId!).ToHashSet();

        // Şifre özetleme bilerek yavaştır; yeni hesaplar için çekirdeklere bölünür.
        var passwords = ready.Where(r => !accounts.ContainsKey(StudentService.StudentEmail(r.StudentNumber)))
            .ToDictionary(r => r.StudentNumber, _ => NewPassword());
        var hashes = new ConcurrentDictionary<string, string>();
        Parallel.ForEach(passwords, new ParallelOptions { CancellationToken = ct }, p => hashes[p.Key] = _hasher.Hash(p.Value));

        var start = _clock.Today > term.StartDate ? _clock.Today : term.StartDate;
        foreach (var row in ready)
        {
            var email = StudentService.StudentEmail(row.StudentNumber);
            var profile = new StudentProfile
            {
                ProgramTermId = term.Id,
                StudentNumber = row.StudentNumber,
                NationalId = row.NationalId,
                DepartmentId = row.DepartmentId!.Value,
                IsEveningEducation = row.IsEveningEducation,
                RegistrationYear = RegistrationYear(row.StudentNumber)
            };
            if (accounts.TryGetValue(email, out var user))
            {
                // Geçen dönem de programdaydı: şifresi, T.C. kimlik numarası ve IBAN'ı korunur.
                user.FullName = row.FullName;
                user.PhoneNumber = row.PhoneNumber ?? user.PhoneNumber;
                user.IsActive = true;
                if (previous.TryGetValue(user.Id, out var last))
                {
                    if (profile.NationalId is null && last.NationalId is not null && usedNationalIds.Add(last.NationalId))
                        profile.NationalId = last.NationalId;
                    profile.Iban = last.Iban;
                    profile.RegistrationYear = last.RegistrationYear;
                }
                profile.User = user;
            }
            else
            {
                profile.User = new User
                {
                    FullName = row.FullName, Email = email, PhoneNumber = row.PhoneNumber, Role = UserRole.Student,
                    PasswordHash = hashes[row.StudentNumber], IsActive = true
                };
            }
            profile.Participations.Add(new ProgramParticipation { StartDate = start });
            await _students.AddAsync(profile);
        }

        await _audit.RecordAsync(AuditActions.StudentsImported, nameof(StudentProfile),
            details: $"Listeden {ready.Count} öğrenci eklendi ({ready.Count - passwords.Count} öğrencinin önceki hesabı kullanıldı).", ct: ct);
        await _uow.SaveChangesAsync(ct);   // tek işlem: hata olursa hiçbiri kaydedilmez

        return new StudentImportResultDto
        {
            Created = passwords.Count,
            Returning = ready.Count - passwords.Count,
            Skipped = preview.Rows.Where(r => r.Problems.Count > 0).ToList(),
            AccountsFile = passwords.Count == 0 ? null : ReportFileWriter.ToXlsx(new ReportTable
            {
                Title = "Giriş bilgileri",
                Columns = new[] { "Ad soyad", "Öğrenci no", "Bölüm", "Giriş e-postası", "İlk giriş şifresi" },
                Rows = ready.Where(r => passwords.ContainsKey(r.StudentNumber)).Select(r => (IReadOnlyList<object?>)new object?[]
                {
                    r.FullName, r.StudentNumber, departments.First(d => d.Id == r.DepartmentId).Name,
                    StudentService.StudentEmail(r.StudentNumber), passwords[r.StudentNumber]
                }).ToList()
            })
        };
    }

    private async Task<List<Department>> ActiveDepartmentsAsync()
        => (await _departments.FindAsync(d => d.IsActive)).ToList();

    private async Task<StudentImportPreviewDto> CheckRowsAsync(List<StudentImportRowDto> rows, IReadOnlyList<Department> departments,
        bool forNewTerm, CancellationToken ct)
    {
        foreach (var row in rows)
        {
            row.Problems = new List<string>();
            row.FullName = InputNormalizer.Name(row.FullName);
            row.StudentNumber = new string((row.StudentNumber ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
            row.NationalId = StudentService.NullIfEmpty(row.NationalId);
            row.PhoneNumber = StudentService.NullIfEmpty(row.PhoneNumber) is { } phone ? InputNormalizer.Phone(phone) : null;
        }

        var accounts = (await _users.ListByEmailsAsync(rows.Where(r => r.StudentNumber.Length > 0)
            .Select(r => StudentService.StudentEmail(r.StudentNumber)).Distinct().ToList(), ct)).ToDictionary(u => u.Email);
        var term = forNewTerm ? null : await _terms.GetActiveAsync(ct);
        var existing = term is null ? Array.Empty<(string Number, string? NationalId)>() : await _students.ListIdentitiesAsync(term.Id, ct);
        var takenNumbers = existing.Select(e => e.Number).ToHashSet();
        var takenIds = existing.Where(e => e.NationalId is not null).Select(e => e.NationalId!).ToHashSet();
        var sameNumber = rows.Where(r => r.StudentNumber.Length > 0).GroupBy(r => r.StudentNumber).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        var sameId = rows.Where(r => r.NationalId is not null).GroupBy(r => r.NationalId!).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();

        foreach (var row in rows)
        {
            if (row.FullName.Length < 2) row.Problems.Add("Ad soyad yok");
            if (row.DepartmentId is null || departments.All(d => d.Id != row.DepartmentId))
            {
                row.DepartmentId = null;
                row.Problems.Add("Bölüm seçin");
            }
            if (row.StudentNumber.Length == 0) row.Problems.Add("Öğrenci no yok");
            else if (row.StudentNumber.Length is < 3 or > 9 || !row.StudentNumber.All(char.IsAsciiLetterOrDigit)) row.Problems.Add("Öğrenci no geçersiz");
            else if (sameNumber.Contains(row.StudentNumber)) row.Problems.Add("Öğrenci no listede birden çok kez var");
            else if (takenNumbers.Contains(row.StudentNumber)) row.Problems.Add("Bu dönemde zaten kayıtlı");
            if (row.NationalId is { } id)
            {
                if (!NationalIdValidator.IsValid(id)) row.Problems.Add("T.C. kimlik no geçersiz");
                else if (sameId.Contains(id)) row.Problems.Add("T.C. kimlik no listede birden çok kez var");
                else if (takenIds.Contains(id)) row.Problems.Add("T.C. kimlik no bu dönemde kayıtlı");
            }
            if (row.PhoneNumber is { } number && !InputNormalizer.IsValidMobile(number)) row.Problems.Add("Telefon geçersiz");

            var account = row.StudentNumber.Length > 0 ? accounts.GetValueOrDefault(StudentService.StudentEmail(row.StudentNumber)) : null;
            row.IsReturning = account is not null;
            if (account is not null && account.Role != UserRole.Student) row.Problems.Add("Bu adres bir personel hesabına ait");
        }

        return new StudentImportPreviewDto
        {
            Rows = rows,
            Ready = rows.Count(r => r.Problems.Count == 0),
            WithProblems = rows.Count(r => r.Problems.Count > 0)
        };
    }

    /// <summary>Öğrenci numarasının ilk iki hanesi kayıt yılıdır (24… → 2024); uymuyorsa içinde bulunulan yıl.</summary>
    private int RegistrationYear(string studentNumber)
    {
        var year = _clock.Today.Year;
        return studentNumber.Length == 9 && int.TryParse(studentNumber[..2], out var yy) && 2000 + yy >= year - 12 && 2000 + yy <= year
            ? 2000 + yy : year;
    }

    /// <summary>Karıştırılan karakterler (0/O, 1/l) olmadan 10 karakterlik rastgele ilk şifre.</summary>
    private static string NewPassword() => RandomNumberGenerator.GetString("ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789", 10);
}
