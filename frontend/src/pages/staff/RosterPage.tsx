import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import type { Department, RosterStatus, WorkRoster, YearWorkers } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Alert, Badge, Card, Empty, Field, MonthPicker } from '../../components/ui';
import { fmtDate, todayIso } from '../../format';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';
import { Filters } from './parts';
import { focusDay } from '../../roster';

const labels: Record<RosterStatus, string> = { Planned: 'Planlı', Attended: 'Çalıştı', OnLeave: 'İzinli', Missing: 'Kayıt yok' };
const statusLabels = (s: RosterStatus, isToday: boolean) =>
  isToday ? ({ Planned: 'Bekleniyor', Attended: 'Geldi', OnLeave: 'İzinli', Missing: 'Bekleniyor' } as Record<RosterStatus, string>)[s] : labels[s];
const statusTone: Record<RosterStatus, 'blue' | 'green' | 'gray' | 'amber'> = { Planned: 'blue', Attended: 'green', OnLeave: 'gray', Missing: 'amber' };
const dayNames = ['Pazar', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];

/** Hangi gün kimin çalıştığı (sorumlu personel, bölüm başkanı, sekreter) ve geçmiş yıllarda çalışanlar. */
export default function RosterPage() {
  const { user } = useAuth();
  const canSeeYears = user?.role === 'FacultyAdmin' || user?.role === 'DepartmentHead';
  const [tab, setTab] = useState<'days' | 'years'>('days');
  return (
    <div className="stack">
      {canSeeYears && (
        <div className="tabs">
          <button className={`tab ${tab === 'days' ? 'active' : ''}`} onClick={() => setTab('days')}>Günlere göre</button>
          <button className={`tab ${tab === 'years' ? 'active' : ''}`} onClick={() => setTab('years')}>Dönemlere göre</button>
        </div>
      )}
      {tab === 'days' ? <Days isFaculty={user?.role === 'FacultyAdmin'} /> : <Years isFaculty={user?.role === 'FacultyAdmin'} />}
    </div>
  );
}

function DepartmentFilter({ value, onChange }: { value: string; onChange: (v: string) => void }) {
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  return (
    <Field label="Bölüm">
      <select value={value} onChange={(e) => onChange(e.target.value)}>
        <option value="">Tümü</option>
        {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
      </select>
    </Field>
  );
}

function Days({ isFaculty }: { isFaculty: boolean }) {
  const navigate = useNavigate();
  const term = useTerm();
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const [departmentId, setDepartmentId] = useState('');
  const [showPast, setShowPast] = useState(false);
  const roster = useLoad(
    () => api.get<WorkRoster>(`/api/work-roster?year=${year}&month=${month}${departmentId ? `&departmentId=${departmentId}` : ''}`),
    [year, month, departmentId],
  );

  const today = todayIso();
  const days = roster.data?.days ?? [];
  const focus = focusDay(days, term.isArchive);
  const todays = !term.isArchive ? days.find((d) => d.date === today) : undefined;
  const spot = focus?.day;
  const isCurrentMonth = !term.isArchive && year === new Date().getFullYear() && month === new Date().getMonth() + 1;
  const upcoming = days.filter((d) => d.date > today);
  const past = days.filter((d) => d.date < today).reverse();
  const count = (st: RosterStatus) => spot?.students.filter((s) => s.status === st).length ?? 0;

  const dayTable = (d: WorkRoster['days'][number], big = false) => (
    <table className={`table ${big ? '' : 'compact'}`}>
      {big && <thead><tr><th>Öğrenci</th><th>Öğrenci no</th><th>Bölüm</th><th>Birim</th><th>Durum</th></tr></thead>}
      <tbody>
        {d.students.map((s) => (
          <tr key={s.studentId} className="link-row" onClick={() => navigate(`/ogrenciler/${s.studentId}`)}>
            <td>{big ? <strong>{s.studentName}</strong> : s.studentName}</td>
            <td className="muted">{s.studentNumber}</td>
            <td>{s.departmentName}</td>
            {big && <td>{s.unitName ?? '—'}</td>}
            <td><Badge tone={statusTone[s.status]}>{statusLabels(s.status, d.date === today)}</Badge></td>
          </tr>
        ))}
      </tbody>
    </table>
  );

  return (
    <div className="stack">
      {(isCurrentMonth || (term.isArchive && focus)) && (
        <div className="today-spot">
          <div className="today-head">
            <div>
              <span className="today-kicker">{(focus?.title ?? 'Bugün çalışanlar').toLocaleUpperCase('tr')}</span>
              <h3>{focus?.dateText ?? `${fmtDate(today)} ${dayNames[new Date(today + 'T00:00:00').getDay()]}`}</h3>
              {focus?.kind === 'next' && <span className="small">Bugün ({dayNames[new Date(today + 'T00:00:00').getDay()]}) çalışma planında kimse yok; sıradaki gün gösteriliyor.</span>}
            </div>
            {spot && (
              <div className="today-counts">
                <span><strong>{spot.students.length}</strong> öğrenci</span>
                <span className="ok"><strong>{count('Attended')}</strong> {focus?.kind === 'last' ? 'çalıştı' : 'geldi'}</span>
                <span className="wait"><strong>{count('Planned') + count('Missing')}</strong> {focus?.kind === 'last' ? 'kayıt yok' : focus?.kind === 'next' ? 'planlı' : 'bekleniyor'}</span>
                <span className="leave"><strong>{count('OnLeave')}</strong> izinli</span>
              </div>
            )}
          </div>
          {roster.loading && !roster.data ? <p className="muted">Yükleniyor…</p>
            : spot ? dayTable(spot, true)
            : !roster.error && <p className="muted">Bu ay çalışma planında olan öğrenci yok.</p>}
        </div>
      )}

      <Card title="Kim ne zaman çalışıyor" subtitle="Gönderilmiş çalışma planlarına göre her gün çalışan öğrenciler; devam ve izin durumuyla.">
        <Filters>
          <Field label="Ay"><MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); setShowPast(false); }} /></Field>
          {isFaculty && <DepartmentFilter value={departmentId} onChange={setDepartmentId} />}
        </Filters>
        {roster.error && <Alert>{roster.error}</Alert>}
        {roster.loading && <p className="muted">Yükleniyor…</p>}
        {roster.data?.days.length === 0 && <Empty>Bu ay için gönderilmiş çalışma planı yok.</Empty>}
        <div className="stack">
          {upcoming.length > 0 && <h3 className="sub">Önümüzdeki günler</h3>}
          {upcoming.map((d) => (
            <div key={d.date} className="roster-day">
              <h4>{fmtDate(d.date)} {dayNames[new Date(d.date + 'T00:00:00').getDay()]} · {d.students.length} öğrenci</h4>
              {dayTable(d)}
            </div>
          ))}
          {past.length > 0 && (
            <>
              <button className="btn small" onClick={() => setShowPast((v) => !v)}>
                {showPast ? 'Geçmiş günleri gizle' : `Geçmiş günleri göster (${past.length} gün)`}
              </button>
              {(showPast || upcoming.length === 0 && !todays) && past.map((d) => (
                <div key={d.date} className="roster-day past">
                  <h4>{fmtDate(d.date)} {dayNames[new Date(d.date + 'T00:00:00').getDay()]} · {d.students.length} öğrenci</h4>
                  {dayTable(d)}
                </div>
              ))}
            </>
          )}
        </div>
      </Card>
    </div>
  );
}

