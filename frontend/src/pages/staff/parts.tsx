import { useState, type FormEvent, type ReactNode } from 'react';
import { api, ApiError } from '../../api/client';
import type { Absence, Leave, PlanCalendar, WorkPlan } from '../../api/types';
import { Alert, Badge, Empty, Field, Modal } from '../../components/ui';
import { PlanMonthView } from '../../planColors';
import { useLoad } from '../../useLoad';
import {
  fmtDate, fmtDateTime, hoursLabel, leaveReasonLabels, leaveStatusLabels, leaveTone, monthYear, planActionLabels, monthStarted, planState, todayIso,
} from '../../format';

const msg = (err: unknown, fallback: string) => (err instanceof ApiError ? err.message : fallback);

/** Sekreterin planı notla geri çevirmesi: ayı başlamamış plan reddedilir, süren ay için düzenleme istenir. */
function RevisionModal({ plan, onClose, onDone }: { plan: WorkPlan; onClose: () => void; onDone: () => void }) {
  const [note, setNote] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const reject = !monthStarted(plan.year, plan.month);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      await api.post(`/api/work-plans/${plan.id}/revision-request`, { note: note.trim() });
      onDone();
      onClose();
    } catch (err) {
      setError(msg(err, reject ? 'Plan reddedilemedi.' : 'Düzenleme istenemedi.'));
      setBusy(false);
    }
  }

  return (
    <Modal title={`${plan.studentName ?? 'Öğrenci'} · ${monthYear(plan.year, plan.month)} ${reject ? 'planını reddet' : 'için düzenleme iste'}`} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <p className="muted small">{reject
          ? 'Öğrenci notu bildirim olarak görür, planı düzenleyip yeniden gönderir. Yeniden gönderene kadar plan geçerli olmaz; bu aydaki izinleri iade edilir.'
          : 'Öğrenci notu bildirim olarak görür, planı düzenleyip yeniden gönderir. Yeniden gönderilene kadar mevcut plan geçerlidir.'}</p>
        <Field label="Öğrenciye not">
          <textarea rows={3} value={note} onChange={(e) => setNote(e.target.value)} required maxLength={1000} placeholder="Örn. ikinci haftaya bir gün daha ekleyin." />
        </Field>
        <button className="btn primary wide" disabled={busy}>{busy ? 'Gönderiliyor…' : reject ? 'Planı reddet' : 'Düzenleme iste'}</button>
      </form>
    </Modal>
  );
}

/**
 * Sekreterin notlu plan düzeltmesi: günleri takvimden değiştirir. Plandan çıkarılan günlerdeki izinler iptal
 * edilir ve hak iade edilir; devam kaydı olan gün çıkarılamaz.
 */
