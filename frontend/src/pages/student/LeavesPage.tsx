import { useEffect, useState } from 'react';
import { api, ApiError } from '../../api/client';
import type { Leave, LeaveCalendar, LeaveReason } from '../../api/types';
import { Alert, Badge, Card, Empty, Field, MonthPicker, Stat } from '../../components/ui';
import { fmtDate, leaveStatusLabels, leaveTone, todayIso, leaveReasonLabels } from '../../format';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';

const headers = ['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'];

/**
 * İzin: öğrencinin önüne o ayın çalışma takvimi açılır, yalnızca gönderilmiş plandaki çalışma günleri seçilebilir.
 * Gerekçe listeden seçilir, serbest açıklama yoktur. İzin onay beklemez; sorumlu personel bilgilendirilir.
 * Ayın bütün çalışma günleri için izin alınamaz (ayda en az bir gün çalışılmalıdır).
 */
export default function LeavesPage() {
  const { isArchive } = useTerm();
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);

  const calendar = useLoad(() => api.get<LeaveCalendar>(`/api/leaves/me/calendar?year=${year}&month=${month}`), [year, month]);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves/me'), []);

  const [picked, setPicked] = useState<Set<string>>(new Set());
  const [reason, setReason] = useState<LeaveReason | ''>('');
  const [message, setMessage] = useState<{ kind: 'error' | 'warn' | 'info'; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => setPicked(new Set()), [calendar.data]);

  const cal = calendar.data;
  const b = cal?.balance;
  const offset = cal && cal.days.length ? (new Date(cal.days[0].date + 'T00:00:00').getDay() + 6) % 7 : 0;

  const workDays = cal?.days.filter((d) => d.isWorkDay) ?? [];
  const freeWorkDays = workDays.filter((d) => !d.isOnLeave).length;

  function toggle(date: string) {
    if (b && b.remaining <= 0 && !picked.has(date)) {
      setMessage({ kind: 'error', text: 'İzin hakkınız bitmiştir.' });
      return;
    }
    setMessage(null);
    setPicked((p) => {
      const copy = new Set(p);
      if (copy.has(date)) {
        copy.delete(date);
        return copy;
      }
      if (copy.size + 1 >= freeWorkDays) {
        setMessage({ kind: 'warn', text: 'Bir ay içinde en az bir gün çalışmanız gerekir; ayın tüm çalışma günleri için izin alamazsınız.' });
        return copy;
      }
      copy.add(date);
      return copy;
    });
  }

  async function submit() {
    if (!reason) {
      setMessage({ kind: 'warn', text: 'İzin gerekçesini seçin.' });
      return;
    }
    setBusy(true);
    setMessage(null);
    try {
      const created = await api.post<Leave[]>('/api/leaves/me', {
        days: [...picked].sort(),
        reason,
      });
      setReason('');
      setMessage({ kind: 'info', text: `${created.length} gün için izniniz kaydedildi. Sorumlu personeliniz bilgilendirildi.` });
      calendar.reload();
      leaves.reload();
    } catch (err) {
      setMessage({ kind: 'error', text: errorText(err, 'İzin alınamadı.') });
    } finally {
      setBusy(false);
    }
  }

  async function cancel(leave: Leave) {
    setMessage(null);
    try {
      await api.post(`/api/leaves/me/${leave.id}/cancel`);
      calendar.reload();
      leaves.reload();
    } catch (err) {
      setMessage({ kind: 'error', text: errorText(err, 'İzin iptal edilemedi.') });
    }
  }

  const today = todayIso();

  return (
    <div className="stack">
      <div className="stats">
        <Stat label={b ? `${b.year}-${b.year + 1} izin hakkı` : 'İzin hakkı'} value={b ? `${b.limit} gün` : '–'} tone="blue" />
        <Stat label="Kullanılan" value={b ? `${b.used} gün` : '–'} hint={b ? `${b.leaveDays} gün izin, ${b.absenceDays} gün devamsızlık` : undefined} tone="amber" />
        <Stat label="Kalan" value={b ? `${Math.max(0, b.remaining)} gün` : '–'} tone={b && b.remaining <= 0 ? 'red' : 'green'} />
      </div>
      {b && b.remaining <= 0 ? (
        <Alert kind="error"><strong>İzin hakkınız bitmiştir.</strong> Bu dönem ({b.year}-{b.year + 1}) için {b.limit} günlük hakkın tamamı kullanıldı.</Alert>
      ) : (
        b?.warnings.map((w, i) => <Alert key={i} kind="warn">{w.message}</Alert>)
      )}

      <div className="two-col">
        <Card title={isArchive ? 'İzin takvimi' : 'İzin al'} subtitle={isArchive ? 'Geçmiş dönemde çalıştığınız ve izin aldığınız günler.' : "Takvimden izin almak istediğiniz çalışma günlerini seçin. Çalışma günü olmayan günler seçilemez."}>
          <div className="row between" style={{ marginBottom: 12 }}>
            <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
          </div>
          {calendar.error && <Alert>{calendar.error}</Alert>}
          {message && <Alert kind={message.kind}>{message.text}</Alert>}
          {cal && !cal.hasApprovedPlan && (
            <Alert kind="info">Bu ay için gönderilmiş bir çalışma planınız yok; izin yalnızca gönderilmiş plandaki çalışma günleri için alınabilir.</Alert>
          )}

          <div className="cal" style={{ marginTop: 12 }}>
            {headers.map((h) => (
              <div key={h} className="cal-head">{h}</div>
            ))}
            {Array.from({ length: offset }).map((_, i) => (
              <div key={`o${i}`} className="cal-cell empty-cell" />
            ))}
            {cal?.days.map((d) => {
              const chosen = picked.has(d.date);
              const cls = d.isOnLeave ? 'leaveOn' : chosen ? 'leavePick' : d.isWorkDay ? 'pickGreen' : 'Gray';
              const label = d.isOnLeave ? 'İzinli' : chosen ? 'İzin için seçildi' : d.isWorkDay ? (d.canSelect ? 'Çalışma günü' : 'Çalışma günü (geçti)') : '';
              return (
                <div
                  key={d.date}
                  className={`cal-cell ${cls} ${d.canSelect ? 'clickable' : ''}`}
                  onClick={() => d.canSelect && toggle(d.date)}
                  role={d.canSelect ? 'button' : undefined}
                  title={label}
                >
                  <span className="num">{Number(d.date.slice(8))}</span>
                  {label && <span className="lbl">{label}</span>}
                </div>
              );
            })}
          </div>

          <div className="legend" style={{ marginTop: 12 }}>
            <span><i className="dot" style={{ background: '#c9efd8' }} />Çalışma günü</span>
            <span><i className="dot" style={{ background: '#fff1c7' }} />İzin için seçtiğiniz gün</span>
            <span><i className="dot" style={{ background: '#e4f1ff' }} />İzinli gün</span>
          </div>

          <Field label="İzin gerekçesi">
            <select value={reason} onChange={(e) => setReason(e.target.value as LeaveReason | '')} required>
              <option value="">Seçin</option>
              {(Object.keys(leaveReasonLabels) as LeaveReason[]).map((r) => (
                <option key={r} value={r}>{leaveReasonLabels[r]}</option>
              ))}
            </select>
          </Field>
          <div className="row">
            <button className="btn primary" disabled={busy || isArchive || picked.size === 0 || !reason} onClick={submit}>
              {busy ? 'Kaydediliyor…' : 'İzin Al'}
            </button>
            <span className="muted">{picked.size} gün seçildi</span>
          </div>
        </Card>

        <Card title={b ? `${b.year}-${b.year + 1} dönemi izinlerim` : "İzinlerim"}>
          {leaves.error && <Alert>{leaves.error}</Alert>}
          {leaves.data?.length === 0 && <Empty>Bu yıl için izniniz yok.</Empty>}
          <div className="stack">
            {leaves.data?.map((l) => (
              <div key={l.id} className="list-item">
                <div className="row between">
                  <strong>
                    {fmtDate(l.startDate)}
                    {l.startDate !== l.endDate && ` – ${fmtDate(l.endDate)}`}
                  </strong>
                  <Badge tone={leaveTone[l.status]}>{leaveStatusLabels[l.status]}</Badge>
                </div>
                <p className="muted small">{l.daysCounted} gün · {leaveReasonLabels[l.reason]} · Alındığı gün {fmtDate(l.appliedOn)}</p>
                {l.status === 'Cancelled' && (
                  <p className="muted small">
                    İptal eden: {l.cancelledByName ?? '—'}{l.cancelNote ? ` · ${l.cancelNote}` : ''}
                  </p>
                )}
                {l.status === 'Approved' && l.startDate >= today && (
                  <div className="row" style={{ marginTop: 8 }}>
                    <button className="btn small danger" onClick={() => cancel(l)}>İzni iptal et</button>
                  </div>
                )}
              </div>
            ))}
          </div>
        </Card>
      </div>
    </div>
  );
}

function errorText(err: unknown, fallback: string): string {
  if (!(err instanceof ApiError)) return fallback;
  const details = Object.values(err.fieldErrors).flat();
  return details.length ? details.join(' ') : err.message;
}
