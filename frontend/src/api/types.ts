export type Role = 'FacultyAdmin' | 'DepartmentHead' | 'Advisor' | 'Student';

export interface User {
  id: number;
  fullName: string;
  email: string;
  /** Personel sicil numarası; öğrencide boş. */
  registryNumber?: string | null;
  phoneNumber?: string | null;
  role: Role;
  departmentId?: number | null;
  departmentName?: string | null;
  isActive: boolean;
}

/** Program dönemi (yılı). Etkin dönem dışındakiler arşivdir: yalnızca görüntülenir. */
export interface ProgramTerm {
  id: number;
  year: number;
  name: string;
  startDate: string;
  endDate: string;
  isActive: boolean;
  archivedAt?: string | null;
}

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: User;
}

export interface Department {
  id: number;
  name: string;
  code: string;
  isActive: boolean;
}

export interface Paged<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface StudentSummary {
  id: number;
  fullName: string;
  studentNumber: string;
  maskedNationalId: string;
  departmentId: number;
  departmentName: string;
  registrationYear: number;
  isActive: boolean;
  currentUnitName?: string | null;
  currentAdvisorName?: string | null;
}

export interface StudentDetail {
  id: number;
  fullName: string;
  email: string;
  phoneNumber?: string | null;
  studentNumber: string;
  departmentName: string;
  registrationYear: number;
  isActive: boolean;
  currentUnit?: { workUnitName: string } | null;
  currentAdvisor?: { advisorName: string } | null;
}

export interface Warning {
  code: string;
  message: string;
}

export interface LeaveBalance {
  year: number;
  limit: number;
  used: number;
  remaining: number;
  leaveDays: number;
  absenceDays: number;
  warnings: Warning[];
}

export interface LeaveAlert {
  studentId: number;
  studentName: string;
  departmentName: string;
  balance: LeaveBalance;
}

export type PlanStatus = 'Pending' | 'Approved' | 'Rejected';
export type CourseSession = 'FullDay' | 'Morning' | 'Afternoon';

export interface CourseDay {
  day: string;
  session: CourseSession;
}

export type CalendarColor = 'Green' | 'Red' | 'Yellow' | 'Gray';

export interface CalendarDay {
  date: string;
  color: CalendarColor;
  label: string;
  isSelectable: boolean;
  isSelected: boolean;
  isLessonDay: boolean;
  lessonSession?: CourseSession | null;
  isExamPeriod: boolean;
  note?: string | null;
}

export interface PlanCalendar {
  year: number;
  month: number;
  planStatus?: PlanStatus | null;
  canEdit: boolean;
  editDeadline: string;
  dailyHours: number;
  minDaysPerWeek: number;
  maxDaysPerWeek: number;
  maxDaysPerMonth: number;
  days: CalendarDay[];
}

export interface WorkPlanDay {
  date: string;
  isLessonDay: boolean;
  note?: string | null;
  hours: number;
}

export interface WorkPlan {
  id: number;
  studentId?: number;
  studentName?: string;
  departmentName?: string;
  year: number;
  month: number;
  status: PlanStatus;
  studentNote?: string | null;
  lastSavedAt: string;
  reviewedByName?: string | null;
  reviewedAt?: string | null;
  reviewNote?: string | null;
  plannedDays: number;
  plannedHours: number;
  days: WorkPlanDay[];
}

export type LeaveStatus = 'Approved' | 'Cancelled';

/** Bir izin günü (her gün ayrı kayıttır; onay beklemez). */
export interface Leave {
  id: number;
  studentId?: number;
  studentName?: string;
  studentNumber?: string;
  departmentName?: string;
  status: LeaveStatus;
  startDate: string;
  endDate: string;
  daysCounted: number;
  description?: string | null;
  appliedOn: string;
  cancelledByName?: string | null;
  cancelledAt?: string | null;
  cancelNote?: string | null;
}

export interface LeaveCalendarDay {
  date: string;
  isWorkDay: boolean;
  isOnLeave: boolean;
  canSelect: boolean;
}

export interface LeaveCalendar {
  year: number;
  month: number;
  hasApprovedPlan: boolean;
  days: LeaveCalendarDay[];
  balance: LeaveBalance;
}

export interface WorkLifetime {
  studentId: number;
  limit: number;
  workedDays: number;
  upcomingPlannedDays: number;
  remainingDays: number;
}

export interface AttendanceSchedule {
  morningStart: string;
  morningEnd: string;
  eveningStart: string;
  eveningEnd: string;
}

export type DisplayWindow = 'Closed' | 'Morning' | 'Evening';

export interface AttendanceDisplay {
  window: DisplayWindow;
  title: string;
  windowStart?: string | null;
  windowEnd?: string | null;
  nextWindow?: string | null;
  qr?: QrCode | null;
  schedule: AttendanceSchedule;
}

export type RosterStatus = 'Planned' | 'Attended' | 'OnLeave' | 'Missing';