function CorrectionModal({ plan, onClose, onDone }: { plan: WorkPlan; onClose: () => void; onDone: () => void }) {
  const cal = useLoad(() => api.get<PlanCalendar>(`/api/work-plans/students/${plan.studentId}/calendar?year=${plan.year}&month=${plan.month}`), [plan.id]);
  const [picked, setPicked] = useState<Set<string>>(() => new Set(plan.days.map((d) => d.date)));
  const [note, setNote] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const headers = ['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'];
  const days = cal.data?.days ?? [];
  const offset = days.length ? (new Date(days[0].date + 'T00:00:00').getDay() + 6) % 7 : 0;

  function toggle(date: string) {
    setPicked((p) => {
      const copy = new Set(p);
      if (copy.has(date)) copy.delete(date);
      else copy.add(date);
      return copy;
    });
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      await api.put(`/api/work-plans/students/${plan.studentId}`, {
        year: plan.year,
        month: plan.month,
        days: [...picked].sort().map((date) => ({ date })),
        correctionNote: note.trim(),
      });
      onDone();
      onClose();
    } catch (err) {
      setError(msg(err, 'Plan düzeltilemedi.'));
      setBusy(false);
    }
  }

  return (
    <Modal title={`${plan.studentName ?? 'Öğrenci'} · ${monthYear(plan.year, plan.month)} planını düzelt`} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        {cal.error && <Alert>{cal.error}</Alert>}
        <p className="muted small">Bugün ve sonrasındaki günlere dokunarak ekleyin veya çıkarın; geçmiş günler değiştirilemez. Çıkarılan günlerdeki izinler iptal edilir ve öğrencinin izin hakkı iade edilir.</p>
        <div className="cal" style={{ margin: '8px 0 12px' }}>
          {headers.map((h) => <div key={h} className="cal-head">{h}</div>)}
          {Array.from({ length: offset }).map((_, i) => <div key={`o${i}`} className="cal-cell empty-cell" />)}
          {days.map((d) => {
            const on = picked.has(d.date);
            // Geçmiş günler kilitli: plan geçmişe yönelik düzeltilemez.
            const past = d.date < todayIso();
            const can = !past && (d.isSelectable || on);
            return (
              <div key={d.date} className={`cal-cell ${on ? 'pickGreen' : d.isSelectable ? 'Gray' : 'Red'} ${can ? 'clickable' : ''} ${past ? 'locked' : ''}`}
                onClick={() => can && toggle(d.date)} role={can ? 'button' : undefined} title={d.label}>
                <span className="num">{Number(d.date.slice(8))}</span>
                <span className="lbl">{on ? 'Çalışma günü' : d.label}</span>
              </div>
            );
          })}
        </div>
        <Field label="Düzeltme notu (öğrenciye görünür)">
          <textarea rows={2} value={note} onChange={(e) => setNote(e.target.value)} required maxLength={1000} placeholder="Örn. 3 Kasım yerine 4 Kasım." />
        </Field>
        <div className="row">
          <button className="btn primary" disabled={busy || picked.size === 0}>{busy ? 'Kaydediliyor…' : 'Düzeltmeyi kaydet'}</button>
          <span className="muted">{picked.size} gün</span>
        </div>
      </form>
    </Modal>
  );
}

export function PlanItem({ plan, canReview: canReviewRole, onChanged, showStudent = true }: { plan: WorkPlan; canReview: boolean; onChanged: () => void; showStudent?: boolean }) {
  // Geçmiş ayların planı yalnızca görüntülenir (sekreter dahil).
  const now = new Date();
  const isPastMonth = plan.year * 12 + plan.month < now.getFullYear() * 12 + now.getMonth() + 1;
  const canReview = canReviewRole && !isPastMonth;
  const [modal, setModal] = useState<'revision' | 'correct' | null>(null);
  const [open, setOpen] = useState(false);
  const [history, setHistory] = useState(false);
  const canRequest = canReview && (plan.status === 'Submitted' || plan.status === 'Resubmitted');
  return (
    <div className="list-item">
      <div className="row between link-row" onClick={() => setOpen((o) => !o)} role="button" title="Aylık takvimi göster">
        <strong>
          {showStudent && plan.studentName ? `${plan.studentName} · ` : ''}
          {monthYear(plan.year, plan.month)}
        </strong>
        <Badge tone={planState(plan).tone}>{planState(plan).label}</Badge>
      </div>
      <p className="muted small">
        {showStudent && plan.departmentName ? `${plan.departmentName} · ` : ''}
        {plan.plannedDays} gün · {hoursLabel(plan.plannedHours)} saat · Son kayıt {fmtDateTime(plan.lastSavedAt)}
      </p>
      <p>
        {plan.days.map((d) => fmtDate(d.date).slice(0, 5)).join(', ')}
      </p>
      {plan.studentNote && <p className="muted small">Öğrenci notu: {plan.studentNote}</p>}
      {plan.reviewedByName && plan.reviewNote && (
        <p className="muted small">
          Sekreter notu ({plan.reviewedByName} · {fmtDateTime(plan.reviewedAt)}): {plan.reviewNote}
        </p>
      )}
      {open && plan.studentId && <PlanCalendarPanel studentId={plan.studentId} year={plan.year} month={plan.month} />}
      {history && <PlanHistory plan={plan} />}
      <div className="row" style={{ marginTop: 8 }}>
        {plan.studentId && (
          <button className="btn small" onClick={() => setOpen((o) => !o)}>{open ? 'Takvimi gizle' : 'Takvimi göster'}</button>
        )}
        {(plan.revisions?.length ?? 0) > 0 && (
          <button className="btn small" onClick={() => setHistory((h) => !h)}>{history ? 'Geçmişi gizle' : `Geçmiş (${plan.revisions!.length})`}</button>
        )}
        {canRequest && <button className="btn small" onClick={() => setModal('revision')}>{monthStarted(plan.year, plan.month) ? 'Düzenleme iste' : 'Reddet'}</button>}
        {canReview && plan.studentId && <button className="btn small primary" onClick={() => setModal('correct')}>Düzelt</button>}
        {canReviewRole && isPastMonth && <span className="muted small">Geçmiş ay · yalnızca görüntülenir</span>}
      </div>
      {modal === 'revision' && <RevisionModal plan={plan} onClose={() => setModal(null)} onDone={onChanged} />}
      {modal === 'correct' && <CorrectionModal plan={plan} onClose={() => setModal(null)} onDone={onChanged} />}
    </div>
  );
}

