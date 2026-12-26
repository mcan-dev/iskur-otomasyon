using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Service.Common;
using IskurAuto.Service.DTOs;

namespace IskurAuto.Service.Mapping;

/// <summary>
/// Entity → DTO dönüşümleri tek yerde. Elle yazıldı (AutoMapper yok): kod küçük, dönüşüm açıkça
/// okunur ve hangi alanın dışarı çıktığı gözle denetlenebilir (özellikle PasswordHash çıkmamalı).
/// </summary>
public static class Mappers
{
    public static UserDto ToDto(this User u) => new()
    {
        Id = u.Id,
        FullName = u.FullName,
        Email = u.Email,
        RegistryNumber = u.RegistryNumber,
        PhoneNumber = u.PhoneNumber,
        Role = u.Role.ToString(),
        DepartmentId = u.DepartmentId,
        DepartmentName = u.Department?.Name,
        IsActive = u.IsActive
    };

    /// <summary>Oturum yanıtı: yetki rolü, seçili görev ve geçiş yapılabilen görevler.</summary>
    public static UserDto ToSessionDto(this User u, UserRole acting)
    {
        var dto = u.ToDto();
        dto.Role = UserRoles.Permission(acting).ToString();
        dto.ActingRole = acting.ToString();
        dto.AvailableRoles = UserRoles.AvailableFor(u.Role).Select(r => r.ToString()).ToList();
        return dto;
    }

    public static DepartmentDto ToDto(this Department d)
        => new() { Id = d.Id, Name = d.Name, Code = d.Code, IsActive = d.IsActive };

    public static WorkUnitDto ToDto(this WorkUnit w)
        => new() { Id = w.Id, Name = w.Name, Description = w.Description, IsExternal = w.IsExternal, IsActive = w.IsActive };

    public static AuditLogDto ToDto(this AuditLog a) => new()
    {
        Id = a.Id,
        OccurredAt = a.OccurredAt,
        UserId = a.UserId,
        UserEmail = a.UserEmail,
        Action = a.Action,
        EntityName = a.EntityName,
        EntityId = a.EntityId,
        Details = a.Details,
        IpAddress = a.IpAddress
    };

    /// <summary>Liste satırı: TC her zaman maskeli.</summary>
    public static StudentSummaryDto ToSummary(this StudentProfile s) => new()
    {
        Id = s.Id,
        FullName = s.User.FullName,
        StudentNumber = s.StudentNumber,
        MaskedNationalId = PersonalDataMasker.MaskNationalId(s.NationalId),
        DepartmentId = s.DepartmentId,
        DepartmentName = s.Department.Name,
        RegistrationYear = s.RegistrationYear,
        IsActive = s.IsActive,
        CurrentUnitName = s.CurrentUnitAssignment?.WorkUnit.Name,
        CurrentAdvisorName = s.CurrentAdvisorAssignment?.AdvisorUser.FullName
    };

    /// <param name="revealPersonalData">true ise TC ve IBAN ham; false ise maskeli döner.</param>
    /// <summary>
    /// Öğrenci ayrıntısı. IBAN yalnızca öğrencinin kendisine tam gösterilir; personel ekranlarında (fakülte sekreteri dahil)
    /// her zaman kısıtlıdır. Tam IBAN'ı yalnızca fakülte sekreteri Excel/CSV dökümünde görür.
    /// </summary>
    public static StudentDetailDto ToDetail(this StudentProfile s, bool revealPersonalData, bool revealIban = false) => new()
    {
        LeaveDayAllowance = s.LeaveDayAllowance,
        Id = s.Id,
        UserId = s.UserId,
        FullName = s.User.FullName,
        Email = s.User.Email,
        PhoneNumber = s.User.PhoneNumber,
        IsPersonalDataMasked = !revealPersonalData,
        IsEveningEducation = s.IsEveningEducation,
        NationalId = revealPersonalData ? s.NationalId ?? string.Empty : PersonalDataMasker.MaskNationalId(s.NationalId),
        Iban = revealIban ? s.Iban : PersonalDataMasker.MaskIban(s.Iban),
        StudentNumber = s.StudentNumber,
        DepartmentId = s.DepartmentId,
        DepartmentName = s.Department.Name,
        RegistrationYear = s.RegistrationYear,
        IsActive = s.IsActive,
        CurrentUnit = s.CurrentUnitAssignment?.ToDto(),
        CurrentAdvisor = s.CurrentAdvisorAssignment?.ToDto(),
        Participations = s.Participations.OrderByDescending(p => p.StartDate).ThenByDescending(p => p.Id)
            .Select(p => new ParticipationDto
            {
                Id = p.Id, StartDate = p.StartDate, EndDate = p.EndDate, EndReason = p.EndReason, IsOpen = p.IsOpen
            }).ToList(),
        UnitHistory = s.UnitAssignments.OrderByDescending(a => a.StartDate).ThenByDescending(a => a.Id)
            .Select(a => a.ToDto()).ToList(),
        AdvisorHistory = s.AdvisorAssignments.OrderByDescending(a => a.StartDate).ThenByDescending(a => a.Id)
            .Select(a => a.ToDto()).ToList()
    };

    private static UnitAssignmentDto ToDto(this StudentUnitAssignment a) => new()
    {
        Id = a.Id,
        WorkUnitId = a.WorkUnitId,
        WorkUnitName = a.WorkUnit.Name,
        StartDate = a.StartDate,
        EndDate = a.EndDate
    };

    private static AdvisorAssignmentDto ToDto(this AdvisorAssignment a) => new()
    {
        Id = a.Id,
        AdvisorUserId = a.AdvisorUserId,
        AdvisorName = a.AdvisorUser.FullName,
        StartDate = a.StartDate,
        EndDate = a.EndDate
    };
}
