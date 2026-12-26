import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../../api/client';
import type { SignatureSheet, WorkUnit } from '../../api/types';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { importError } from '../../components/StudentImport';
import { Alert, Card, Empty, Field, MonthPicker } from '../../components/ui';
import { monthYear, todayIso } from '../../format';
import { useLoad } from '../../useLoad';

/**
 * Fakülte dışındaki birimlerde çalışan öğrencilerin aylık imza çizelgesi: Excel indirilir, birimde imzalatılır,
 * dönen imzalar aynı tabloda işaretlenip devam kaydına işlenir.
 */
export default function SignatureSheetPage() {
  const { isArchive } = useTerm();
  const termMonth = useTermMonth();
  const units = useLoad(() => api.get<WorkUnit[]>('/api/work-units'), []);
  const external = (units.data ?? []).filter((u) => u.isExternal);
  const [unitId, setUnitId] = useState('');
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const [changes, setChanges] = useState<Map<string, boolean>>(new Map());
  const [message, setMessage] = useState<{ kind: 'error' | 'info'; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  const unit = unitId || (external[0] ? String(external[0].id) : '');
  const sheet = useLoad(() => (unit ? api.get<SignatureSheet>(`/api/signature-sheets/${unit}?year=${year}&month=${month}`) : Promise.resolve(null)), [unit, year, month]);
  useEffect(() => { setChanges(new Map()); setMessage(null); }, [unit, year, month]);

  const data = sheet.data;
  const today = todayIso();

  function toggle(studentId: number, date: string, signed: boolean) {
    const key = `${studentId}|${date}`;
    setChanges((c) => {
      const copy = new Map(c);
      if (copy.has(key)) copy.delete(key);   // eski haline döndü
      else copy.set(key, !signed);
      return copy;
    });
  }

  async function download() {
    setMessage(null);
    try {
      await api.download(`/api/signature-sheets/${unit}/export?year=${year}&month=${month}`, 'imza-cizelgesi.xlsx');
    } catch (err) {
      setMessage({ kind: 'error', text: importError(err, 'Dosya indirilemedi.') });
    }
  }

  async function save() {
    setBusy(true);
    setMessage(null);
    try {
      await api.put(`/api/signature-sheets/${unit}/signatures`, {
        year, month,
        changes: [...changes].map(([key, signed]) => ({ studentId: Number(key.split('|')[0]), date: key.split('|')[1], signed })),
      });
      setChanges(new Map());
      sheet.reload();
      setMessage({ kind: 'info', text: 'İmzalar devam kaydına işlendi.' });
    } catch (err) {
      setMessage({ kind: 'error', text: importError(err, 'İmzalar kaydedilemedi.') });
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Fakülte dışı birimler" subtitle="Çizelgeyi indirip birimde imzalatın. İmzalı çizelge gelince imzalanan günlere tıklayıp kaydedin; günler saat ve ödeme raporlarına yansır.">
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
            <button className="btn primary" onClick={download} disabled={!data || data.students.length === 0}>Excel olarak indir</button>
          </div>
          {message && <Alert kind={message.kind}>{message.text}</Alert>}
          {sheet.error && <Alert>{sheet.error}</Alert>}
          {sheet.loading && !data && <p className="muted">Yükleniyor…</p>}
          {data && data.students.length === 0 && <Empty>{monthYear(year, month)} için bu birimde planı gönderilmiş öğrenci yok.</Empty>}
          {data && data.students.length > 0 && (
            <>
              <div className="scroll-x">
                <table className="day-grid">
                  <thead>
                    <tr><th rowSpan={2} className="name">Ad soyad</th>{data.days.map((d) => <th key={d.date}>{Number(d.date.slice(8))}</th>)}</tr>
                    <tr>{data.days.map((d) => <th key={d.date}>{d.weekday}</th>)}</tr>
                  </thead>
                  <tbody>
                    {data.students.map((s) => (
                      <tr key={s.studentId}>
                        <td className="name">{s.fullName}<small>{s.studentNumber}</small></td>
                        {s.cells.map((c, i) => {
                          const date = data.days[i].date;
                          if (c === 'Off' || c === 'Leave') return <td key={date} className="hatched" title={c === 'Leave' ? 'İzinli' : 'Çalışma günü değil'}>{c === 'Leave' ? 'İ' : ''}</td>;
                          const change = changes.get(`${s.studentId}|${date}`);
                          const signed = change ?? c === 'Signed';
                          const locked = isArchive || date > today;
                          return (
                            <td key={date} className={`sign ${signed ? 'signed' : ''} ${change !== undefined ? 'changed' : ''}`}>
                              <button disabled={locked} aria-pressed={signed} title={locked ? 'Çalışma günü' : signed ? 'İmzalı' : 'İmzalandı olarak işaretle'}
                                aria-label={`${s.fullName} ${date}`} onClick={() => toggle(s.studentId, date, c === 'Signed')}>{signed ? '✓' : ''}</button>
                            </td>
                          );
                        })}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div className="row" style={{ marginTop: 12 }}>
                {!isArchive && <button className="btn primary" onClick={save} disabled={busy || changes.size === 0}>{busy ? 'Kaydediliyor…' : 'İmzaları kaydet'}</button>}
                {changes.size > 0 && <span className="muted small">{changes.size} değişiklik kaydedilmedi</span>}
                <span className="legend"><span><i className="dot hatched" />Çalışmadığı gün</span><span><i className="dot sign-dot" />İmzalanacak gün</span><span>✓ İmzası işlendi</span><span>İ İzinli</span></span>
              </div>
            </>
          )}
          {data && data.withoutPlan.length > 0 && <p className="muted small" style={{ marginTop: 10 }}>Bu ay planını göndermediği için çizelgede yer almayanlar: {data.withoutPlan.join(', ')}</p>}
        </>
      )}
    </Card>
  );
}
