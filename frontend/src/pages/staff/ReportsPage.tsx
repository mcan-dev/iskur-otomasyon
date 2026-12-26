import { useState } from 'react';
import { api, ApiError } from '../../api/client';
import type { Department, ReportTable, StudentSummary, User } from '../../api/types';
import StudentPicker from '../../components/StudentPicker';
import { Alert, Card, Empty, Field } from '../../components/ui';
import { fmtDate, monthName, monthYear, reportKinds } from '../../format';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';
import { Filters } from './parts';

export default function ReportsPage() {
  // Raporlar yalnızca fakülte sekreteri / dekanlık hesabında açılır.
  const kinds = reportKinds;

  const termMonth = useTermMonth();
  const [kind, setKind] = useState(kinds[0].id);
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const [departmentId, setDepartmentId] = useState('');
  const [advisorId, setAdvisorId] = useState('');
  const [active, setActive] = useState('');
  const [student, setStudent] = useState<StudentSummary | null>(null);
  const [error, setError] = useState('');

  const current = kinds.find((k) => k.id === kind) ?? kinds[0];
  const needsYear = kind !== 'StudentList';

  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const advisors = useLoad(() => api.get<User[]>('/api/users?role=Advisor'), []);

  const query = new URLSearchParams();
  if (needsYear) query.set('year', String(year));
  if (current.needsMonth) query.set('month', String(month));
  if (departmentId) query.set('departmentId', departmentId);
  if (advisorId) query.set('advisorUserId', advisorId);
  if (active) query.set('isActive', active);
  if (student) query.set('studentId', String(student.id));
  const qs = query.toString();

  const report = useLoad(() => api.get<ReportTable>(`/api/reports/${kind}?${qs}`), [kind, qs]);

  async function save(format: 'Xlsx' | 'Csv') {
    setError('');
    try {
      await api.download(`/api/reports/${kind}/export?${qs}&format=${format}`, `rapor.${format === 'Xlsx' ? 'xlsx' : 'csv'}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Dosya indirilemedi.');
    }
  }

  return (
    <div className="stack">
    <MonthEndFiles departments={departments.data ?? []} />
    <Card title="Raporlar" subtitle="Ekrandaki tablo ile indirilen dosya aynı filtrelerle üretilir.">
      <Filters>
        <Field label="Rapor">
          <select value={kind} onChange={(e) => setKind(e.target.value)}>
            {kinds.map((k) => <option key={k.id} value={k.id}>{k.label}</option>)}
          </select>
        </Field>
        {needsYear && (
          <Field label="Yıl"><input type="number" value={year} min={2000} max={2100} onChange={(e) => setYear(Number(e.target.value))} /></Field>
        )}
        {current.needsMonth && (
          <Field label="Ay">
            <select value={month} onChange={(e) => setMonth(Number(e.target.value))}>
              {Array.from({ length: 12 }, (_, i) => <option key={i} value={i + 1}>{monthName(i + 1)}</option>)}
            </select>
          </Field>
        )}
        {(
          <Field label="Bölüm">
            <select value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
              <option value="">Tümü</option>
              {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </Field>
        )}
        {(
          <Field label="Sorumlu personel">
            <select value={advisorId} onChange={(e) => setAdvisorId(e.target.value)}>
              <option value="">Tümü</option>
              {advisors.data?.map((a) => <option key={a.id} value={a.id}>{a.fullName}</option>)}
            </select>
          </Field>
        )}
        <Field label="Çalışma durumu">
          <select value={active} onChange={(e) => setActive(e.target.value)}>
            <option value="">Hepsi</option>
            <option value="true">Aktif</option>
            <option value="false">Pasif</option>
          </select>
        </Field>
      </Filters>

      <div style={{ margin: '4px 0 12px' }}>
        <span className="muted small">Öğrenci bazında rapor için öğrenci seçin (boşsa tüm öğrenciler):</span>
        <StudentPicker value={student} onChange={setStudent} />
      </div>

      <div className="row" style={{ marginBottom: 12 }}>
        <button className="btn" onClick={() => save('Xlsx')} disabled={!report.data}>Excel olarak indir</button>
        <button className="btn" onClick={() => save('Csv')} disabled={!report.data}>CSV olarak indir</button>
      </div>

      {(error || report.error) && <Alert>{error || report.error}</Alert>}
      {report.loading && <p className="muted">Yükleniyor…</p>}
      {report.data && (
        <>
          <h3 style={{ margin: '4px 0 8px' }}>{report.data.title}</h3>
          {report.data.rows.length === 0 ? (
            <Empty>Bu filtrelerle gösterilecek kayıt yok.</Empty>
          ) : (
            <div className="scroll-x">
              <table className="table">
                <thead><tr>{report.data.columns.map((c) => <th key={c}>{c}</th>)}</tr></thead>
                <tbody>
                  {report.data.rows.map((row, i) => (
                    <tr key={i}>{row.map((cell, j) => <td key={j} className={kind === 'DetailedTimesheet' && j > 3 ? 'center-cell' : undefined}>{cell === null || cell === '' ? (kind === 'DetailedTimesheet' ? '' : '—') : typeof cell === 'number' ? cell.toLocaleString('tr-TR', { minimumFractionDigits: report.data!.columns[j].endsWith('(TL)') ? 2 : 0 }) : /^\d{4}-\d{2}-\d{2}$/.test(String(cell)) ? fmtDate(String(cell)) : String(cell)}</td>)}</tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
          <p className="muted small" style={{ marginTop: 8 }}>{report.data.rows.length} satır</p>
        </>
      )}
    </Card>
    </div>
  );
}

/** Ay sonunda ödeme birimine gönderilen iki Excel dosyası; ay ya da dönemin tamamı için. */
function MonthEndFiles({ departments }: { departments: Department[] }) {
  const { selected } = useTerm();
  const termMonth = useTermMonth();
  // Dönemin ayları (eylül–haziran); içinde bulunulan ay seçili gelir.
  const months: { year: number; month: number }[] = [];
  if (selected) {
    const end = new Date(`${selected.endDate}T00:00:00`);
    for (const d = new Date(`${selected.startDate.slice(0, 7)}-01T00:00:00`); d <= end; d.setMonth(d.getMonth() + 1))
      months.push({ year: d.getFullYear(), month: d.getMonth() + 1 });
  }
  const initial = `${termMonth.year}-${termMonth.month}`;
  const [period, setPeriod] = useState(months.some((m) => `${m.year}-${m.month}` === initial) ? initial : '');
  const [departmentId, setDepartmentId] = useState('');
  const [busy, setBusy] = useState('');
  const [error, setError] = useState('');

  async function save(kind: 'PaymentSummary' | 'WorkDates') {
    setError('');
    setBusy(kind);
    const q = new URLSearchParams({ format: 'Xlsx' });
    if (period) {
      const [y, m] = period.split('-');
      q.set('year', y);
      q.set('month', m);
    }
    if (departmentId) q.set('departmentId', departmentId);
    try {
      await api.download(`/api/reports/${kind}/export?${q}`, kind === 'PaymentSummary' ? 'odeme-ozeti.xlsx' : 'calisma-tarihleri.xlsx');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Dosya indirilemedi.');
    } finally {
      setBusy('');
    }
  }

  return (
    <Card title="Ay sonu Excel dosyaları" subtitle="Ayı seçip iki dosyayı indirin. Yalnızca gönderilmiş plandaki, karekodla (ya da elle) devamı kaydedilmiş günler sayılır.">
      <Filters>
        <Field label="Ay">
          <select value={period} onChange={(e) => setPeriod(e.target.value)}>
            {months.map((m) => <option key={`${m.year}-${m.month}`} value={`${m.year}-${m.month}`}>{monthYear(m.year, m.month)}</option>)}
            <option value="">Dönemin tamamı{selected ? ` (${selected.label})` : ''}</option>
          </select>
        </Field>
        <Field label="Bölüm">
          <select value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
            <option value="">Tümü</option>
            {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        </Field>
      </Filters>
      {error && <Alert>{error}</Alert>}
      <div className="excel-grid">
        <div className="excel-card">
          <strong>1. Ödeme özeti</strong>
          <p className="muted small">Kişi başına tek satır: T.C. kimlik no, ad soyad, telefon, IBAN, çalışma saati, ödenecek tutar{selected ? ` (günlük ${selected.dailyWage.toLocaleString('tr-TR')} TL)` : ''}.</p>
          <button className="btn primary" disabled={!!busy} onClick={() => save('PaymentSummary')}>{busy === 'PaymentSummary' ? 'Hazırlanıyor…' : 'Özet Excel indir'}</button>
        </div>
        <div className="excel-card">
          <strong>2. Çalışma tarihleri</strong>
          <p className="muted small">Her kişinin çalıştığı her tarih ayrı satırda; ikinci sayfada kişi başına toplam gün ve tarih listesi.</p>
          <button className="btn primary" disabled={!!busy} onClick={() => save('WorkDates')}>{busy === 'WorkDates' ? 'Hazırlanıyor…' : 'Tarih tarih Excel indir'}</button>
        </div>
      </div>
    </Card>
  );
}
