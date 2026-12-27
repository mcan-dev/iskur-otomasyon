import { useState, type FormEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api, ApiError } from '../../api/client';
import type {
  Absence, AttendanceComparison, Department, Leave, LeaveBalance, StudentDetailStaff, StudentTask, User, WorkLifetime, WorkPlan, WorkUnit, LeaveAllowanceChange,
} from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Alert, Badge, Card, Empty, Field, Modal, MonthPicker, Stat } from '../../components/ui';
import { fmtDate, outcomeLabels, outcomeTone, taskStatusLabels, taskTone, todayIso, fmtDateTime } from '../../format';
import { useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';
import { AbsenceTable, LeaveTable, PlanItem } from './parts';

type Tab = 'general' | 'plans' | 'leaves' | 'absences' | 'attendance' | 'tasks';
const tabs: { id: Tab; label: string }[] = [
  { id: 'general', label: 'Genel' },
  { id: 'plans', label: 'Çalışma planı' },
  { id: 'leaves', label: 'İzinler' },
  { id: 'absences', label: 'Devamsızlık' },
  { id: 'attendance', label: 'Devam' },
  { id: 'tasks', label: 'Görevler' },
];

export default function StudentDetailPage() {
  const id = Number(useParams().id);
  const { user } = useAuth();
  const [tab, setTab] = useState<Tab>('general');
  const student = useLoad(() => api.get<StudentDetailStaff>(`/api/students/${id}`), [id]);
  const s = student.data;

  return (
    <div className="stack">
      <p><Link to="/ogrenciler">‹ Öğrenci listesi</Link></p>
      {student.error && <Alert>{student.error}</Alert>}
      {s && (
        <Card>
          <div className="row between">
            <div>
              <h2 style={{ fontSize: 20 }}>{s.fullName}</h2>
              <p className="muted">{s.studentNumber} · {s.departmentName} · {s.registrationYear} kaydı</p>
            </div>
            <Badge tone={s.isActive ? 'green' : 'gray'}>{s.isActive ? 'Aktif' : 'Pasif'}</Badge>
          </div>
        </Card>
      )}
      <div className="tabs">
        {tabs.map((t) => (
          <button key={t.id} className={`tab ${tab === t.id ? 'active' : ''}`} onClick={() => setTab(t.id)}>{t.label}</button>
        ))}
      </div>
      {s && tab === 'general' && <General student={s} role={user?.role} onChanged={student.reload} />}
      {tab === 'plans' && <Plans studentId={id} canReview={user?.role === 'FacultyAdmin'} />}
      {s && tab === 'leaves' && <Leaves studentId={id} canCancel={user?.role === 'FacultyAdmin'} canEditAllowance={user?.role === 'FacultyAdmin'} allowance={s.leaveDayAllowance ?? null} onAllowanceChanged={student.reload} />}
      {tab === 'absences' && <Absences studentId={id} canRevoke={user?.role === 'FacultyAdmin'} />}
      {tab === 'attendance' && <Attendance studentId={id} />}
      {tab === 'tasks' && <Tasks studentId={id} />}
    </div>
  );
}

// ─── Genel ─────────────────────────────────────────────────────────────────

function General({ student: s, role, onChanged }: { student: StudentDetailStaff; role?: string; onChanged: () => void }) {
  const [dialog, setDialog] = useState<'unit' | 'advisor' | 'end' | 'start' | 'edit' | null>(null);
  const lifetime = useLoad(() => api.get<WorkLifetime>(`/api/work-plans/students/${s.id}/lifetime`), [s.id]);
  const isFaculty = role === 'FacultyAdmin';
  const canAdvisor = isFaculty || role === 'DepartmentHead';
  const close = () => setDialog(null);

  return (
    <div className="two-col">
      <div className="stack">
        <Card title="Kişisel bilgiler">
          <dl className="kv">
            <dt>E-posta</dt><dd>{s.email}</dd>
            <dt>Telefon</dt><dd>{s.phoneNumber}</dd>
            <dt>T.C. kimlik no</dt><dd>{s.nationalId}</dd>
            <dt>IBAN</dt><dd>{s.iban}</dd>
          </dl>
          <p className="muted small" style={{ marginTop: 8 }}>
            {s.isPersonalDataMasked ? 'T.C. ve IBAN bilgisi yetkiniz gereği maskelidir.' : 'IBAN ekranda kısıtlı gösterilir; tam hâli yalnızca sekreterin indirdiği Excel dökümünde yer alır.'}
          </p>
        </Card>
        <Card title="Geçmiş">
          <h3 className="sub">Programa katılım</h3>
          <ul className="plain">
            {s.participations.map((x) => (
              <li key={x.id}>{fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}{x.endReason && <span className="muted"> ({x.endReason})</span>}</li>
            ))}
          </ul>
          <h3 className="sub">Çalışma birimi</h3>
          <ul className="plain">
            {s.unitHistory.length === 0 && <li className="muted">Kayıt yok</li>}
            {s.unitHistory.map((x) => <li key={x.id}>{x.workUnitName}: {fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}</li>)}
          </ul>
          <h3 className="sub">Sorumlu personel</h3>
          <ul className="plain">
            {s.advisorHistory.length === 0 && <li className="muted">Kayıt yok</li>}
            {s.advisorHistory.map((x) => <li key={x.id}>{x.advisorName}: {fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}</li>)}
          </ul>
        </Card>
      </div>
      <div className="stack">
      <Card title="Çalışma günü hakkı" subtitle={`Üniversite hayatı boyunca en fazla ${lifetime.data?.limit ?? 140} iş günü çalışılabilir.`}>
        {lifetime.error && <Alert>{lifetime.error}</Alert>}
        {lifetime.data && (
          <div className="stats">
            <Stat label="Çalışılan" value={`${lifetime.data.workedDays} gün`} />
            <Stat label="Kalan" value={`${lifetime.data.remainingDays} gün`} tone="green"
              hint={lifetime.data.upcomingPlannedDays > 0 ? `${lifetime.data.upcomingPlannedDays} gün planlarda bekliyor` : undefined} />
          </div>
        )}
      </Card>
      <Card title="Atamalar ve durum">
        <dl className="kv" style={{ gridTemplateColumns: '130px 1fr' }}>
          <dt>Birim</dt><dd>{s.currentUnit?.workUnitName ?? 'Atanmadı'}</dd>
          <dt>Sorumlu personel</dt><dd>{s.currentAdvisor?.advisorName ?? 'Atanmadı'}</dd>
        </dl>
        <div className="stack" style={{ marginTop: 14 }}>
          {isFaculty && s.isActive && <button className="btn" onClick={() => setDialog('unit')}>Birim ata / değiştir</button>}
          {canAdvisor && s.isActive && <button className="btn" onClick={() => setDialog('advisor')}>Sorumlu personel ata / değiştir</button>}
          {isFaculty && s.isActive && <button className="btn danger" onClick={() => setDialog('end')}>Programdan çıkar</button>}
          {isFaculty && !s.isActive && <button className="btn primary" onClick={() => setDialog('start')}>Programa yeniden dahil et</button>}
          {isFaculty && <button className="btn" onClick={() => setDialog('edit')}>Öğrenci bilgilerini düzenle</button>}
        </div>
      </Card>
      </div>
      {dialog === 'edit' && <CorrectRecord student={s} onClose={close} onDone={onChanged} />}
      {dialog === 'unit' && <AssignUnit student={s} onClose={close} onDone={onChanged} />}
      {dialog === 'advisor' && <AssignAdvisor student={s} onClose={close} onDone={onChanged} />}
      {dialog === 'end' && <EndParticipation student={s} onClose={close} onDone={onChanged} />}
      {dialog === 'start' && <StartParticipation student={s} onClose={close} onDone={onChanged} />}
    </div>
  );
}

interface DialogProps { student: StudentDetailStaff; onClose: () => void; onDone: () => void }

function useSubmit(action: () => Promise<unknown>, { onClose, onDone }: Pick<DialogProps, 'onClose' | 'onDone'>) {
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  async function submit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError('');
    try {
      await action();
      onDone();
      onClose();
    } catch (err) {
      setError(err instanceof ApiError ? Object.values(err.fieldErrors).flat().join(' ') || err.message : 'İşlem yapılamadı.');
      setBusy(false);
    }
  }
  return { error, busy, submit };
}

