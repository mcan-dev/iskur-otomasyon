using IskurAuto.Core.Constants;
using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Exceptions;
using IskurAuto.Core.Interfaces;
using IskurAuto.Core.Models;
using IskurAuto.Service.Abstractions;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Interfaces;
using IskurAuto.Service.Mapping;
using IskurAuto.Service.Validation;

namespace IskurAuto.Service.Implementations;

/// <summary>Personel hesaplarının yönetimi (belge 2.1: "Kullanıcı, bölüm, sorumlu personel ... kayıtlarını yönetme").</summary>
public class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IDepartmentRepository _departments;
    private readonly IUnitOfWork _uow;
    private readonly IPasswordHasher _hasher;
    private readonly IAuditService _audit;
    private readonly ICurrentUser _current;

    public UserService(
        IUserRepository users, IDepartmentRepository departments, IUnitOfWork uow,
        IPasswordHasher hasher, IAuditService audit, ICurrentUser current)
    {
        _users = users;
        _departments = departments;
        _uow = uow;
        _hasher = hasher;
        _audit = audit;
        _current = current;
    }

    public async Task<IReadOnlyList<UserDto>> SearchAsync(UserSearchQuery query, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin, UserRole.DepartmentHead);

        var criteria = new UserSearchCriteria
        {
            Role = query.Role,
            DepartmentId = query.DepartmentId,
            IsActive = query.IsActive,
            RegistryNumber = string.IsNullOrWhiteSpace(query.RegistryNumber) ? null : InputNormalizer.RegistryNumber(query.RegistryNumber)
        };

        // Bölüm başkanı (örn. sorumlu personel seçmek için) yalnızca kendi bölümündeki personeli listeleyebilir.
        if (_current.Role == UserRole.DepartmentHead)
            criteria.DepartmentId = _current.DepartmentId
                ?? throw new ForbiddenException("Hesabınıza bir bölüm atanmamış.");

        var users = await _users.SearchAsync(criteria, ct);
        return users.Select(u => u.ToDto()).ToList();
    }

    public async Task<UserDto> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);

        var email = InputNormalizer.Email(request.Email);
        var fullName = InputNormalizer.Name(request.FullName);
        var registry = InputNormalizer.RegistryNumber(request.RegistryNumber);
        var needsDepartment = UserRoles.NeedsDepartment(request.Role);

        var errors = new ValidationErrors();
        if (!Enum.IsDefined(request.Role) || request.Role == UserRole.Student)
            errors.Add(nameof(request.Role), "Rol fakülte sekreteri, bölüm başkanı, bölüm başkan yardımcısı veya öğretim elemanı olmalıdır. Öğrenci hesapları öğrenci ekranından açılır.");
        if (registry.Length < 3)
            errors.Add(nameof(request.RegistryNumber), "Sicil numarası en az 3 karakter olmalıdır.");
        if (fullName.Length < 2)
            errors.Add(nameof(request.FullName), "Ad soyad en az 2 karakter olmalıdır.");
        errors.Add(nameof(request.Password), PasswordPolicy.Validate(request.Password));

        string? phone = null;
        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            phone = InputNormalizer.Phone(request.PhoneNumber);
            if (!InputNormalizer.IsValidMobile(phone))
                errors.Add(nameof(request.PhoneNumber), "Geçerli bir cep telefonu numarası giriniz.");
        }

        Department? department = null;
        if (needsDepartment)
        {
            department = request.DepartmentId is int id ? await _departments.GetByIdAsync(id) : null;
            if (department is null || !department.IsActive)
                errors.Add(nameof(request.DepartmentId), "Bu rol için geçerli, aktif bir bölüm seçilmelidir.");
        }
        errors.ThrowIfAny();

        if (await _users.EmailExistsAsync(email, ct))
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir hesap zaten var.");
        if (await _users.RegistryNumberExistsAsync(registry, ct: ct))
            throw new ConflictException("Bu sicil numarasıyla kayıtlı bir personel zaten var.");

        // Bir bölümde aynı anda tek aktif bölüm başkanı olur (başkan değişirken eskisi önce pasifleştirilir).
        if (request.Role == UserRole.DepartmentHead)
            await EnsureNoActiveHeadAsync(department!.Id, ct);

        var user = new User
        {
            FullName = fullName,
            Email = email,
            RegistryNumber = registry,
            PhoneNumber = phone,
            PasswordHash = _hasher.Hash(request.Password),
            Role = request.Role,
            DepartmentId = department?.Id,      // FacultyAdmin için null
            Department = department,
            IsActive = true
        };
        await _users.AddAsync(user);

        await using var tx = await _uow.BeginTransactionAsync(ct);
        await _uow.SaveChangesAsync(ct);
        await _audit.RecordAsync(AuditActions.StaffUserCreated, nameof(User), user.Id,
            $"Personel hesabı açıldı. Rol: {TurkishText.Role(user.Role)}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return user.ToDto();
    }

    public async Task<UserDto> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);

        var user = await _users.GetWithDepartmentAsync(userId, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");

        if (user.Role == UserRole.Student)
            throw new DomainValidationException("Öğrenci hesapları, program katılımı (aktif/pasif) üzerinden yönetilir.");

        if (user.Id == _current.UserId && !isActive)
            throw new ConflictException("Kendi hesabınızı pasifleştiremezsiniz.");

        if (user.IsActive == isActive)
            return user.ToDto();

        if (isActive && user.Role == UserRole.DepartmentHead && user.DepartmentId is int deptId)
            await EnsureNoActiveHeadAsync(deptId, ct);

        user.IsActive = isActive;
        await _audit.RecordAsync(isActive ? AuditActions.UserActivated : AuditActions.UserDeactivated,
            nameof(User), user.Id, ct: ct);
        await _uow.SaveChangesAsync(ct);

        return user.ToDto();
    }

    public async Task<UserDto> UpdateStaffAsync(int userId, UpdateStaffUserRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);

        var user = await _users.GetWithDepartmentAsync(userId, ct)
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        if (user.Role == UserRole.Student)
            throw new DomainValidationException("Öğrenci bilgileri öğrenci ekranından düzenlenir.");

        var email = InputNormalizer.Email(request.Email);
        var fullName = InputNormalizer.Name(request.FullName);
        var registry = InputNormalizer.RegistryNumber(request.RegistryNumber);
        var needsDepartment = UserRoles.NeedsDepartment(request.Role);

        var errors = new ValidationErrors();
        if (!Enum.IsDefined(request.Role) || request.Role == UserRole.Student)
            errors.Add(nameof(request.Role), "Rol fakülte sekreteri, bölüm başkanı, bölüm başkan yardımcısı veya öğretim elemanı olmalıdır.");
        if (fullName.Length < 2)
            errors.Add(nameof(request.FullName), "Ad soyad en az 2 karakter olmalıdır.");
        if (registry.Length < 3)
            errors.Add(nameof(request.RegistryNumber), "Sicil numarası en az 3 karakter olmalıdır.");
        if (!string.IsNullOrEmpty(request.NewPassword))
            errors.Add(nameof(request.NewPassword), PasswordPolicy.Validate(request.NewPassword));
        if (user.Id == _current.UserId && request.Role != UserRole.FacultyAdmin)
            errors.Add(nameof(request.Role), "Kendi rolünüzü değiştiremezsiniz.");

        string? phone = null;
        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            phone = InputNormalizer.Phone(request.PhoneNumber);
            if (!InputNormalizer.IsValidMobile(phone))
                errors.Add(nameof(request.PhoneNumber), "Geçerli bir cep telefonu numarası giriniz.");
        }

        Department? department = null;
        if (needsDepartment)
        {
            department = request.DepartmentId is int id ? await _departments.GetByIdAsync(id) : null;
            if (department is null || !department.IsActive)
                errors.Add(nameof(request.DepartmentId), "Bu rol için geçerli, aktif bir bölüm seçilmelidir.");
        }
        errors.ThrowIfAny();

        if (await _users.EmailExistsExceptAsync(email, user.Id, ct))
            throw new ConflictException("Bu e-posta adresiyle kayıtlı başka bir hesap var.");
        if (await _users.RegistryNumberExistsAsync(registry, user.Id, ct))
            throw new ConflictException("Bu sicil numarasıyla kayıtlı başka bir personel var.");

        var becomesHead = request.Role == UserRole.DepartmentHead
            && user.IsActive
            && (user.Role != UserRole.DepartmentHead || user.DepartmentId != department!.Id);
        if (becomesHead)
            await EnsureNoActiveHeadAsync(department!.Id, ct);

        user.FullName = fullName;
        user.Email = email;
        user.RegistryNumber = registry;
        user.PhoneNumber = phone;
        user.Role = request.Role;
        user.DepartmentId = department?.Id;
        user.Department = department;
        if (!string.IsNullOrEmpty(request.NewPassword))
            user.PasswordHash = _hasher.Hash(request.NewPassword);

        await _audit.RecordAsync(AuditActions.StaffUserUpdated, nameof(User), user.Id,
            $"Personel bilgileri güncellendi. Rol: {TurkishText.Role(user.Role)}", ct: ct);
        await _uow.SaveChangesAsync(ct);

        return user.ToDto();
    }

    public async Task<IReadOnlyList<DepartmentManagementDto>> ListManagementAsync(CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var departments = (await _departments.FindAsync(d => d.IsActive)).OrderBy(d => d.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), ignoreCase: true)).ToList();
        var staff = await _users.SearchAsync(new UserSearchCriteria { Role = UserRole.Advisor, IsActive = true }, ct);
        return departments.Select(d => Management(d, staff)).ToList();
    }

    public async Task<DepartmentManagementDto> SetManagementAsync(int departmentId, SetDepartmentManagementRequest request, CancellationToken ct = default)
    {
        _current.RequireRole(UserRole.FacultyAdmin);
        var department = await _departments.GetByIdAsync(departmentId) ?? throw new NotFoundException("Bölüm bulunamadı.");

        var ids = (await _users.SearchAsync(new UserSearchCriteria { Role = UserRole.Advisor, DepartmentId = departmentId, IsActive = true }, ct))
            .Select(u => u.Id).ToHashSet();
        var deputyIds = (request.DeputyUserIds ?? new()).Distinct().ToList();

        var errors = new ValidationErrors();
        if (!ids.Contains(request.HeadUserId))
            errors.Add(nameof(request.HeadUserId), "Bölüm başkanını bu bölümün aktif öğretim elemanları arasından seçin.");
        if (deputyIds.Contains(request.HeadUserId))
            errors.Add(nameof(request.DeputyUserIds), "Bölüm başkanı aynı anda başkan yardımcısı olamaz.");
        if (deputyIds.Any(id => !ids.Contains(id)))
            errors.Add(nameof(request.DeputyUserIds), "Başkan yardımcılarını bu bölümün aktif öğretim elemanları arasından seçin.");
        if (deputyIds.Count > 3)
            errors.Add(nameof(request.DeputyUserIds), "En fazla 3 başkan yardımcısı seçilebilir.");
        errors.ThrowIfAny();

        var changed = new List<User>();
        foreach (var id in ids)
        {
            var user = (await _users.GetWithDepartmentAsync(id, ct))!;
            // Görevi biten kişi öğretim elemanı olarak kalır; öğrencileri ve kayıtları değişmez.
            var role = id == request.HeadUserId ? UserRole.DepartmentHead
                : deputyIds.Contains(id) ? UserRole.DeputyHead : UserRole.Advisor;
            if (user.Role != role) user.Role = role;
            changed.Add(user);
        }

        var result = Management(department, changed);
        await _audit.RecordAsync(AuditActions.ManagementChanged, nameof(Department), department.Id,
            $"{department.Name}: başkan {result.Head?.FullName}; yardımcılar: {(result.Deputies.Count == 0 ? "yok" : string.Join(", ", result.Deputies.Select(d => d.FullName)))}", ct: ct);
        await _uow.SaveChangesAsync(ct);
        return result;
    }

    private static DepartmentManagementDto Management(Department department, IEnumerable<User> staff)
    {
        var members = staff.Where(u => u.DepartmentId == department.Id).ToList();
        return new DepartmentManagementDto
        {
            DepartmentId = department.Id,
            DepartmentName = department.Name,
            Head = members.FirstOrDefault(u => u.Role == UserRole.DepartmentHead)?.ToDto(),
            Deputies = members.Where(u => u.Role == UserRole.DeputyHead).Select(u => u.ToDto()).ToList(),
            Members = members.Select(u => u.ToDto()).ToList()
        };
    }

    private async Task EnsureNoActiveHeadAsync(int departmentId, CancellationToken ct)
    {
        var heads = await _users.SearchAsync(new UserSearchCriteria
        {
            Role = UserRole.DepartmentHead,
            DepartmentId = departmentId,
            IsActive = true
        }, ct);

        if (heads.Count > 0)
            throw new ConflictException("Bu bölümde zaten aktif bir bölüm başkanı var. Başkanı değiştirmek için \"Bölüm yönetimi\" sekmesini kullanın.");
    }
}
