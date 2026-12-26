import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../../api/client';
import type { SignatureSheet, WorkUnit } from '../../api/types';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { importError } from '../../components/StudentImport';
import { Alert, Badge, Card, Empty, Field, MonthPicker } from '../../components/ui';
import { useLoad } from '../../useLoad';

/**
 * Fakülte dışındaki birimlerde çalışan öğrenciler: birim seçilir, öğrencileri listelenir, imza listesi Excel olarak indirilir.
 * Günler elle seçilmez, öğrencinin planından gelir.
 */
export default function SignatureSheetPage() {
  const { isArchive } = useTerm();
  const termMonth = useTermMonth();
  const units = useLoad(() => api.get<WorkUnit[]>('/api/work-units'), []);
  const external = (units.data ?? []).filter((u) => u.isExternal);
  const [unitId, setUnitId] = useState('');
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const [message, setMessage] = useState<{ kind: 'error' | 'info'; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  const unit = unitId || (external[0] ? String(external[0].id) : '');
  const query = `year=${year}&month=${month}`;
  const sheet = useLoad(() => (unit ? api.get<SignatureSheet>(`/api/signature-sheets/${unit}?${query}`) : Promise.resolve(null)), [unit, year, month]);
  useEffect(() => { setMessage(null); }, [unit, year, month]);

  const data = sheet.data;
  const planned = (data?.students ?? []).filter((s) => s.hasPlan).length;

  async function run(action: () => Promise<unknown>, failed: string, done?: string) {
    setBusy(true);
    setMessage(null);
    try {
      await action();
      if (done) {
        sheet.reload();
        setMessage({ kind: 'info', text: done });
      }
    } catch (err) {
      setMessage({ kind: 'error', text: importError(err, failed) });
    } finally {
      setBusy(false);
    }
  }

  const download = () => run(() => api.download(`/api/signature-sheets/${unit}/export?${query}`, 'imza-listesi.xlsx'), 'Dosya indirilemedi.');
  const record = () => run(() => api.post(`/api/signature-sheets/${unit}/record?${query}`, {}), 'İmzalar işlenemedi.', 'İmzalar devam kaydına işlendi.');

  return (
    <div className="stack">
      <Card title="Fakülte dışı birimler" subtitle="Birimi seçin ve imza listesini indirin. Çalışma günleri öğrencinin planından gelir.">
        {units.error && <Alert>{units.error}</Alert>}
        {units.data && external.length === 0 && (
          <Empty>Fakülte dışı birim yok. <Link to="/tanimlar?sekme=units">Çalışma birimleri</Link> sekmesinde birimi "Fakülte dışında" olarak işaretleyin.</Empty>
        )}
        {external.length > 0 && (
          <>
            <div className="sheet-bar">
              <Field label="Çalışma birimi">
                <select value={unit} onChange={(e) => setUnitId(e.target.value)}>
                  {external.map((u) => <option key={u.id} value={u.id}>{u.name}</option>)}
                </select>
              </Field>
              <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
              <button className="btn primary" onClick={download} disabled={busy || planned === 0}>İmza listesini indir</button>
            </div>
            {message && <Alert kind={message.kind}>{message.text}</Alert>}
            {sheet.error && <Alert>{sheet.error}</Alert>}
            {sheet.loading && !data && <p className="muted">Yükleniyor…</p>}
            {data && data.students.length === 0 && <Empty>Bu birimde öğrenci yok.</Empty>}
            {data && data.students.length > 0 && (
              <table className="table">
                <thead><tr><th>Ad soyad</th><th>Öğrenci no</th><th>Bölüm</th><th>Çalışma günü</th><th>İzinli</th><th>İşlenen imza</th></tr></thead>
                <tbody>
                  {data.students.map((s) => (
                    <tr key={s.studentId}>
                      <td><Link to={`/ogrenciler/${s.studentId}`}>{s.fullName}</Link></td>
                      <td>{s.studentNumber}</td>
                      <td>{s.departmentName}</td>
                      {s.hasPlan
                        ? <><td>{s.workDays}</td><td>{s.leaveDays || '–'}</td><td>{s.recordedDays} / {s.workDays}</td></>
                        : <td colSpan={3}><Badge tone="amber">Planını göndermedi, listede yer almaz</Badge></td>}
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </>
        )}
      </Card>

      {!isArchive && data && planned > 0 && (
        <Card title="İmzalı liste geri geldiğinde" subtitle="Bugüne kadarki çalışma günleri topluca işlenir, saat ve ödeme raporlarına yansır.">
          <p className="muted small" style={{ marginBottom: 12 }}>İmzası eksik gün varsa önce <Link to="/devamsizlik">Devamsızlık</Link> sayfasına girin; o gün işlenmez.</p>
          <div className="row">
            <button className="btn primary" onClick={record} disabled={busy || data.pendingDays === 0}>{busy ? 'Bekleyin…' : 'İmzaları işle'}</button>
            <span className="muted small">{data.pendingDays > 0 ? `${data.pendingDays} gün işlenecek` : 'İşlenecek yeni gün yok'}</span>
          </div>
        </Card>
      )}
    </div>
  );
}