function AssignUnit({ student, onClose, onDone }: DialogProps) {
  const units = useLoad(() => api.get<WorkUnit[]>('/api/work-units'), []);
  const [unitId, setUnitId] = useState('');
  const { error, busy, submit } = useSubmit(() => api.put(`/api/students/${student.id}/unit`, { workUnitId: Number(unitId) }), { onClose, onDone });
  return (
    <Modal title="Çalışma birimi ata" onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <Field label="Birim">
          <select value={unitId} onChange={(e) => setUnitId(e.target.value)} required>
            <option value="">Seçin</option>
            {units.data?.map((u) => <option key={u.id} value={u.id}>{u.name}</option>)}
          </select>
        </Field>
        <p className="muted small">Önceki birim geçmişe taşınır.</p>
        <button className="btn primary wide" disabled={busy || !unitId}>Ata</button>
      </form>
    </Modal>
  );
}

function AssignAdvisor({ student, onClose, onDone }: DialogProps) {
  const advisors = useLoad(() => api.get<User[]>(`/api/users?role=Advisor&isActive=true&departmentId=${student.departmentId}`), []);
  const [registry, setRegistry] = useState('');
  const { error, busy, submit } = useSubmit(
    () => api.put(`/api/students/${student.id}/advisor`, { advisorRegistryNumber: registry.trim() }),
    { onClose, onDone },
  );
  return (
    <Modal title="Sorumlu personel ata" onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <Field label="Sorumlu personelin sicil numarası">
          <input value={registry} onChange={(e) => setRegistry(e.target.value)} list="advisor-registry" required inputMode="numeric" />
          <datalist id="advisor-registry">
            {advisors.data?.map((a) => <option key={a.id} value={a.registryNumber ?? ''}>{a.fullName}</option>)}
          </datalist>
        </Field>
        <ul className="plain small muted">
          {advisors.data?.map((a) => (
            <li key={a.id}>
              <button type="button" className="link" onClick={() => setRegistry(a.registryNumber ?? '')}>{a.registryNumber}</button> · {a.fullName}
            </li>
          ))}
        </ul>
        <p className="muted small">Öğrencinin bölümündeki sorumlu personel atanabilir. Önceki sorumlu geçmişe taşınır.</p>
        <button className="btn primary wide" disabled={busy || !registry.trim()}>Ata</button>
      </form>
    </Modal>
  );
}

