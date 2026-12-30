using IskurAuto.Core.Entities;
using IskurAuto.Core.Enums;
using IskurAuto.Core.Models;
using IskurAuto.Service.DTOs;
using IskurAuto.Service.Reports;

namespace IskurAuto.Service.Interfaces;

// Controller'lar bu arayüzlere bağımlıdır, somut sınıflara değil (Dependency Inversion):
// böylece servis uygulaması değişse ya da testte taklit edilse bile controller kodu değişmez.

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
    Task<UserDto> GetCurrentUserAsync(CancellationToken ct = default);

    /// <summary>Kişinin kendi görevleri arasında geçişi (bölüm başkanı / yardımcısı ↔ öğretim elemanı); yeni jeton döner.</summary>
    Task<LoginResponse> SwitchRoleAsync(SwitchRoleRequest request, CancellationToken ct = default);
}

public interface IPasswordResetService
{
    /// <summary>Sıfırlama bağlantısı gönderir. E-posta kayıtlı olsun olmasın aynı şekilde döner.</summary>
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken ct = default);

    Task ResetAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

public interface IStudentService
{
    // Öğrencinin kendisi
    Task<StudentDetailDto> GetMyProfileAsync(CancellationToken ct = default);
    Task<StudentDetailDto> UpdateMyProfileAsync(UpdateMyProfileRequest request, CancellationToken ct = default);

    /// <summary>Öğrencinin kendi kayıt bilgilerini (ad, numara, T.C., bölüm, öğrenim, kayıt yılı) düzeltmesi.</summary>
    Task<StudentDetailDto> UpdateMyIdentityAsync(UpdateMyIdentityRequest request, CancellationToken ct = default);

    // Personel (rol kapsamına göre filtrelenmiş)
    Task<PagedResult<StudentSummaryDto>> SearchAsync(StudentSearchQuery query, CancellationToken ct = default);
    Task<StudentDetailDto> GetByIdAsync(int studentId, CancellationToken ct = default);

