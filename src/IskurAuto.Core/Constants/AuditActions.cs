namespace IskurAuto.Core.Constants;

/// <summary>
/// Denetim kaydında (AuditLog) kullanılan işlem adları.
/// Belge madde 11: "Kişisel verilerin görüntülenmesi, değiştirilmesi ve dışa aktarılması
/// gibi önemli işlemler kayıt altına alınmalıdır."
/// </summary>
public static class AuditActions
{
    public const string LoginSucceeded       = "Login.Succeeded";
    public const string LoginFailed          = "Login.Failed";
    public const string PasswordChanged      = "Password.Changed";
    public const string PasswordResetRequested = "Password.ResetRequested";
    public const string PasswordResetCompleted = "Password.ResetCompleted";

    public const string StudentRegistered    = "Student.Registered";
    public const string StudentProfileUpdated = "Student.ProfileUpdated";
    public const string PersonalDataViewed   = "Student.PersonalDataViewed";
    public const string ParticipationEnded   = "Participation.Ended";
    public const string ParticipationStarted = "Participation.Started";
    public const string UnitAssigned         = "Student.UnitAssigned";
    public const string AdvisorAssigned      = "Student.AdvisorAssigned";

    public const string StaffUserCreated     = "User.StaffCreated";
    public const string StaffUserUpdated     = "User.StaffUpdated";
    public const string StudentCreated       = "Student.Created";
    public const string StudentsImported     = "Student.Imported";
    public const string SignaturesSaved      = "Attendance.SignaturesSaved";
    public const string StudentUpdated       = "Student.Updated";
    public const string AttendanceScheduleChanged = "Settings.AttendanceScheduleChanged";
    public const string StaffRegistered      = "User.StaffRegistered";
    public const string UserActivated        = "User.Activated";
    public const string UserApplicationRejected = "User.ApplicationRejected";
    public const string UserDeactivated      = "User.Deactivated";

    public const string DepartmentCreated    = "Department.Created";
    public const string DepartmentUpdated    = "Department.Updated";
    public const string WorkUnitCreated      = "WorkUnit.Created";
    public const string WorkUnitUpdated      = "WorkUnit.Updated";

    public const string WorkPlanSaved        = "WorkPlan.Saved";
    public const string WorkPlanApproved     = "WorkPlan.Approved";
    public const string WorkPlanRejected     = "WorkPlan.Rejected";
    public const string CourseDaysUpdated    = "Student.CourseDaysUpdated";
    public const string HolidayCreated       = "Holiday.Created";
    public const string HolidayDeleted       = "Holiday.Deleted";
    public const string ExamPeriodCreated    = "ExamPeriod.Created";
    public const string ExamPeriodDeleted    = "ExamPeriod.Deleted";

    public const string LeaveRequested       = "Leave.Requested";
    public const string LeaveCancelled       = "Leave.Cancelled";
    public const string LeaveApproved        = "Leave.Approved";
    public const string LeaveRejected        = "Leave.Rejected";
    public const string LeaveDocumentAdded   = "Leave.DocumentAdded";
    public const string LeaveDocumentViewed  = "Leave.DocumentViewed";
    public const string AbsenceRecorded      = "Absence.Recorded";
    public const string AbsenceRevoked       = "Absence.Revoked";
    public const string LeavePolicyChanged   = "Settings.LeavePolicyChanged";
    public const string LeaveAllowanceChanged = "Student.LeaveAllowanceChanged";

    public const string SessionCreated       = "Attendance.SessionCreated";
    public const string SessionClosed        = "Attendance.SessionClosed";
    public const string CheckInSucceeded     = "Attendance.CheckedIn";
    public const string CheckInRejected      = "Attendance.CheckInRejected";
    public const string AttendanceAddedManually = "Attendance.AddedManually";
    public const string AttendanceVoided     = "Attendance.Voided";

    public const string TaskAssigned         = "Task.Assigned";
    public const string TaskEvaluated        = "Task.Evaluated";
    public const string AbsenceNoticeSent    = "AbsenceNotice.Sent";
    public const string AbsenceNoticeRead    = "AbsenceNotice.Read";

    public const string ReportViewed         = "Report.Viewed";
    public const string ReportExported       = "Report.Exported";
    public const string TerminationRecorded  = "Termination.Recorded";

    public const string TermStarted          = "Term.Started";
    public const string TermUpdated          = "Term.Updated";
    public const string WorkPlanSubmitted    = "WorkPlan.Submitted";
    public const string WorkPlanRevisionRequested = "WorkPlan.RevisionRequested";
    public const string WorkPlanCorrected    = "WorkPlan.Corrected";
    public const string RoleSwitched         = "User.RoleSwitched";
    public const string ManagementChanged    = "Department.ManagementChanged";
    public const string AnnouncementPublished = "Announcement.Published";
}