export interface WorkRoster {
  year: number;
  month: number;
  days: {
    date: string;
    students: { studentId: number; studentName: string; studentNumber: string; departmentName: string; status: RosterStatus }[];
  }[];
}

export interface YearWorkers {
  year: number;
  students: {
    studentId: number;
    studentName: string;
    studentNumber: string;
    departmentName: string;
    plannedDays: number;
    workedDays: number;
    leaveDays: number;
  }[];
}

export interface BulkAssignResult {
  assigned: number;
  errors: { studentId: number; studentName: string; message: string }[];
}

export interface Absence {
  id: number;
  studentId?: number;
  studentName?: string;
  departmentName?: string;
  recordedByName?: string;
  revokeReason?: string | null;
  date: string;
  note?: string | null;
  isRevoked: boolean;
}

export interface Attendance {
  id: number;
  studentId?: number;
  studentName?: string;
  departmentName?: string;
  voidReason?: string | null;
  sessionId: number;
  date: string;
  sessionStart: string;
  sessionEnd: string;
  checkedInAt: string;
  isManual: boolean;
  manualReason?: string | null;
  isVoided: boolean;
}

export type PlannedDayOutcome = 'Attended' | 'OnLeave' | 'RecordedAbsence' | 'Missing' | 'Pending' | 'Upcoming';

export interface AttendanceComparison {
  year: number;
  month: number;
  hasApprovedPlan: boolean;
  plannedDays: number;
  attendedDays: number;
  leaveDays: number;
  recordedAbsenceDays: number;
  missingDays: number;
  workedHours: number;
  dailyHours: number;
  days: { date: string; outcome: PlannedDayOutcome }[];
}

export type TaskStatus = 'Open' | 'Completed' | 'NotCompleted';

export interface TaskEvaluation {
  id: number;
  authorName: string;
  note?: string | null;
  newStatus?: TaskStatus | null;
  createdAt: string;
}

export interface StudentTask {
  id: number;
  studentId?: number;
  studentName?: string;
  departmentName?: string;
  title: string;
  description?: string | null;
  assignedDate: string;
  dueDate: string;
  assignedByName: string;
  status: TaskStatus;
  isOverdue: boolean;
  evaluationCount: number;
  evaluations: TaskEvaluation[];
}

export interface StudentProfileFull extends StudentDetail {
  nationalId: string;
  iban: string;
  isPersonalDataMasked: boolean;
  participations: { id: number; startDate: string; endDate?: string | null; endReason?: string | null; isOpen: boolean }[];
  unitHistory: { id: number; workUnitName: string; startDate: string; endDate?: string | null }[];
  advisorHistory: { id: number; advisorName: string; startDate: string; endDate?: string | null }[];
}

export interface WorkUnit {
  id: number;
  name: string;
  description?: string | null;
  isActive: boolean;
}

export interface Session {
  id: number;
  date: string;
  startTime: string;
  endTime: string;
  title?: string | null;
  departmentId?: number | null;
  departmentName?: string | null;
  createdByName: string;
  isClosed: boolean;
  isActiveNow: boolean;
}

export interface QrCode {
  sessionId: number;
  token: string;
  refreshAtUtc: string;
  windowSeconds: number;
}

export interface AbsenceNotice {
  id: number;
  studentId: number;
  studentName: string;
  departmentName: string;
  date: string;
  message: string;
  advisorName: string;
  createdAt: string;
  isRead: boolean;
  readAt?: string | null;
  readByName?: string | null;
}

export interface StudentDetailStaff extends StudentProfileFull {
  departmentId: number;
  leaveDayAllowance?: number | null;
  currentUnit?: { workUnitId: number; workUnitName: string } | null;
  currentAdvisor?: { advisorUserId: number; advisorName: string } | null;
}

export interface ReportTable {
  title: string;
  columns: string[];
  rows: (string | number | boolean | null)[][];
}

export interface WorkUnit {
  id: number;
  name: string;
  description?: string | null;
  isActive: boolean;
}

export type TerminationBasis = 'LeaveLimitExceeded' | 'StudentRequest' | 'Other';

export interface Termination {
  id: number;
  studentId: number;
  studentName: string;
  departmentName: string;
  basis: TerminationBasis;
  decisionDate: string;
  note: string;
  leaveDaysUsed: number;
  absenceDays: number;
  decidedByName: string;
  createdAt: string;
}

export interface Holiday {
  id: number;
  date: string;
  name: string;
}

export interface ExamPeriod {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
}

export interface LeavePolicy {
  leaveDayLimit: number;
  leaveWarningRemainingDays: number;
}

export interface AuditLog {
  id: number;
  occurredAt: string;
  userId?: number | null;
  userEmail?: string | null;
  action: string;
  entityName: string;
  entityId?: number | null;
  details?: string | null;
  ipAddress?: string | null;
}
