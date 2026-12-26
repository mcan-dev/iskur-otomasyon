import { useState } from 'react';
import { api } from '../../api/client';
import type { Absence, Attendance, AttendanceComparison, Leave, WorkPlan } from '../../api/types';
import { Alert, Badge, Card, Empty, MonthPicker } from '../../components/ui';
import {
  fmtDate, fmtDateTime, hoursLabel, leaveStatusLabels, leaveTone, monthYear, outcomeLabels, outcomeTone, planStatusLabels, planTone, leaveReasonLabels,
} from '../../format';
import { useLoad } from '../../useLoad';
import { useTerm, useTermMonth } from '../../auth/TermContext';

type Tab = 'summary' | 'plans' | 'leaves' | 'absences' | 'attendance';
const tabs: { id: Tab; label: string }[] = [
  { id: 'summary', label: 'Çalışılan günler' },
  { id: 'plans', label: 'Çalışma planları' },
  { id: 'leaves', label: 'İzinler' },
  { id: 'absences', label: 'Devamsızlıklar' },
  { id: 'attendance', label: 'Devam kayıtları' },
];

export default function HistoryPage() {
  const term = useTerm();
  const [tab, setTab] = useState<Tab>('summary');

  return (
    <Card title="Geçmiş kayıtlarım" subtitle="Programda bulunduğunuz her dönemin plan, çalışma, izin ve devam kayıtları. Geçmiş dönemi görmek için dönemi değiştirin.">
      <div className="row between" style={{ marginBottom: 12 }}>
        <div className="tabs">
          {tabs.map((t) => (
            <button key={t.id} className={`tab ${tab === t.id ? 'active' : ''}`} onClick={() => setTab(t.id)}>
              {t.label}
            </button>
          ))}
        </div>
        <label className="row">
          Dönem
          <select value={term.selected?.id ?? ''} onChange={(e) => term.select(Number(e.target.value))}>
            {term.terms.map((t) => <option key={t.id} value={t.id}>{t.label}{t.isActive ? ' (etkin)' : ''}</option>)}
          </select>
        </label>
      </div>
      {tab === 'summary' && <Summary />}
      {tab === 'plans' && <Plans />}
      {tab === 'leaves' && <Leaves />}
      {tab === 'absences' && <Absences />}
      {tab === 'attendance' && <Records />}
    </Card>
  );
}

const weekdayName = (iso: string) => new Date(`${iso}T12:00:00`).toLocaleDateString('tr-TR', { weekday: 'long' });