/** Yalnızca öğrencinin değiştiremediği kayıt bilgileri. Telefon ve IBAN'ı öğrenci kendi profilinden günceller. */
function CorrectRecord({ student, onClose, onDone }: DialogProps) {
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const [form, setForm] = useState({
    fullName: student.fullName,
    studentNumber: student.studentNumber,
    nationalId: student.nationalId,
    departmentId: String(student.departmentId),
    isEveningEducation: String(student.isEveningEducation ?? false),
    registrationYear: String(student.registrationYear),
    newPassword: '',
  });
  const set = (k: keyof typeof form) => (e: { target: { value: string } }) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const { error, busy, submit } = useSubmit(
    () => api.put(`/api/students/${student.id}`, {
      fullName: form.fullName,
      studentNumber: form.studentNumber,
      nationalId: form.nationalId.trim() || null,
      departmentId: Number(form.departmentId),
      isEveningEducation: form.isEveningEducation === 'true',
      registrationYear: Number(form.registrationYear),
      newPassword: form.newPassword || null,
    }),
    { onClose, onDone },
  );
  return (
    <Modal title="Öğrenci bilgilerini düzenle" onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <p className="muted small" style={{ marginBottom: 12 }}>Öğrencinin kendisinin değiştiremediği bilgiler buradan düzeltilir (listede yanlış yazılmış ad, numara ya da bölüm gibi). Telefon ve IBAN'ı öğrenci kendi profilinden günceller.</p>
        <Field label="Ad soyad"><input value={form.fullName} onChange={set('fullName')} required /></Field>
        <Field label="Öğrenci numarası"><input value={form.studentNumber} onChange={set('studentNumber')} maxLength={9} required /></Field>
        <Field label="T.C. kimlik no" hint={student.nationalId ? undefined : 'Boş bırakılırsa öğrenci ilk girişte kendisi yazar.'}><input value={form.nationalId} onChange={set('nationalId')} maxLength={11} inputMode="numeric" required={!!student.nationalId} /></Field>
        <Field label="Bölüm" hint="Bölüm değişirse mevcut sorumlu personel ataması kapanır.">
          <select value={form.departmentId} onChange={set('departmentId')}>
            {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        </Field>
        <div className="grid-2">
          <Field label="Öğrenim"><select value={form.isEveningEducation} onChange={set('isEveningEducation')}><option value="false">Örgün</option><option value="true">II. Öğretim</option></select></Field>
          <Field label="Kayıt yılı"><input type="number" value={form.registrationYear} onChange={set('registrationYear')} required /></Field>
        </div>
        <Field label="Yeni giriş şifresi" hint="Yalnızca öğrenci giriş yapamıyorsa doldurun."><input type="password" value={form.newPassword} onChange={set('newPassword')} autoComplete="new-password" /></Field>
        <button className="btn primary wide" disabled={busy}>Kaydet</button>
      </form>
    </Modal>
  );
}

function EndParticipation({ student, onClose, onDone }: DialogProps) {
  const [date, setDate] = useState(todayIso());
  const [reason, setReason] = useState('');
  const { error, busy, submit } = useSubmit(() => api.post(`/api/students/${student.id}/end-participation`, { endDate: date, reason: reason.trim() }), { onClose, onDone });
  return (
    <Modal title="Programdan çıkar" onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <p className="muted small">Kayıt silinmez; öğrenci pasif olur ve geçmişi korunur. Resmî ilişik kesme kararı için “İlişik Kesme” ekranını kullanın.</p>
        <Field label="Bitiş tarihi"><input type="date" value={date} onChange={(e) => setDate(e.target.value)} required /></Field>
        <Field label="Gerekçe"><textarea rows={3} value={reason} onChange={(e) => setReason(e.target.value)} required minLength={3} maxLength={1000} /></Field>
        <button className="btn primary wide" disabled={busy}>Programdan çıkar</button>
      </form>
    </Modal>
  );
}

function StartParticipation({ student, onClose, onDone }: DialogProps) {
  const [date, setDate] = useState(todayIso());
  const { error, busy, submit } = useSubmit(() => api.post(`/api/students/${student.id}/start-participation`, { startDate: date }), { onClose, onDone });
  return (
    <Modal title="Programa yeniden dahil et" onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <p className="muted small">Yeni bir katılım dönemi açılır; önceki dönemler geçmişte kalır.</p>
        <Field label="Başlangıç tarihi"><input type="date" value={date} onChange={(e) => setDate(e.target.value)} required /></Field>
        <button className="btn primary wide" disabled={busy}>Dahil et</button>
      </form>
    </Modal>
  );
}

// ─── Sekmeler ──────────────────────────────────────────────────────────────

function Plans({ studentId, canReview }: { studentId: number; canReview: boolean }) {
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const plans = useLoad(() => api.get<WorkPlan[]>(`/api/work-plans?year=${year}&month=${month}&studentId=${studentId}`), [studentId, year, month]);
  return (
    <Card title="Aylık çalışma planı">
      <div style={{ marginBottom: 12 }}><MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} /></div>
      {plans.error && <Alert>{plans.error}</Alert>}
      {plans.data?.length === 0 && <Empty>Bu ay için plan yok.</Empty>}
      <div className="stack">{plans.data?.map((p) => <PlanItem key={p.id} plan={p} canReview={canReview} showStudent={false} onChanged={plans.reload} />)}</div>
    </Card>
  );
}

