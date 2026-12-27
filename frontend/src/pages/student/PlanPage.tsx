import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, ApiError } from '../../api/client';
import type { CourseDay, CourseSession, PlanCalendar, WorkPlan } from '../../api/types';
import { Alert, Badge, Card, MonthPicker } from '../../components/ui';
import { courseSessionLabels, fmtDate, fmtDateTime, hoursLabel, monthStarted, monthYear, planState, weekdays } from '../../format';
import { useLoad } from '../../useLoad';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { dayTone } from '../../planColors';

const headers = ['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz'];

export default function PlanPage() {
  const { isArchive } = useTerm();
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);

  const calendar = useLoad(() => api.get<PlanCalendar>(`/api/work-plans/me/calendar?year=${year}&month=${month}`), [year, month]);
  const plan = useLoad(() => api.get<WorkPlan>(`/api/work-plans/me?year=${year}&month=${month}`).catch(() => null), [year, month]);

  const [picked, setPicked] = useState<Set<string>>(new Set());
  const [note, setNote] = useState('');
  // Gün seçimi uyarıları takvimin üstünde, gönderme / kaydetme sonucu düğmelerin hemen üstünde gösterilir.
  const [message, setMessage] = useState<Message | null>(null);
  const [result, setResult] = useState<Message | null>(null);
  const [busy, setBusy] = useState(false);

  // Takvim yüklenince seçimleri sunucudaki duruma getir.
  useEffect(() => {
    const next = new Set<string>();
    calendar.data?.days.forEach((d) => {
      if (d.isSelected) next.add(d.date);
    });
    setPicked(next);
    setNote(plan.data?.studentNote ?? '');
  }, [calendar.data, plan.data]);

  const cal = calendar.data;
  const canEdit = cal?.canEdit ?? false;
  // Her öğrencinin dersi vardır: ders programı dönemde bir kez kaydedilir, o zamana kadar gün seçilemez.
  const missingCourses = !!cal && !isArchive && !cal.courseDaysSaved;
  const needsCourses = canEdit && missingCourses;
  const courseCard = useRef<HTMLDivElement>(null);

  function askForCourses() {
    setMessage({ kind: 'warn', text: 'Önce ders programınızı kaydedin, sonra çalışma günlerinizi seçebilirsiniz.' });
    courseCard.current?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }

  function weekKey(date: string): string {
    const d = new Date(date + 'T00:00:00');
    d.setDate(d.getDate() - ((d.getDay() + 6) % 7));
    return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
  }

  /**
   * Haftada en az `minDaysPerWeek` gün seçilmeyen haftalar. Sunucudaki kuralın aynısı:
   * hafta perşembe gününün düştüğü aya sayılır; seçilebilir günü olmayan ya da sınav haftası olan hafta aranmaz.
   */
  function missingWeeks(): { start: string; end: string; chosen: number }[] {
    if (!cal || cal.days.length === 0) return [];
    const first = cal.days[0].date;
    const last = cal.days[cal.days.length - 1].date;
    const byWeek = new Map<string, typeof cal.days>();
    cal.days.forEach((d) => {
      const k = weekKey(d.date);
      byWeek.set(k, [...(byWeek.get(k) ?? []), d]);
    });
    const result: { start: string; end: string; chosen: number }[] = [];
    byWeek.forEach((days) => {
      const monday = new Date(days[0].date + 'T00:00:00');
      monday.setDate(monday.getDate() - ((monday.getDay() + 6) % 7));
      const thursday = new Date(monday);
      thursday.setDate(monday.getDate() + 3);
      const iso = (x: Date) => `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`;
      if (iso(thursday) < first || iso(thursday) > last) return;
      if (!days.some((d) => d.isSelectable) || days.some((d) => d.isExamPeriod)) return;
      const chosen = days.filter((d) => picked.has(d.date)).length;
      if (chosen < cal.minDaysPerWeek) result.push({ start: days[0].date, end: days[days.length - 1].date, chosen });
    });
    return result;
  }

  function toggle(date: string) {
    if (!cal) return;
    if (needsCourses) {
      askForCourses();
      return;
    }
    if (!picked.has(date)) {
      const maxWeek = cal.maxDaysPerWeek;
      const maxMonth = cal.maxDaysPerMonth;
      if (picked.size >= maxMonth) {
        setMessage({ kind: 'warn', text: `Bir ayda en fazla ${maxMonth} gün seçilebilir.` });
        return;
      }
      const inWeek = [...picked].filter((x) => weekKey(x) === weekKey(date)).length;
      if (inWeek >= maxWeek) {
        setMessage({ kind: 'warn', text: `Bir haftada en fazla ${maxWeek} gün seçilebilir.` });
        return;
      }
    }
    setMessage(null);
    setResult(null);
    setPicked((p) => {
      const copy = new Set(p);
      if (copy.has(date)) copy.delete(date);
      else copy.add(date);
      return copy;
    });
  }

  const sentText = monthStarted(year, month)
    ? 'Planınız geçerli. Değişiklik gerekirse fakülte sekreteri düzenleme isteyebilir ya da planı düzeltebilir.'
    : `Planınız gönderildi. Fakülte sekreteri reddetmezse ${monthYear(year, month)} başında kendiliğinden geçerli olur.`;

  async function save(submit = true) {
    const verb = submit ? 'Plan gönderilemedi' : 'Taslak kaydedilemedi';
    const problems: string[] = [];
    if (!cal) problems.push(calendar.error || 'Takvim yüklenemedi; sayfayı yenileyin.');
    else if (isArchive) problems.push('Geçmiş dönem görüntüleniyor; plan yalnızca etkin dönemde gönderilebilir.');
    else if (!canEdit) problems.push(status === 'Submitted' || status === 'Resubmitted'
      ? 'Bu ayın planı zaten gönderildi. Değişiklik için fakülte sekreterinin düzenleme istemesi gerekir.'
      : `Bu ay için plan gönderilemez: plan en geç ${fmtDate(cal.editDeadline)} tarihine kadar, en erken bir önceki ayın başında gönderilebilir.`);
    else if (needsCourses) problems.push('Önce ders programınızı kaydedin.');
    else {
      if (picked.size === 0) problems.push('Takvimden en az bir çalışma günü seçin.');
      if (submit && picked.size > 0) missing.forEach((w) => problems.push(`${shortDate(w.start)}–${shortDate(w.end)} haftasında en az ${cal.minDaysPerWeek} gün seçmelisiniz (seçilen: ${w.chosen}).`));
    }
    if (problems.length > 0) {
      setResult({ kind: 'error', text: `${verb}:`, items: problems });
      return;
    }
    setBusy(true);
    setMessage(null);
    setResult(null);
    try {
      await api.put('/api/work-plans/me', {
        year,
        month,
        studentNote: note.trim() || null,
        days: [...picked].sort().map((date) => ({ date })),
        submit,
      });
      calendar.reload();
      plan.reload();
      setResult({
        kind: 'info',
        text: submit
          ? sentText
          : 'Taslak kaydedildi. Taslak gönderilmediği için izin ve devam için geçerli değildir; son tarihe kadar gönderin.',
      });
    } catch (err) {
      setResult(failure(err, `${verb}. Sunucuya ulaşılamadı; biraz sonra tekrar deneyin.`, `${verb}:`));
    } finally {
      setBusy(false);
    }
  }

  const missing = canEdit && !needsCourses ? missingWeeks() : [];
  const weeksText = (list: { start: string; end: string }[]) => list.map((w) => `${shortDate(w.start)}–${shortDate(w.end)}`).join(', ');
  const shortDate = (iso: string) => `${iso.slice(8)}.${iso.slice(5, 7)}`;
  const hasExamWeek = !!cal?.days.some((d) => d.isExamPeriod);

  const offset = cal && cal.days.length ? (new Date(cal.days[0].date + 'T00:00:00').getDay() + 6) % 7 : 0;
  const status = cal?.planStatus ?? plan.data?.status ?? null;
  const state = status ? planState({ status, year, month }, true) : null;
  const returned = status === 'RevisionRequested' || status === 'Rejected';   // sekreter geri çevirdi

  return (
    <div className={`two-col ${missingCourses ? 'courses-first' : ''}`}>
      <div className="stack">
        <Card title="Aylık çalışma planı" subtitle={cal ? `Çalışmak istediğiniz günleri seçin. Haftada en az ${cal.minDaysPerWeek}, en fazla ${cal.maxDaysPerWeek} gün; ayda en fazla ${cal.maxDaysPerMonth} gün seçilebilir.` : 'Çalışmak istediğiniz günleri seçin.'}>
          <div className="row between" style={{ marginBottom: 12 }}>
            <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
            {state && <Badge tone={state.tone}>{state.label}</Badge>}
          </div>

          {calendar.error && <Alert>{calendar.error}</Alert>}
          {missingCourses && (
            <Alert kind="warn">
              <strong>Önce ders programınızı kaydedin.</strong> Çalışma günleri ders programınıza göre seçilir. Bu dönem için bir kez kaydetmeniz yeterlidir.
            </Alert>
          )}
          {message && !needsCourses && <MessageBox m={message} />}
          {cal && (status === 'Submitted' || status === 'Resubmitted') && (
            <Alert kind="info">{sentText}</Alert>
          )}
          {cal && status === 'Draft' && canEdit && (
            <Alert kind="warn">Bu plan taslak; gönderilmediği için izin ve devam için geçerli değil. {fmtDate(cal.editDeadline)} tarihine kadar gönderin.</Alert>
          )}
          {cal && !canEdit && !status && !isArchive && <Alert kind="info">Bu ay için plan gönderilemez (plan, ayın {fmtDate(cal.editDeadline)} tarihine kadar gönderilebilir; bir önceki ayın başından itibaren açılır).</Alert>}
          {status === 'Rejected' && (
            <Alert kind="error">
              <strong>Fakülte sekreteri planınızı reddetti:</strong> {cal?.reviewNote ?? plan.data?.reviewNote}
              <br />{canEdit && cal ? `Planınızı düzenleyip ${fmtDate(cal.editDeadline)} tarihine kadar yeniden gönderin; göndermezseniz plan geçerli olmaz.` : 'Yeniden gönderme süresi doldu; plan geçerli değil.'}
            </Alert>
          )}
          {status === 'RevisionRequested' && (
            <Alert kind="warn">
              <strong>Fakülte sekreteri düzenleme istedi:</strong> {cal?.reviewNote ?? plan.data?.reviewNote}
              <br />Planınızı düzenleyip yeniden gönderin. Yeniden gönderene kadar mevcut planınız geçerlidir.
            </Alert>
          )}
          {(status === 'Submitted' || status === 'Resubmitted') && cal?.reviewNote && (
            <Alert kind="info"><strong>Fakülte sekreterinin notu:</strong> {cal.reviewNote}</Alert>
          )}

          {cal && canEdit && missing.length > 0 && (
            <Alert kind="warn">
              Her hafta en az {cal.minDaysPerWeek} gün seçmelisiniz. Henüz gün seçmediğiniz hafta{missing.length > 1 ? 'lar' : ''}: <strong>{weeksText(missing)}</strong>.
            </Alert>
          )}
          {cal && canEdit && hasExamWeek && (
            <Alert kind="info">"Sınav dönemi" etiketli günleri içeren haftalarda en az gün şartı aranmaz; isterseniz yine de gün seçebilirsiniz.</Alert>
          )}

          <div className={`cal ${needsCourses ? 'locked' : ''}`} style={{ marginTop: 12 }}>
            {headers.map((h) => (
              <div key={h} className="cal-head">{h}</div>
            ))}
            {Array.from({ length: offset }).map((_, i) => (
              <div key={`o${i}`} className="cal-cell empty-cell" />
            ))}
            {cal?.days.map((d) => {
              const chosen = picked.has(d.date);
              const selectable = canEdit && d.isSelectable;
              const tone = needsCourses ? { cls: '', label: '' } : dayTone(d, picked, cal.days);
              return (
                <div
                  key={d.date}
                  className={`cal-cell ${tone.cls} ${selectable ? 'clickable' : ''}`}
                  onClick={() => selectable && toggle(d.date)}
                  title={tone.label}
                  role={selectable ? 'button' : undefined}
                >
                  <span className="num">{Number(d.date.slice(8))}</span>
                  <span className="lbl">{tone.label}</span>
                  {d.lessonSession && <span className="lbl">Ders: {courseSessionLabels[d.lessonSession].toLowerCase()}</span>}
                  {d.isExamPeriod && d.isSelectable && <span className="lbl exam">Sınav dönemi</span>}
                  {chosen && <span className="lbl">{hoursLabel(cal?.dailyHours)} saat</span>}
                </div>
              );
            })}
          </div>

          <div className="legend" style={{ marginTop: 12 }}>
            <span><i className="dot" style={{ background: '#c9efd8' }} />Seçilen boş gün</span>
            <span><i className="dot" style={{ background: '#ffe9a8' }} />Seçilen yarım gün dersli gün</span>
            <span><i className="dot" style={{ background: '#ffd6d6' }} />Seçilmemiş boş gün (yarım gün yerine bunu seçin)</span>
            <span><i className="dot" style={{ background: '#fdf1f1' }} />Seçilemez (hafta sonu, tatil, tam gün ders)</span>
          </div>

          <label className="field" style={{ marginTop: 16 }}>
            <span>Not (isteğe bağlı)</span>
            <textarea rows={3} value={note} onChange={(e) => setNote(e.target.value)} disabled={!canEdit} maxLength={1000} />
          </label>
          {result && <div role="alert" style={{ marginBottom: 12 }} ref={(el) => el?.scrollIntoView({ block: 'nearest' })}><MessageBox m={result} /></div>}
          <div className="row">
            <button className="btn primary" disabled={busy || isArchive} onClick={() => save(true)}>
              {busy ? 'Kaydediliyor…' : returned ? 'Yeniden Gönder' : 'Planı Gönder'}
            </button>
            {!returned && (
              <button className="btn" disabled={busy || isArchive} onClick={() => save(false)}>
                Taslak olarak kaydet
              </button>
            )}
            <span className="muted">{picked.size} gün seçildi · {hoursLabel(picked.size * (cal?.dailyHours ?? 0))} saat</span>
          </div>
        </Card>
      </div>

      <div className="stack plan-side">
        <Card title="Plan durumu">
          {plan.data ? (
            <dl className="kv">
              <dt>Durum</dt><dd><Badge tone={planState(plan.data, true).tone}>{planState(plan.data, true).label}</Badge></dd>
              <dt>Planlanan gün</dt><dd>{plan.data.plannedDays}</dd>
              <dt>Planlanan saat</dt><dd>{plan.data.plannedHours}</dd>
              <dt>Son kayıt</dt><dd>{fmtDateTime(plan.data.lastSavedAt)}</dd>
              {plan.data.submittedAt && (<><dt>Gönderim</dt><dd>{fmtDateTime(plan.data.submittedAt)}</dd></>)}
              {plan.data.reviewedByName && (<><dt>Sekreter</dt><dd>{plan.data.reviewedByName}</dd></>)}
              {plan.data.reviewNote && (<><dt>Sekreter notu</dt><dd>{plan.data.reviewNote}</dd></>)}
            </dl>
          ) : (
            <p className="muted">Bu ay için henüz plan oluşturmadınız.</p>
          )}
        </Card>
        <div ref={courseCard} className="course-card">
          <CourseDays saved={!!cal?.courseDaysSaved} required={missingCourses} warning={needsCourses ? message : null}
            onSaved={() => { setMessage(null); setResult(null); calendar.reload(); }} />
        </div>
      </div>
    </div>
  );
}