/** Seçili program dönemi (akademik yıl) boyunca çalışan öğrenciler; dönem üst çubuktan ya da buradan değiştirilir. */
function Years({ isFaculty }: { isFaculty: boolean }) {
  const navigate = useNavigate();
  const term = useTerm();
  const [departmentId, setDepartmentId] = useState('');
  const y = term.selected?.year ?? new Date().getFullYear();
  const dep = departmentId ? `&departmentId=${departmentId}` : '';
  // Akademik yıl iki takvim yılına yayılır; sunucu zaten seçili dönemin öğrencilerini döndürür.
  const workers = useLoad(async () => {
    const [a, b] = await Promise.all([
      api.get<YearWorkers>(`/api/work-roster/year?year=${y}${dep}`),
      api.get<YearWorkers>(`/api/work-roster/year?year=${y + 1}${dep}`),
    ]);
    const map = new Map<number, YearWorkers['students'][number]>();
    for (const s of [...a.students, ...b.students]) {
      const prev = map.get(s.studentId);
      map.set(s.studentId, prev ? { ...prev, plannedDays: prev.plannedDays + s.plannedDays, workedDays: prev.workedDays + s.workedDays, leaveDays: prev.leaveDays + s.leaveDays } : s);
    }
    return [...map.values()].sort((p, q) => p.departmentName.localeCompare(q.departmentName, 'tr') || p.studentName.localeCompare(q.studentName, 'tr'));
  }, [y, departmentId]);

  return (
    <Card title="Dönemlere göre çalışanlar" subtitle="Seçilen program döneminde (eylül–haziran) gönderilmiş çalışma planı veya devam kaydı olan öğrenciler.">
      <Filters>
        <Field label="Dönem">
          <select value={term.selected?.id ?? ''} onChange={(e) => term.select(Number(e.target.value))}>
            {term.terms.map((t) => <option key={t.id} value={t.id}>{t.label} dönemi{t.isActive ? ' (etkin)' : ''}</option>)}
          </select>
        </Field>
        {isFaculty && <DepartmentFilter value={departmentId} onChange={setDepartmentId} />}
      </Filters>
      {workers.error && <Alert>{workers.error}</Alert>}
      {workers.loading && <p className="muted">Yükleniyor…</p>}
      {workers.data?.length === 0 && <Empty>{y}-{y + 1} döneminde çalışan öğrenci kaydı yok.</Empty>}
      {workers.data && workers.data.length > 0 && (
        <>
          <div className="scroll-x">
            <table className="table">
              <thead><tr><th>Öğrenci</th><th>Öğrenci no</th><th>Bölüm</th><th>Planlanan gün</th><th>Çalışılan gün</th><th>İzinli gün</th></tr></thead>
              <tbody>
                {workers.data.map((s) => (
                  <tr key={s.studentId} className="link-row" onClick={() => navigate(`/ogrenciler/${s.studentId}`)}>
                    <td>{s.studentName}</td>
                    <td>{s.studentNumber}</td>
                    <td>{s.departmentName}</td>
                    <td>{s.plannedDays}</td>
                    <td>{s.workedDays}</td>
                    <td>{s.leaveDays}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="muted small" style={{ marginTop: 8 }}>{workers.data.length} öğrenci</p>
        </>
      )}
    </Card>
  );
}
