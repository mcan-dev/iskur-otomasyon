import type { WorkRoster } from './api/types';
import { fmtDate, todayIso } from './format';

const dayNames = ['Pazar', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];
export const dayName = (iso: string) => dayNames[new Date(`${iso}T00:00:00`).getDay()];

type RosterDay = WorkRoster['days'][number];

export interface FocusDay {
  kind: 'today' | 'next' | 'last';
  day: RosterDay;
  /** "Bugün çalışanlar", "Sıradaki çalışma günü", "Son çalışma günü" */
  title: string;
  dateText: string;
}

/**
 * Öne çıkarılacak gün: bugün çalışan varsa bugün; hafta sonu, tatil ya da plansız günde sıradaki çalışma günü;
 * arşiv dönemde veya önümüzde plan yoksa son çalışma günü.
 */
export function focusDay(days: RosterDay[] | undefined, isArchive: boolean): FocusDay | null {
  const filled = (days ?? []).filter((d) => d.students.length > 0).sort((a, b) => (a.date < b.date ? -1 : 1));
  if (filled.length === 0) return null;
  const today = todayIso();
  const make = (kind: FocusDay['kind'], day: RosterDay, title: string): FocusDay => ({ kind, day, title, dateText: `${fmtDate(day.date)} ${dayName(day.date)}` });
  if (!isArchive) {
    const now = filled.find((d) => d.date === today);
    if (now) return make('today', now, 'Bugün çalışanlar');
    const next = filled.find((d) => d.date > today);
    if (next) return make('next', next, 'Sıradaki çalışma günü');
  }
  return make('last', filled[filled.length - 1], 'Son çalışma günü');
}