function AllowanceCard({ studentId, allowance, policyLimit, onChanged }: { studentId: number; allowance: number | null; policyLimit: number | null; onChanged: () => void }) {
  const [value, setValue] = useState(allowance === null ? '' : String(allowance));
  const [reason, setReason] = useState('');
  const [message, setMessage] = useState<{ kind: 'error' | 'info'; text: string } | null>(null);
  const history = useLoad(() => api.get<LeaveAllowanceChange[]>(`/api/students/${studentId}/leave-allowance/history`), [studentId]);

  async function save(days: number | null) {
    setMessage(null);
    if (!reason.trim()) {
      setMessage({ kind: 'error', text: 'Değişikliğin gerekçesini yazın.' });
      return;
    }
    try {
      await api.put(`/api/students/${studentId}/leave-allowance`, { days, reason: reason.trim() });
      setValue(days === null ? '' : String(days));
      setReason('');
      setMessage({ kind: 'info', text: days === null ? 'Genel izin hakkına dönüldü.' : 'Öğrencinin izin hakkı güncellendi.' });
      history.reload();
      onChanged();
    } catch (err) {
      setMessage({ kind: 'error', text: err instanceof ApiError ? err.message : 'Kaydedilemedi.' });
    }
  }

  return (
    <Card title="İzin hakkını düzenle" subtitle={allowance === null ? `Bu öğrenci genel izin hakkını kullanıyor (${policyLimit ?? ''} gün).` : `Bu öğrenciye özel ${allowance} gün tanımlı.`}>
      {message && <Alert kind={message.kind}>{message.text}</Alert>}
      <Field label="Gerekçe" hint="Önceki değer, yeni değer ve gerekçe saklanır; öğrenci bilgilendirilir.">
        <input value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} placeholder="Örn. programa geç başladı" />
      </Field>
      <div className="row">
        <input type="number" min={0} max={365} value={value} onChange={(e) => setValue(e.target.value)} placeholder="Gün" style={{ width: 110 }} />
        <button className="btn primary" disabled={value === ''} onClick={() => save(Number(value))}>Kaydet</button>
        {allowance !== null && <button className="btn" onClick={() => save(null)}>Genel hakka dön</button>}
      </div>
      {(history.data?.length ?? 0) > 0 && (
        <ol className="timeline" style={{ marginTop: 14 }}>
          {history.data!.map((h, i) => (
            <li key={i}>
              <strong>{h.oldDays ?? 'Genel hak'} → {h.newDays ?? 'Genel hak'}</strong>
              <span className="muted small"> · {fmtDateTime(h.at)}{h.byName ? ` · ${h.byName}` : ''}</span>
              <div className="small">{h.reason}</div>
            </li>
          ))}
        </ol>
      )}
    </Card>
  );
}