    // Yönetim işlemleri
    Task<StudentDetailDto> EndParticipationAsync(int studentId, EndParticipationRequest request, CancellationToken ct = default);
    Task<StudentDetailDto> StartParticipationAsync(int studentId, StartParticipationRequest request, CancellationToken ct = default);
    Task<StudentDetailDto> SetLeaveAllowanceAsync(int studentId, SetLeaveAllowanceRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveAllowanceChangeDto>> GetAllowanceHistoryAsync(int studentId, CancellationToken ct = default);
    Task<StudentDetailDto> AssignUnitAsync(int studentId, AssignUnitRequest request, CancellationToken ct = default);
    Task<StudentDetailDto> AssignAdvisorAsync(int studentId, AssignAdvisorRequest request, CancellationToken ct = default);
    Task<BulkAssignResultDto> BulkAssignAsync(BulkAssignRequest request, CancellationToken ct = default);
    Task<StudentDetailDto> CreateAsync(CreateStudentRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(int studentId, ResetStudentPasswordRequest request, CancellationToken ct = default);
}

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> SearchAsync(UserSearchQuery query, CancellationToken ct = default);
    Task<UserDto> CreateStaffAsync(CreateStaffUserRequest request, CancellationToken ct = default);
    Task<UserDto> UpdateStaffAsync(int userId, UpdateStaffUserRequest request, CancellationToken ct = default);
    Task<UserDto> SetActiveAsync(int userId, bool isActive, CancellationToken ct = default);

    /// <summary>Bölümlerin başkanı ve başkan yardımcıları.</summary>
    Task<IReadOnlyList<DepartmentManagementDto>> ListManagementAsync(CancellationToken ct = default);

    /// <summary>Bölüm başkanını ve yardımcılarını bölümün öğretim elemanları arasından belirler; görevi bitenler öğretim elemanı olarak kalır.</summary>
    Task<DepartmentManagementDto> SetManagementAsync(int departmentId, SetDepartmentManagementRequest request, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<NotificationInboxDto> GetMineAsync(bool unreadOnly, CancellationToken ct = default);
    Task MarkReadAsync(int id, CancellationToken ct = default);
    Task MarkAllReadAsync(CancellationToken ct = default);
}

/// <summary>Servislerin bildirim eklemesi için (kaydetme çağıranın işlemiyle birlikte yapılır).</summary>
public interface INotifier
{
    Task NotifyAsync(int recipientUserId, NotificationType type, string title, string message, string? link = null);

    /// <summary>Öğrencinin sorumlu personeline; sorumlu atanmamışsa bölümün bölüm başkanlarına bildirir.</summary>
    Task NotifyStudentStaffAsync(StudentProfile student, NotificationType type, string title, string message, string? link = null);
}

public interface IAnnouncementService
{
    /// <summary>Seçili dönemde yayımlanan duyurular (fakülte sekreteri).</summary>
    Task<IReadOnlyList<AnnouncementDto>> ListAsync(CancellationToken ct = default);

    /// <summary>Oturumdaki kullanıcıya ulaşan duyurular.</summary>
    Task<IReadOnlyList<AnnouncementDto>> ListMineAsync(CancellationToken ct = default);

    Task<AnnouncementDto> PublishAsync(CreateAnnouncementRequest request, CancellationToken ct = default);
}

public interface IProgramTermService
{
    Task<IReadOnlyList<ProgramTermDto>> ListAsync(CancellationToken ct = default);
    Task<ProgramTermDto> StartNewAsync(StartTermRequest request, CancellationToken ct = default);
    Task<ProgramTermDto> UpdateActiveAsync(UpdateTermRequest request, CancellationToken ct = default);
}

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<DepartmentDto> CreateAsync(DepartmentUpsertRequest request, CancellationToken ct = default);
    Task<DepartmentDto> UpdateAsync(int id, DepartmentUpsertRequest request, CancellationToken ct = default);
}

public interface IWorkUnitService
{
    Task<IReadOnlyList<WorkUnitDto>> ListAsync(bool includeInactive, CancellationToken ct = default);
    Task<WorkUnitDto> CreateAsync(WorkUnitUpsertRequest request, CancellationToken ct = default);
    Task<WorkUnitDto> UpdateAsync(int id, WorkUnitUpsertRequest request, CancellationToken ct = default);
}

public interface IAuditService
{
    /// <summary>
    /// Denetim kaydı ekler ama KAYDETMEZ: çağıran servis, iş değişikliğiyle aynı SaveChanges içinde
    /// kaydeder. Böylece "işlem oldu ama kaydı yok" ya da tersi durum oluşamaz.
    /// </summary>
    Task RecordAsync(string action, string entityName, int? entityId = null, string? details = null,
        int? actorUserId = null, string? actorEmail = null, CancellationToken ct = default);

    Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogQuery query, CancellationToken ct = default);
}