/** Seçilen ayda kaç saat çalışıldığını ve hangi günlerde çalışıldığını gösterir. */
function Summary() {
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const data = useLoad(() => api.get<AttendanceComparison>(`/api/attendance/me/comparison?year=${year}&month=${month}`), [year, month]);
  const c = data.data;

  return (
    <div className="stack">
      <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
      {data.error && <Alert>{data.error}</Alert>}
      {c && !c.hasApprovedPlan && <Empty>Bu ay için gönderilmiş çalışma planı yok.</Empty>}
      {c && c.hasApprovedPlan && (
        <>
          <div className="tiles">
            <div className="tile-card tone-bg-green">
              <div>
                <span className="tile-label">Çalışılan saat</span>
                <strong className="tile-value">{hoursLabel(c.workedHours)} saat</strong>
                <span className="tile-hint">Günlük {hoursLabel(c.dailyHours)} saat</span>
              </div>
            </div>
            <div className="tile-card">
              <div>
                <span className="tile-label">Çalışılan gün</span>
                <strong className="tile-value">{c.attendedDays} / {c.plannedDays}</strong>
                <span className="tile-hint">Planlanan günler içinde</span>
              </div>
            </div>
            <div className="tile-card tone-bg-amber">
              <div>
                <span className="tile-label">İzinli / devamsız gün</span>
                <strong className="tile-value">{c.leaveDays} / {c.recordedAbsenceDays + c.missingDays}</strong>
                <span className="tile-hint">{monthYear(year, month)}</span>
              </div>
            </div>
          </div>
          <table className="table">
            <thead><tr><th>Tarih</th><th>Gün</th><th>Durum</th><th>Çalışılan saat</th></tr></thead>
            <tbody>
              {c.days.map((d) => (
                <tr key={d.date}>
                  <td>{fmtDate(d.date)}</td>
                  <td>{weekdayName(d.date)}</td>
                  <td><Badge tone={outcomeTone[d.outcome]}>{outcomeLabels[d.outcome]}</Badge></td>
                  <td>{d.outcome === 'Attended' ? `${hoursLabel(c.dailyHours)} saat` : '–'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </div>
  );
}

function Plans() {
  const plans = useLoad(() => api.get<WorkPlan[]>('/api/work-plans/me/history'), []);
  const rows = [...(plans.data ?? [])].sort((a, b) => b.year - a.year || b.month - a.month);
  if (plans.error) return <Alert>{plans.error}</Alert>;
  if (plans.loading) return <p className="muted">Yükleniyor…</p>;
  if (rows.length === 0) return <Empty>Bu dönemde plan yok.</Empty>;
  return (
    <table className="table">
      <thead><tr><th>Ay</th><th>Seçilen günler</th><th>Gün</th><th>Saat</th><th>Durum</th><th>Not</th></tr></thead>
      <tbody>
        {rows.map((p) => (
          <tr key={p.id}>
            <td>{monthYear(p.year, p.month)}</td>
            <td>{p.days.map((d) => d.date).sort().map((d) => <span key={d} className="pill">{Number(d.slice(8))} {weekdayName(d).slice(0, 3)}</span>)}</td>
            <td>{p.plannedDays}</td>
            <td>{p.plannedHours}</td>
            <td><Badge tone={planTone[p.status]}>{planStatusLabels[p.status]}</Badge></td>
            <td>{p.reviewNote ?? ''}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function Leaves() {
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves/me'), []);
  if (leaves.error) return <Alert>{leaves.error}</Alert>;
  if (leaves.loading) return <p className="muted">Yükleniyor…</p>;
  if (!leaves.data?.length) return <Empty>Bu dönemde izin kaydı yok.</Empty>;
  return (
    <table className="table">
      <thead><tr><th>Tarih</th><th>Süre</th><th>Gerekçe</th><th>Durum</th></tr></thead>
      <tbody>
        {leaves.data.map((l) => (
          <tr key={l.id}>
            <td>{fmtDate(l.startDate)}{l.startDate !== l.endDate && ` – ${fmtDate(l.endDate)}`}</td>
            <td>{l.daysCounted} gün</td>
            <td>{leaveReasonLabels[l.reason] ?? '—'}</td>
            <td><Badge tone={leaveTone[l.status]}>{leaveStatusLabels[l.status]}</Badge></td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function Absences() {
  const absences = useLoad(() => api.get<Absence[]>('/api/absences/me'), []);
  if (absences.error) return <Alert>{absences.error}</Alert>;
  if (absences.loading) return <p className="muted">Yükleniyor…</p>;
  if (!absences.data?.length) return <Empty>Bu dönemde devamsızlık kaydı yok.</Empty>;
  return (
    <table className="table">
      <thead><tr><th>Tarih</th><th>Not</th><th></th></tr></thead>
      <tbody>
        {absences.data.map((a) => (
          <tr key={a.id}>
            <td>{fmtDate(a.date)}</td>
            <td>{a.note ?? ''}</td>
            <td>{a.isRevoked && <Badge tone="gray">Geri alındı</Badge>}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}

function Records() {
  const records = useLoad(() => api.get<Attendance[]>('/api/attendance/me'), []);
  if (records.error) return <Alert>{records.error}</Alert>;
  if (records.loading) return <p className="muted">Yükleniyor…</p>;
  if (!records.data?.length) return <Empty>Bu dönemde devam kaydı yok.</Empty>;
  return (
    <table className="table">
      <thead><tr><th>Tarih</th><th>Kayıt zamanı</th><th></th></tr></thead>
      <tbody>
        {records.data.map((r) => (
          <tr key={r.id}>
            <td>{fmtDate(r.date)}</td>
            <td>{fmtDateTime(r.checkedInAt)}</td>
            <td>{r.isVoided ? <Badge tone="gray">İptal edildi</Badge> : r.isManual ? <Badge tone="blue">Elle girildi</Badge> : <Badge tone="green">Karekod</Badge>}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