function Leaves({ studentId, canCancel, canEditAllowance = false, allowance, onAllowanceChanged }: { studentId: number; canCancel: boolean; canEditAllowance?: boolean; allowance: number | null; onAllowanceChanged: () => void }) {
  // İzin hakkı dönem boyunca sayılır; liste seçili dönemle sınırlıdır.
  const leaves = useLoad(() => api.get<Leave[]>(`/api/leaves?studentId=${studentId}`), [studentId]);
  const balance = useLoad(() => api.get<LeaveBalance>(`/api/leaves/students/${studentId}/balance`), [studentId]);
  const b = balance.data;
  return (
    <div className="stack">
      {b && (
        <div className="stats">
          <Stat label="İzin hakkı" value={`${b.limit} gün`} />
          <Stat label="Kullanılan" value={`${b.used} gün`} tone="amber" />
          <Stat label="Kalan" value={`${Math.max(0, b.remaining)} gün`} tone={b.remaining <= 0 ? 'red' : 'green'} />
        </div>
      )}
      {b?.warnings.map((w) => <Alert key={w.code} kind="warn">{w.message}</Alert>)}
      {canEditAllowance && b && <AllowanceCard studentId={studentId} allowance={allowance} policyLimit={allowance === null ? b.limit : null} onChanged={() => { onAllowanceChanged(); balance.reload(); }} />}
      <Card title="İzinler" subtitle="Öğrenci izinleri onay beklemez; sekreter gerekirse iptal eder.">
        {leaves.error && <Alert>{leaves.error}</Alert>}
        {leaves.data && <LeaveTable leaves={leaves.data} canCancel={canCancel} showStudent={false} onChanged={() => { leaves.reload(); balance.reload(); }} />}
      </Card>
    </div>
  );
}