public interface IWorkPlanService
{
    Task<WorkPlanCalendarDto> GetMyCalendarAsync(int year, int month, CancellationToken ct = default);
    Task<WorkPlanDto> GetMyPlanAsync(int year, int month, CancellationToken ct = default);
    Task<IReadOnlyList<WorkPlanDto>> ListMyPlansAsync(CancellationToken ct = default);
    Task<WorkPlanDto> SaveMyPlanAsync(SaveWorkPlanRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<WorkPlanDto>> SearchAsync(WorkPlanSearchQuery query, CancellationToken ct = default);
    Task<WorkPlanDto> GetByIdAsync(int planId, CancellationToken ct = default);
    Task<WorkPlanCalendarDto> GetStudentCalendarAsync(int studentId, int year, int month, CancellationToken ct = default);
    Task<WorkPlanDto> SaveForStudentAsync(int studentId, SaveWorkPlanRequest request, CancellationToken ct = default);
    Task<WorkPlanDto> RequestRevisionAsync(int planId, RequestRevisionRequest request, CancellationToken ct = default);
    Task<WorkLifetimeDto> GetMyLifetimeAsync(CancellationToken ct = default);
    Task<WorkLifetimeDto> GetStudentLifetimeAsync(int studentId, CancellationToken ct = default);
}

public interface ICourseDayService
{
    Task<IReadOnlyList<CourseDayDto>> GetMineAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CourseDayDto>> SetMineAsync(CourseDaysRequest request, CancellationToken ct = default);
}

public interface ICalendarService
{
    Task<IReadOnlyList<HolidayDto>> ListHolidaysAsync(int year, CancellationToken ct = default);
    Task<HolidayDto> AddHolidayAsync(HolidayRequest request, CancellationToken ct = default);
    Task DeleteHolidayAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<ExamPeriodDto>> ListExamPeriodsAsync(int year, CancellationToken ct = default);
    Task<ExamPeriodDto> AddExamPeriodAsync(ExamPeriodRequest request, CancellationToken ct = default);
    Task DeleteExamPeriodAsync(int id, CancellationToken ct = default);
}

public interface ILeaveService
{
    Task<LeaveBalanceDto> GetMyBalanceAsync(int year, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveDto>> ListMineAsync(int? year, CancellationToken ct = default);
    Task<LeaveCalendarDto> GetMyCalendarAsync(int year, int month, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveDto>> RequestAsync(CreateLeaveRequest request, CancellationToken ct = default);
    Task<LeaveDto> CancelMineAsync(int leaveId, CancellationToken ct = default);

    Task<IReadOnlyList<LeaveDto>> SearchAsync(LeaveSearchQuery query, CancellationToken ct = default);
    Task<LeaveDto> GetByIdAsync(int leaveId, CancellationToken ct = default);
    Task<LeaveDto> CancelAsync(int leaveId, CancelLeaveRequest request, CancellationToken ct = default);
    Task<LeaveBalanceDto> GetStudentBalanceAsync(int studentId, int year, CancellationToken ct = default);
    Task<IReadOnlyList<LeaveAlertDto>> GetAlertsAsync(int year, CancellationToken ct = default);
}

public interface IAbsenceService
{
    Task<AbsenceDto> RecordAsync(RecordAbsenceRequest request, CancellationToken ct = default);
    Task<AbsenceDto> RevokeAsync(int absenceId, RevokeAbsenceRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AbsenceDto>> SearchAsync(AbsenceQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<AbsenceDto>> ListMineAsync(int? year, CancellationToken ct = default);
}

public interface IAttendanceService
{
    // Oturum ve karekod (yetkili kullanıcı)
    Task<SessionDto> CreateSessionAsync(CreateSessionRequest request, CancellationToken ct = default);
    Task<SessionDto> CloseSessionAsync(int sessionId, CancellationToken ct = default);
    Task<IReadOnlyList<SessionDto>> ListSessionsAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<QrCodeDto> GetCurrentQrAsync(int sessionId, CancellationToken ct = default);

    // Öğrenci
    Task<AttendanceDto> CheckInAsync(CheckInRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<AttendanceDto>> ListMineAsync(int? year, int? month, CancellationToken ct = default);
    Task<AttendanceComparisonDto> GetMyComparisonAsync(int year, int month, CancellationToken ct = default);

    // Yetkili kullanıcılar
    Task<IReadOnlyList<AttendanceDto>> SearchAsync(AttendanceQuery query, CancellationToken ct = default);
    Task<AttendanceComparisonDto> GetComparisonAsync(int studentId, int year, int month, CancellationToken ct = default);
    Task<AttendanceDto> AddManuallyAsync(ManualAttendanceRequest request, CancellationToken ct = default);
    Task<AttendanceDto> VoidAsync(int attendanceId, VoidAttendanceRequest request, CancellationToken ct = default);
}

/// <summary>İŞKUR yerleştirme listesinden (Excel/CSV) toplu öğrenci ekleme.</summary>
public interface IStudentImportService
{
    /// <summary>Dosyayı okur ve satırları denetler; hiçbir şey kaydetmez.</summary>
    Task<StudentImportPreviewDto> PreviewAsync(byte[] content, string fileName, bool forNewTerm, CancellationToken ct = default);

    /// <summary>Önizlemede düzeltilen satırları yeniden denetler.</summary>
    Task<StudentImportPreviewDto> CheckAsync(StudentImportRequest request, CancellationToken ct = default);

    /// <summary>Sorunsuz satırları etkin döneme ekler; sorunlular atlanır ve geri döner.</summary>
    Task<StudentImportResultDto> ImportAsync(StudentImportRequest request, CancellationToken ct = default);
}

/// <summary>Fakülte dışı birimlerin aylık imza çizelgesi.</summary>
public interface ISignatureSheetService
{
    Task<SignatureSheetDto> GetAsync(int workUnitId, int year, int month, CancellationToken ct = default);

    /// <summary>İmzalatılacak Excel: çalışma günleri boş, diğer günler taralı.</summary>
    Task<ReportFile> ExportAsync(int workUnitId, int year, int month, CancellationToken ct = default);

    /// <summary>İmzalı çizelge dönünce geçmiş çalışma günlerini topluca devam kaydına işler; izinli ve devamsız günler atlanır.</summary>
    Task<SignatureSheetDto> RecordAsync(int workUnitId, int year, int month, CancellationToken ct = default);
}

public interface ITaskService
{
    Task<TaskDto> AssignAsync(AssignTaskRequest request, CancellationToken ct = default);

    /// <summary>Aynı görevi seçilen bütün öğrencilere verir; biri uygun değilse hiçbiri kaydedilmez.</summary>
    Task<BulkAssignTaskResultDto> AssignManyAsync(BulkAssignTaskRequest request, CancellationToken ct = default);
    Task<TaskDto> EvaluateAsync(int taskId, EvaluateTaskRequest request, CancellationToken ct = default);
    Task<TaskDto> GetByIdAsync(int taskId, CancellationToken ct = default);
    Task<IReadOnlyList<TaskDto>> SearchAsync(TaskQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<TaskDto>> ListMineAsync(StudentTaskStatus? status, CancellationToken ct = default);
}

public interface IAbsenceNoticeService
{
    Task<AbsenceNoticeDto> SendAsync(SendAbsenceNoticeRequest request, CancellationToken ct = default);
    Task<AbsenceNoticeDto> MarkReadAsync(int noticeId, CancellationToken ct = default);
    Task<IReadOnlyList<AbsenceNoticeDto>> SearchAsync(AbsenceNoticeQuery query, CancellationToken ct = default);
}

public interface IReportService
{
    Task<ReportTable> GetAsync(ReportKind kind, ReportQuery query, CancellationToken ct = default);
    Task<ReportFile> ExportAsync(ReportKind kind, ReportQuery query, ReportFormat format, CancellationToken ct = default);
}

public interface ITerminationService
{
    Task<TerminationDto> RecordAsync(RecordTerminationRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<TerminationDto>> SearchAsync(TerminationQuery query, CancellationToken ct = default);
}

public interface ILeavePolicyProvider
{
    Task<LeavePolicy> GetAsync(CancellationToken ct = default);
}

public interface ILeaveSettingsService
{
    Task<LeavePolicyDto> GetAsync(CancellationToken ct = default);
    Task<LeavePolicyDto> UpdateAsync(LeavePolicyDto request, CancellationToken ct = default);
}

public interface IAttendanceDisplayService
{
    Task<AttendanceScheduleDto> GetScheduleAsync(CancellationToken ct = default);
    Task<AttendanceScheduleDto> UpdateScheduleAsync(AttendanceScheduleDto request, CancellationToken ct = default);
    Task<AttendanceDisplayDto> GetDisplayAsync(CancellationToken ct = default);
}

public interface IWorkRosterService
{
    Task<WorkRosterDto> GetMonthAsync(RosterQuery query, CancellationToken ct = default);
    Task<YearWorkersDto> GetYearAsync(YearWorkersQuery query, CancellationToken ct = default);
}