interface Message { kind: 'error' | 'warn' | 'info'; text: string; items?: string[]; iban?: boolean }

function MessageBox({ m }: { m: Message }) {
  return (
    <Alert kind={m.kind}>
      {m.items && m.items.length > 0 ? <strong>{m.text}</strong> : m.text}
      {m.items && m.items.length > 0 && <ul className="error-list">{m.items.map((x) => <li key={x}>{x}</li>)}</ul>}
      {m.iban && <> <Link to="/profil">Profilime git</Link></>}
    </Alert>
  );
}

function failure(err: unknown, fallback: string, title?: string): Message {
  if (!(err instanceof ApiError)) return { kind: 'error', text: fallback };
  if (err.fieldErrors.Iban || err.fieldErrors.iban) return { kind: 'warn', text: "IBAN'ı giriniz. Gün seçimini kaydedebilmek için önce IBAN bilginizi kaydetmelisiniz.", iban: true };
  const details = Object.values(err.fieldErrors).flat();
  if (title) return { kind: 'error', text: title, items: details.length ? details : [err.message] };
  return { kind: 'error', text: errorText(err) };
}

function errorText(err: ApiError): string {
  const details = Object.values(err.fieldErrors).flat();
  return details.length ? details.join(' ') : err.message;
}

function CourseDays({ saved, required, warning, onSaved }: { saved: boolean; required: boolean; warning: Message | null; onSaved: () => void }) {
  const { isArchive } = useTerm();
  const days = useLoad(() => api.get<CourseDay[]>('/api/students/me/course-days'), []);
  const [selected, setSelected] = useState<Record<string, CourseSession>>({});
  const [message, setMessage] = useState<Message | null>(null);

  useEffect(() => {
    const next: Record<string, CourseSession> = {};
    days.data?.forEach((d) => { next[d.day] = d.session; });
    setSelected(next);
  }, [days.data]);

  async function save() {
    setMessage(null);
    if (Object.keys(selected).length === 0) {
      setMessage({ kind: 'warn', text: 'Dersinizin olduğu en az bir gün işaretleyin.' });
      return;
    }
    try {
      await api.put('/api/students/me/course-days', { days: Object.entries(selected).map(([day, session]) => ({ day, session })) });
      setMessage({ kind: 'info', text: 'Ders programınız kaydedildi.' });
      days.reload();
      onSaved();
    } catch (err) {
      setMessage(failure(err, 'Kaydedilemedi.'));
    }
  }

  function toggle(day: string) {
    setSelected((s) => {
      const copy = { ...s };
      if (day in copy) delete copy[day];
      else copy[day] = 'FullDay';
      return copy;
    });
  }

  return (
    <Card title="Ders programım" subtitle={saved ? 'Kaydedildi. Ders programınız değişirse buradan güncelleyebilirsiniz.' : 'Dersinizin olduğu günleri ve zamanını işaretleyip kaydedin. Bu dönem için bir kez kaydetmeniz yeterlidir.'}>
      {!message && warning && <MessageBox m={warning} />}
      <div className="course-days">
        {weekdays.slice(0, 5).map((w) => {
          const on = w.value in selected;
          return (
            <div key={w.value} className={`course-day ${on ? '' : 'off'}`}>
              <label>
                <input type="checkbox" checked={on} onChange={() => toggle(w.value)} />
                {w.label}
              </label>
              <select value={selected[w.value] ?? 'FullDay'} disabled={!on} onChange={(e) => setSelected((s) => ({ ...s, [w.value]: e.target.value as CourseSession }))}>
                {(Object.keys(courseSessionLabels) as CourseSession[]).map((k) => (
                  <option key={k} value={k}>{courseSessionLabels[k]}</option>
                ))}
              </select>
            </div>
          );
        })}
      </div>
      {message && <div style={{ marginTop: 12 }}><MessageBox m={message} /></div>}
      {!isArchive && (
        <div className="row" style={{ marginTop: 12 }}>
          <button className="btn primary" onClick={save}>{required ? 'Ders programımı kaydet' : 'Kaydet'}</button>
        </div>
      )}
    </Card>
  );
}