function Absences({ studentId, canRevoke }: { studentId: number; canRevoke: boolean }) {
  const absences = useLoad(() => api.get<Absence[]>(`/api/absences?studentId=${studentId}`), [studentId]);
  return (
    <Card title="Devamsızlık kayıtları">
      {absences.error && <Alert>{absences.error}</Alert>}
      {absences.data && <AbsenceTable absences={absences.data} canRevoke={canRevoke} showStudent={false} onChanged={absences.reload} />}
    </Card>
  );
}

function Attendance({ studentId }: { studentId: number }) {
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const cmp = useLoad(() => api.get<AttendanceComparison>(`/api/attendance/students/${studentId}/comparison?year=${year}&month=${month}`), [studentId, year, month]);
  const c = cmp.data;
  return (
    <Card title="Planlanan ve gerçekleşen devam">
      <div style={{ marginBottom: 12 }}><MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} /></div>
      {cmp.error && <Alert>{cmp.error}</Alert>}
      {c && !c.hasApprovedPlan && <Alert kind="info">Bu ay için gönderilmiş plan yok.</Alert>}
      {c && c.hasApprovedPlan && (
        <>
          <div className="stats">
            <Stat label="Planlanan gün" value={c.plannedDays} />
            <Stat label="Gelinen gün" value={c.attendedDays} tone="green" />
            <Stat label="İzinli" value={c.leaveDays} tone="blue" />
            <Stat label="Devamsızlık" value={c.recordedAbsenceDays} tone="red" />
            <Stat label="Kayıt yok" value={c.missingDays} tone="amber" />
          </div>
          <table className="table" style={{ marginTop: 14 }}>
            <thead><tr><th>Tarih</th><th>Durum</th></tr></thead>
            <tbody>
              {c.days.map((d) => (
                <tr key={d.date}><td>{fmtDate(d.date)}</td><td><Badge tone={outcomeTone[d.outcome]}>{outcomeLabels[d.outcome]}</Badge></td></tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </Card>
  );
}

function Tasks({ studentId }: { studentId: number }) {
  const tasks = useLoad(() => api.get<StudentTask[]>(`/api/tasks?studentId=${studentId}`), [studentId]);
  return (
    <Card title="Görevler ve değerlendirmeler">
      {tasks.error && <Alert>{tasks.error}</Alert>}
      {tasks.data?.length === 0 && <Empty>Görev yok.</Empty>}
      <div className="stack">
        {tasks.data?.map((t) => (
          <div key={t.id} className="list-item">
            <div className="row between">
              <strong>{t.title}</strong>
              <div className="row">{t.isOverdue && <Badge tone="red">Süresi geçti</Badge>}<Badge tone={taskTone[t.status]}>{taskStatusLabels[t.status]}</Badge></div>
            </div>
            <p className="muted small">{t.assignedByName} · Son tarih {fmtDate(t.dueDate)} · {t.evaluationCount} not</p>
          </div>
        ))}
      </div>
    </Card>
  );
}