/** Plan geçmişi: her gönderim, düzenleme talebi ve düzeltme; o anki gün listesiyle. */
export function PlanHistory({ plan }: { plan: WorkPlan }) {
  return (
    <ol className="timeline">
      {(plan.revisions ?? []).map((r, i) => (
        <li key={i}>
          <strong>{planActionLabels[r.action]}</strong>
          <span className="muted small"> · {fmtDateTime(r.at)}{r.byName ? ` · ${r.byName}` : ''}</span>
          <div className="small">{r.days.length} gün: {r.days.map((d) => fmtDate(d).slice(0, 5)).join(', ') || '—'}</div>
          {r.note && <div className="small muted">Not: {r.note}</div>}
        </li>
      ))}
    </ol>
  );
}

/** Öğrencinin o ayki takvimi: seçtiği günler ve ders durumuna göre renkler. */
function PlanCalendarPanel({ studentId, year, month }: { studentId: number; year: number; month: number }) {
  const cal = useLoad(() => api.get<PlanCalendar>(`/api/work-plans/students/${studentId}/calendar?year=${year}&month=${month}`), [studentId, year, month]);
  return (
    <div style={{ marginTop: 12 }}>
      {cal.error && <Alert>{cal.error}</Alert>}
      {cal.data && <PlanMonthView days={cal.data.days} />}
    </div>
  );
}

