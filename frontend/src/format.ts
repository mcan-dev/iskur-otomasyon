import type { CourseSession, LeaveReason, LeaveStatus, PlanAction, PlanStatus, PlannedDayOutcome, TaskStatus, TerminationBasis } from './api/types';

const months = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
export const monthName = (m: number) => months[m - 1] ?? '';
export const monthYear = (y: number, m: number) => `${monthName(m)} ${y}`;

/** "2026-10-21" -> "21.10.2026" (saat dilimi kaymasını önlemek için metin üzerinden çevrilir). */
export function fmtDate(iso?: string | null): string {
  if (!iso) return '';
  const [y, m, d] = iso.slice(0, 10).split('-');
  return `${d}.${m}.${y}`;
}

export function fmtDateTime(iso?: string | null): string {
  if (!iso) return '';
  const date = new Date(iso.endsWith('Z') || iso.includes('+') ? iso : `${iso}Z`);
  return date.toLocaleString('tr-TR', { dateStyle: 'short', timeStyle: 'short' });
}

export const fmtTime = (t: string) => t.slice(0, 5);

/** Yerel takvim gününü "yyyy-MM-dd" yapar. */
export function isoDate(d: Date): string {
  const mm = String(d.getMonth() + 1).padStart(2, '0');
  const dd = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mm}-${dd}`;
}

export const todayIso = () => isoDate(new Date());
/** Tarihin içinde bulunduğu akademik yılın başlangıç yılı: Eylül ve sonrası o yıl, öncesi bir önceki yıl. */
export const academicYearOf = (d: Date) => (d.getMonth() >= 8 ? d.getFullYear() : d.getFullYear() - 1);
export const termLabel = (year: number) => `${year}-${year + 1}`;

export const planStatusLabels: Record<PlanStatus, string> = {
  Draft: 'Taslak',
  Submitted: 'Gönderildi',
  RevisionRequested: 'Düzenleme istendi',
  Resubmitted: 'Yeniden gönderildi',
  Rejected: 'Reddedildi',
};
export const planActionLabels: Record<PlanAction, string> = {
  DraftSaved: 'Taslak kaydedildi',
  Submitted: 'Gönderildi',
  RevisionRequested: 'Düzenleme istendi',
  Resubmitted: 'Yeniden gönderildi',
  Corrected: 'Sekreter düzeltti',
  Rejected: 'Reddedildi',
};
/** Gönderilmiş (geçerli) plan mı? İzin ve devam yalnızca geçerli planlarda. */
export const isEffectivePlan = (s?: PlanStatus | null) => s === 'Submitted' || s === 'RevisionRequested' || s === 'Resubmitted';
export const leaveReasonLabels: Record<LeaveReason, string> = {
  Personal: 'Kişisel mazeret',
  Health: 'Sağlık',
  Family: 'Ailevi',
  Official: 'Resmî işlem',
  Exam: 'Sınav',
  Other: 'Diğer',
};
export const leaveStatusLabels: Record<LeaveStatus, string> = { Approved: 'Geçerli', Cancelled: 'İptal edildi' };
export const courseSessionLabels: Record<CourseSession, string> = { FullDay: 'Tam gün', Morning: 'Öğleden önce', Afternoon: 'Öğleden sonra' };
export const taskStatusLabels: Record<TaskStatus, string> = { Open: 'Açık', Completed: 'Tamamlandı', NotCompleted: 'Tamamlanmadı' };
export const outcomeLabels: Record<PlannedDayOutcome, string> = {
  Attended: 'Geldi',
  OnLeave: 'İzinli',
  RecordedAbsence: 'Devamsız',
  Missing: 'Kayıt yok',
  Pending: 'Bekliyor',
  Upcoming: 'Yaklaşan',
};

export const weekdays = [
  { value: 'Monday', label: 'Pazartesi' },
  { value: 'Tuesday', label: 'Salı' },
  { value: 'Wednesday', label: 'Çarşamba' },
  { value: 'Thursday', label: 'Perşembe' },
  { value: 'Friday', label: 'Cuma' },
  { value: 'Saturday', label: 'Cumartesi' },
  { value: 'Sunday', label: 'Pazar' },
] as const;

type Tone = 'green' | 'amber' | 'red' | 'gray' | 'blue';
export const planTone: Record<PlanStatus, Tone> = { Draft: 'gray', Submitted: 'green', RevisionRequested: 'amber', Resubmitted: 'blue', Rejected: 'red' };

/** Plan ayı başladı mı? Başlayınca gönderilmiş ve reddedilmemiş plan kendiliğinden geçerlidir. */
export const monthStarted = (year: number, month: number) => {
  const now = new Date();
  return year * 12 + month <= now.getFullYear() * 12 + now.getMonth() + 1;
};
/** Ekranda gösterilen plan durumu: ayı başlamış gönderilmiş plan "Geçerli", başlamamışsa "Gönderildi". */
export function planState(p: { status: PlanStatus; year: number; month: number }, forStudent = false): { label: string; tone: Tone } {
  const sent = p.status === 'Submitted' || (forStudent && p.status === 'Resubmitted');
  if (sent && monthStarted(p.year, p.month)) return { label: 'Geçerli', tone: 'green' };
  return { label: planStatusLabels[p.status], tone: planTone[p.status] };
}
export const leaveTone: Record<LeaveStatus, Tone> = { Approved: 'green', Cancelled: 'gray' };
export const taskTone: Record<TaskStatus, Tone> = { Open: 'blue', Completed: 'green', NotCompleted: 'red' };
export const outcomeTone: Record<PlannedDayOutcome, Tone> = {
  Attended: 'green', OnLeave: 'blue', RecordedAbsence: 'red', Missing: 'amber', Pending: 'gray', Upcoming: 'gray',
};

export const terminationBasisLabels: Record<TerminationBasis, string> = {
  LeaveLimitExceeded: 'İzin hakkının aşılması',
  StudentRequest: 'Öğrencinin talebi',
  Other: 'Diğer',
};

export const reportKinds: { id: string; label: string; needsMonth?: boolean }[] = [
  { id: 'PaymentSummary', label: 'Ödeme özeti', needsMonth: true },
  { id: 'WorkDates', label: 'Çalışma tarihleri', needsMonth: true },
  { id: 'DetailedTimesheet', label: 'Detaylı puantaj', needsMonth: true },
  { id: 'MonthlyStatement', label: 'Ay sonu icmali', needsMonth: true },
  { id: 'MonthlyWork', label: 'Aylık çalışma', needsMonth: true },
  { id: 'YearlyWork', label: 'Yıllık çalışma saati' },
  { id: 'LeaveAndAbsence', label: 'İzin ve devamsızlık' },
  { id: 'Advisor', label: 'Sorumlu personel özeti' },
  { id: 'StudentList', label: 'Öğrenci listesi' },
  { id: 'NearLeaveLimit', label: 'İzin sınırına yaklaşanlar' },
  { id: 'TerminationReview', label: 'İlişik kesme incelemesi' },
];

/** Saat değerini Türkçe ondalık ayracıyla yazar: 7.5 → "7,5". */
export const hoursLabel = (h?: number | null): string => String(Math.round((h ?? 0) * 100) / 100).replace('.', ',');