/** İzin listesi. İzinler onay beklemez; sekreter gerekirse iptal eder. */
export function LeaveTable({ leaves, canCancel, onChanged, showStudent = true }: { leaves: Leave[]; canCancel: boolean; onChanged: () => void; showStudent?: boolean }) {
  const [cancelling, setCancelling] = useState<Leave | null>(null);
  const [note, setNote] = useState('');
  const [error, setError] = useState('');
  if (leaves.length === 0) return <Empty>Kayıt bulunamadı.</Empty>;

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!cancelling) return;
    setError('');
    try {
      await api.post(`/api/leaves/${cancelling.id}/cancel`, { note: note.trim() || null });
      setCancelling(null);
      setNote('');
      onChanged();
    } catch (err) {
      setError(msg(err, 'İzin iptal edilemedi.'));
    }
  }

  return (
    <>
      <table className="table">
        <thead>
          <tr>
            {showStudent && <th>Öğrenci</th>}
            <th>İzin günü</th><th>Süre</th><th>Gerekçe</th><th>Alındığı gün</th><th>Durum</th><th></th>
          </tr>
        </thead>
        <tbody>
          {leaves.map((l) => (
            <tr key={l.id}>
              {showStudent && <td>{l.studentName}<div className="muted small">{l.studentNumber} · {l.departmentName}</div></td>}
              <td>{fmtDate(l.startDate)}{l.startDate !== l.endDate && ` – ${fmtDate(l.endDate)}`}</td>
              <td>{l.daysCounted} gün</td>
              <td>
                {leaveReasonLabels[l.reason] ?? <span className="muted">—</span>}
                {l.cancelNote && <div className="muted small">İptal notu: {l.cancelNote}</div>}
              </td>
              <td>{fmtDate(l.appliedOn)}</td>
              <td>
                <Badge tone={leaveTone[l.status]}>{leaveStatusLabels[l.status]}</Badge>
                {l.cancelledByName && <div className="muted small">{l.cancelledByName}</div>}
              </td>
              <td>
                {canCancel && l.status === 'Approved' && (
                  <button className="btn small danger" onClick={() => setCancelling(l)}>İptal et</button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {cancelling && (
        <Modal title="İzni iptal et" onClose={() => setCancelling(null)}>
          <form onSubmit={submit}>
            {error && <Alert>{error}</Alert>}
            <p className="muted small">
              {cancelling.studentName} · {fmtDate(cancelling.startDate)}. İzin silinmez; iptal edildi olarak saklanır ve gün izin hakkından düşmez.
            </p>
            <Field label="Not (isteğe bağlı)">
              <textarea rows={3} value={note} onChange={(e) => setNote(e.target.value)} maxLength={1000} />
            </Field>
            <button className="btn primary wide">İptal et</button>
          </form>
        </Modal>
      )}
    </>
  );
}

export function AbsenceTable({ absences, canRevoke, onChanged, showStudent = true }: { absences: Absence[]; canRevoke: boolean; onChanged: () => void; showStudent?: boolean }) {
  const [revoking, setRevoking] = useState<Absence | null>(null);
  const [reason, setReason] = useState('');
  const [error, setError] = useState('');
  if (absences.length === 0) return <Empty>Kayıt bulunamadı.</Empty>;

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!revoking) return;
    setError('');
    try {
      await api.post(`/api/absences/${revoking.id}/revoke`, { reason: reason.trim() });
      setRevoking(null);
      setReason('');
      onChanged();
    } catch (err) {
      setError(msg(err, 'Geri alınamadı.'));
    }
  }

  return (
    <>
      <table className="table">
        <thead>
          <tr>{showStudent && <th>Öğrenci</th>}<th>Tarih</th><th>Not</th><th>Kaydeden</th><th></th></tr>
        </thead>
        <tbody>
          {absences.map((a) => (
            <tr key={a.id}>
              {showStudent && <td>{a.studentName}<div className="muted small">{a.departmentName}</div></td>}
              <td>{fmtDate(a.date)}</td>
              <td>{a.note}</td>
              <td>{a.recordedByName}</td>
              <td>
                {a.isRevoked ? (
                  <Badge tone="gray">Geri alındı</Badge>
                ) : (
                  canRevoke && <button className="btn small danger" onClick={() => setRevoking(a)}>Geri al</button>
                )}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {revoking && (
        <Modal title="Devamsızlık kaydını geri al" onClose={() => setRevoking(null)}>
          <form onSubmit={submit}>
            {error && <Alert>{error}</Alert>}
            <p className="muted small">Kayıt silinmez; geri alındı olarak saklanır.</p>
            <Field label="Gerekçe">
              <textarea rows={3} value={reason} onChange={(e) => setReason(e.target.value)} required minLength={3} maxLength={500} />
            </Field>
            <button className="btn primary wide">Geri al</button>
          </form>
        </Modal>
      )}
    </>
  );
}

export function Filters({ children }: { children: ReactNode }) {
  return <div className="filters">{children}</div>;
}
