import { useEffect, useState, type FormEvent } from 'react';
import { useSearchParams } from 'react-router-dom';
import { api, ApiError } from '../../api/client';
import type { Department, DepartmentManagement, ExamPeriod, Holiday, LeavePolicy, ProgramTerm, Role, User, WorkUnit } from '../../api/types';
import { useTerm } from '../../auth/TermContext';
import { Alert, Badge, Card, Empty, Field, Modal, PhoneInput } from '../../components/ui';
import { academicYearOf, fmtDate } from '../../format';
import { roleLabels } from '../../layout/menu';
import { useLoad } from '../../useLoad';

type Tab = 'terms' | 'management' | 'departments' | 'units' | 'staff' | 'holidays' | 'exams' | 'policy';

const tabs: { id: Tab; label: string }[] = [
  { id: 'terms', label: 'Program dönemleri' },
  { id: 'management', label: 'Bölüm yönetimi' },
  { id: 'departments', label: 'Bölümler' },
  { id: 'units', label: 'Çalışma birimleri' },
  { id: 'staff', label: 'Personel hesapları' },
  { id: 'holidays', label: 'Resmî tatiller' },
  { id: 'exams', label: 'Sınav dönemleri' },
  { id: 'policy', label: 'İzin ve devamsızlık sınırları' },
];

const msg = (err: unknown, fallback: string) => (err instanceof ApiError ? err.message : fallback);

export default function DefinitionsPage() {
  const [params, setParams] = useSearchParams();
  const tab = tabs.find((t) => t.id === params.get('sekme'))?.id ?? 'terms';
  const setTab = (id: Tab) => setParams({ sekme: id }, { replace: true });
  return (
    <>
      <div className="tabs">
        {tabs.map((t) => (
          <button key={t.id} className={`tab ${tab === t.id ? 'active' : ''}`} onClick={() => setTab(t.id)}>{t.label}</button>
        ))}
      </div>
      {tab === 'terms' && <Terms />}
      {tab === 'management' && <Management />}
      {tab === 'departments' && <Departments />}
      {tab === 'units' && <Units />}
      {tab === 'staff' && <Staff />}
      {tab === 'holidays' && <Holidays />}
      {tab === 'exams' && <Exams />}
      {tab === 'policy' && <Policy />}
    </>
  );
}

/* ── Program dönemleri ────────────────────────────────────── */

function Terms() {
  const term = useTerm();
  const list = useLoad(() => api.get<ProgramTerm[]>('/api/terms'), []);
  const active = list.data?.find((t) => t.isActive) ?? null;
  // Dönemler akademik yıldır: etkin dönem 2026-2027 ise yeni dönem varsayılan olarak 2027-2028 gelir.
  const nextYear = active ? active.year + 1 : academicYearOf(new Date());
  const defaults = (y: number) => ({ year: String(y), name: '', startDate: `${y}-09-01`, endDate: `${y + 1}-06-30`, dailyWage: String(active?.dailyWage ?? 1375) });
  const [v, setV] = useState(() => defaults(nextYear));
  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => { setV(defaults(nextYear)); }, [nextYear, active?.dailyWage]);
  const label = (y: number | string) => (y ? `${y}-${Number(y) + 1}` : '');
  const [confirming, setConfirming] = useState(false);
  const [edit, setEdit] = useState<{ name: string; startDate: string; endDate: string; dailyWage: string } | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function start() {
    setError('');
    setBusy(true);
    try {
      await api.post('/api/terms', { year: Number(v.year), name: v.name.trim() || null, startDate: v.startDate, endDate: v.endDate, dailyWage: Number(v.dailyWage) });
      setConfirming(false);
      setV(defaults(Number(v.year) + 1));
      list.reload();
      await term.reload();
    } catch (err) {
      setError(msg(err, 'Dönem başlatılamadı.'));
      setConfirming(false);
    } finally {
      setBusy(false);
    }
  }

  async function saveActive(e: FormEvent) {
    e.preventDefault();
    if (!edit) return;
    setError('');
    try {
      await api.put('/api/terms/active', { name: edit.name.trim() || null, startDate: edit.startDate, endDate: edit.endDate, dailyWage: Number(edit.dailyWage) });
      setEdit(null);
      list.reload();
      await term.reload();
    } catch (err) {
      setError(msg(err, 'Kaydedilemedi.'));
    }
  }

  return (
    <div className="two-col">
      <Card title="Program dönemleri" subtitle="Her akademik yıl için yeni dönem başlatılır (ör. 2026-2027). Personel, bölüm, birim, tatil ve ayarlar aynen kalır; öğrenciler ve tüm işlemler yeni dönemde sıfırdan başlar. Geçmiş dönemler silinmez, üst çubuktan seçilerek aynen görüntülenir ancak değiştirilemez.">
        {(error || list.error) && <Alert>{error || list.error}</Alert>}
        {list.data?.length === 0 && <Empty>Henüz dönem yok.</Empty>}
        {list.data && list.data.length > 0 && (
          <div className="scroll-x">
            <table className="table">
              <thead><tr><th>Dönem</th><th>Ad</th><th>Tarihler</th><th>Günlük ücret</th><th>Durum</th><th /></tr></thead>
              <tbody>
                {list.data.map((t) => (
                  <tr key={t.id}>
                    <td><strong>{t.label}</strong></td>
                    <td>{t.name}</td>
                    <td>{fmtDate(t.startDate)} – {fmtDate(t.endDate)}</td>
                    <td>{t.dailyWage.toLocaleString('tr-TR')} TL</td>
                    <td><Badge tone={t.isActive ? 'green' : 'gray'}>{t.isActive ? 'Etkin' : 'Arşiv (salt okunur)'}</Badge></td>
                    <td className="right-cell">
                      {t.isActive ? (
                        !term.isArchive && <button className="btn small" onClick={() => setEdit({ name: t.name, startDate: t.startDate, endDate: t.endDate, dailyWage: String(t.dailyWage) })}>Düzenle</button>
                      ) : (
                        <button className="btn small" onClick={() => term.select(t.id)}>Görüntüle</button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      <Card title="Yeni dönem aç" subtitle={active ? `Başlatıldığında ${active.label} dönemi arşive alınır ve açık program katılımları kapatılır.` : 'İlk program dönemini başlatın.'}>
        {term.isArchive ? (
          <Alert kind="info">Yeni dönemi başlatmak için üst çubuktan etkin dönemi seçin.</Alert>
        ) : (
          <form onSubmit={(e) => { e.preventDefault(); setConfirming(true); }}>
            <Field label="Dönem" hint="Akademik yılın başladığı yıl; dönem bu yılda başlar, en geç bir sonraki yıl biter.">
              <select value={v.year} onChange={(e) => setV(defaults(Number(e.target.value)))}>
                {[0, 1, 2].map((i) => nextYear + i).map((y) => <option key={y} value={y}>{label(y)} dönemi</option>)}
              </select>
            </Field>
            <Field label="Ad (isteğe bağlı)" hint={`Boş bırakılırsa "${label(v.year || nextYear)} Dönemi".`}><input value={v.name} onChange={(e) => setV({ ...v, name: e.target.value })} maxLength={150} /></Field>
            <Field label="Başlangıç"><input type="date" value={v.startDate} onChange={(e) => setV({ ...v, startDate: e.target.value })} required /></Field>
            <Field label="Bitiş" hint="Bitiş tarihinin bulunduğu ay son ay sayılır; son ayda izin hakkının tamamı kullanılamaz."><input type="date" value={v.endDate} onChange={(e) => setV({ ...v, endDate: e.target.value })} required /></Field>
            <Field label="Günlük ücret (TL)" hint="Ödeme özetinde çalışılan gün sayısıyla çarpılır."><input type="number" min={1} step="0.01" value={v.dailyWage} onChange={(e) => setV({ ...v, dailyWage: e.target.value })} required /></Field>
            <button className="btn primary wide">Yeni dönemi aç</button>
          </form>
        )}
      </Card>
      {confirming && (
        <Modal title={`${label(v.year)} dönemi başlatılsın mı?`} onClose={() => setConfirming(false)}>
          <p>
            {active ? <><strong>{active.label}</strong> dönemi arşive alınacak ve bundan sonra yalnızca görüntülenebilecek. </> : null}
            Yeni dönemde öğrenci listesi boş başlar; personel, bölümler ve birimler aynen kalır.
          </p>
          <div className="row">
            <button className="btn primary" onClick={start} disabled={busy}>{busy ? 'Başlatılıyor…' : 'Evet, başlat'}</button>
            <button className="btn" onClick={() => setConfirming(false)}>Vazgeç</button>
          </div>
        </Modal>
      )}
      {edit && (
        <Modal title="Etkin dönemi düzenle" onClose={() => setEdit(null)}>
          <form onSubmit={saveActive}>
            <Field label="Ad"><input value={edit.name} onChange={(e) => setEdit({ ...edit, name: e.target.value })} maxLength={150} /></Field>
            <Field label="Başlangıç"><input type="date" value={edit.startDate} onChange={(e) => setEdit({ ...edit, startDate: e.target.value })} required /></Field>
            <Field label="Bitiş"><input type="date" value={edit.endDate} onChange={(e) => setEdit({ ...edit, endDate: e.target.value })} required /></Field>
            <Field label="Günlük ücret (TL)" hint="Ödeme özetinde çalışılan gün sayısıyla çarpılır."><input type="number" min={1} step="0.01" value={edit.dailyWage} onChange={(e) => setEdit({ ...edit, dailyWage: e.target.value })} required /></Field>
            <button className="btn primary wide">Kaydet</button>
          </form>
        </Modal>
      )}
    </div>
  );
}

/* ── Bölüm yönetimi ───────────────────────────────────────── */

function Management() {
  const list = useLoad(() => api.get<DepartmentManagement[]>('/api/department-management'), []);
  const [editing, setEditing] = useState<DepartmentManagement | null>(null);
  return (
    <Card title="Bölüm yönetimi" subtitle="Bölüm başkanını ve başkan yardımcılarını belirleyin. Bu kişiler tek hesapla girer ve sağ üstteki menüden öğretim elemanı rolüne geçebilir. Görevi biten kişi öğretim elemanı olarak kalır.">
      {list.error && <Alert>{list.error}</Alert>}
      {list.loading && <p className="muted">Yükleniyor…</p>}
      {list.data && (
        <div className="scroll-x">
          <table className="table">
            <thead><tr><th>Bölüm</th><th>Bölüm başkanı</th><th>Başkan yardımcıları</th><th /></tr></thead>
            <tbody>
              {list.data.map((d) => (
                <tr key={d.departmentId}>
                  <td><strong>{d.departmentName}</strong></td>
                  <td>{d.head?.fullName ?? <span className="muted">Belirlenmedi</span>}</td>
                  <td>{d.deputies.length ? d.deputies.map((u) => <div key={u.id}>{u.fullName}</div>) : <span className="muted">Belirlenmedi</span>}</td>
                  <td className="right-cell"><button className="btn small" onClick={() => setEditing(d)}>Belirle</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && <ManagementForm item={editing} onClose={() => setEditing(null)} onDone={() => { setEditing(null); list.reload(); }} />}
    </Card>
  );
}

function ManagementForm({ item, onClose, onDone }: { item: DepartmentManagement; onClose: () => void; onDone: () => void }) {
  const [head, setHead] = useState(item.head ? String(item.head.id) : '');
  const [deputies, setDeputies] = useState<number[]>(item.deputies.map((d) => d.id));
  const [error, setError] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    try {
      await api.put(`/api/department-management/${item.departmentId}`, { headUserId: Number(head), deputyUserIds: deputies });
      onDone();
    } catch (err) {
      setError(err instanceof ApiError ? Object.values(err.fieldErrors).flat().join(' ') || err.message : 'Kaydedilemedi.');
    }
  }

  return (
    <Modal title={item.departmentName} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <Field label="Bölüm başkanı">
          <select value={head} onChange={(e) => { setHead(e.target.value); setDeputies((x) => x.filter((id) => id !== Number(e.target.value))); }} required>
            <option value="">Seçin</option>
            {item.members.map((u) => <option key={u.id} value={u.id}>{u.fullName}</option>)}
          </select>
        </Field>
        <div className="field">
          <span>Başkan yardımcıları (en fazla 3)</span>
          <div className="check-list">
            {item.members.filter((u) => String(u.id) !== head).sort((a, b) => Number(b.role === 'DeputyHead') - Number(a.role === 'DeputyHead')).map((u) => (
              <label key={u.id}>
                <input type="checkbox" checked={deputies.includes(u.id)} disabled={!deputies.includes(u.id) && deputies.length >= 3}
                  onChange={(e) => setDeputies((x) => (e.target.checked ? [...x, u.id] : x.filter((id) => id !== u.id)))} />
                {u.fullName}
              </label>
            ))}
          </div>
        </div>
        <button className="btn primary wide" style={{ marginTop: 12 }}>Kaydet</button>
      </form>
    </Modal>
  );
}

/* ── Bölümler ─────────────────────────────────────────────── */

function Departments() {
  const list = useLoad(() => api.get<Department[]>('/api/departments?includeInactive=true'), []);
  const [editing, setEditing] = useState<Partial<Department> | null>(null);

  return (
    <Card title="Bölümler" subtitle="Bölümler silinmez; kullanılmayanlar pasif yapılır.">
      <div className="row" style={{ marginBottom: 12 }}>
        <button className="btn primary" onClick={() => setEditing({ isActive: true })}>Yeni bölüm</button>
      </div>
      {list.error && <Alert>{list.error}</Alert>}
      {list.data && (
        <table className="table">
          <thead><tr><th>Kod</th><th>Ad</th><th>Durum</th><th /></tr></thead>
          <tbody>
            {list.data.map((d) => (
              <tr key={d.id}>
                <td>{d.code}</td><td>{d.name}</td>
                <td><Badge tone={d.isActive ? 'green' : 'gray'}>{d.isActive ? 'Aktif' : 'Pasif'}</Badge></td>
                <td className="right-cell"><button className="btn small" onClick={() => setEditing(d)}>Düzenle</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {editing && (
        <NameForm
          title={editing.id ? 'Bölümü düzenle' : 'Yeni bölüm'}
          initial={{ name: editing.name ?? '', code: editing.code ?? '', isActive: editing.isActive ?? true }}
          withCode
          onClose={() => setEditing(null)}
          onSave={async (v) => {
            const body = { name: v.name, code: v.code, isActive: v.isActive };
            if (editing.id) await api.put(`/api/departments/${editing.id}`, body);
            else await api.post('/api/departments', body);
            setEditing(null);
            list.reload();
          }}
        />
      )}
    </Card>
  );
}

/* ── Çalışma birimleri ────────────────────────────────────── */

function Units() {
  const list = useLoad(() => api.get<WorkUnit[]>('/api/work-units?includeInactive=true'), []);
  const [editing, setEditing] = useState<Partial<WorkUnit> | null>(null);

  return (
    <Card title="Çalışma birimleri" subtitle="Öğrencilerin görevlendirildiği birimler (kütüphane, laboratuvar, dekanlık vb.).">
      <div className="row" style={{ marginBottom: 12 }}>
        <button className="btn primary" onClick={() => setEditing({ isActive: true })}>Yeni birim</button>
      </div>
      {list.error && <Alert>{list.error}</Alert>}
      {list.data && (
        <table className="table">
          <thead><tr><th>Ad</th><th>Açıklama</th><th>Durum</th><th /></tr></thead>
          <tbody>
            {list.data.map((u) => (
              <tr key={u.id}>
                <td>{u.name}</td><td>{u.description ?? ''}</td>
                <td><Badge tone={u.isActive ? 'green' : 'gray'}>{u.isActive ? 'Aktif' : 'Pasif'}</Badge></td>
                <td className="right-cell"><button className="btn small" onClick={() => setEditing(u)}>Düzenle</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
      {editing && (
        <NameForm
          title={editing.id ? 'Birimi düzenle' : 'Yeni birim'}
          initial={{ name: editing.name ?? '', description: editing.description ?? '', isActive: editing.isActive ?? true }}
          withDescription
          onClose={() => setEditing(null)}
          onSave={async (v) => {
            const body = { name: v.name, description: v.description?.trim() || null, isActive: v.isActive };
            if (editing.id) await api.put(`/api/work-units/${editing.id}`, body);
            else await api.post('/api/work-units', body);
            setEditing(null);
            list.reload();
          }}
        />
      )}
    </Card>
  );
}

interface NameValues { name: string; code?: string; description?: string; isActive: boolean }

function NameForm({ title, initial, withCode, withDescription, onClose, onSave }: {
  title: string; initial: NameValues; withCode?: boolean; withDescription?: boolean;
  onClose: () => void; onSave: (v: NameValues) => Promise<void>;
}) {
  const [v, setV] = useState(initial);
  const [error, setError] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    try {
      await onSave(v);
    } catch (err) {
      setError(msg(err, 'Kayıt yapılamadı.'));
    }
  }

  return (
    <Modal title={title} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        {withCode && <Field label="Kod"><input value={v.code ?? ''} onChange={(e) => setV({ ...v, code: e.target.value })} maxLength={20} required /></Field>}
        <Field label="Ad"><input value={v.name} onChange={(e) => setV({ ...v, name: e.target.value })} maxLength={150} required /></Field>
        {withDescription && <Field label="Açıklama (isteğe bağlı)"><textarea rows={3} value={v.description ?? ''} onChange={(e) => setV({ ...v, description: e.target.value })} maxLength={500} /></Field>}
        <label className="row"><input type="checkbox" checked={v.isActive} onChange={(e) => setV({ ...v, isActive: e.target.checked })} /> Aktif</label>
        <button className="btn primary wide" style={{ marginTop: 12 }}>Kaydet</button>
      </form>
    </Modal>
  );
}

/* ── Personel hesapları ───────────────────────────────────── */

const staffRoles: Exclude<Role, 'Student'>[] = ['FacultyAdmin', 'DepartmentHead', 'DeputyHead', 'Advisor'];

function Staff() {
  const [role, setRole] = useState('');
  const users = useLoad(() => api.get<User[]>(`/api/users${role ? `?role=${role}` : ''}`), [role]);
  const [editing, setEditing] = useState<User | 'new' | null>(null);
  const [error, setError] = useState('');

  async function toggle(u: User) {
    setError('');
    try {
      await api.put(`/api/users/${u.id}/active`, { isActive: !u.isActive });
      users.reload();
    } catch (err) {
      setError(msg(err, 'Durum değiştirilemedi.'));
    }
  }

  return (
    <Card title="Personel hesapları" subtitle="Personel kurumsal e-postası ve şifresiyle giriş yapar. Sistemde kayıt olma yoktur; hesapları fakülte sekreteri açar. Hesaplar silinmez, pasif yapılır.">
      <div className="row" style={{ marginBottom: 12 }}>
        <button className="btn primary" onClick={() => setEditing('new')}>Yeni personel</button>
        <select value={role} onChange={(e) => setRole(e.target.value)}>
          <option value="">Tüm roller</option>
          {staffRoles.map((r) => <option key={r} value={r}>{roleLabels[r]}</option>)}
        </select>
      </div>
      {(error || users.error) && <Alert>{error || users.error}</Alert>}
      {users.data && (
        <div className="scroll-x">
          <table className="table">
            <thead><tr><th>Sicil no</th><th>Ad soyad</th><th>E-posta</th><th>Rol</th><th>Bölüm</th><th>Durum</th><th /></tr></thead>
            <tbody>
              {users.data.map((u) => (
                <tr key={u.id}>
                  <td>{u.registryNumber ?? '—'}</td>
                  <td>{u.fullName}</td><td>{u.email}</td><td>{roleLabels[u.role]}</td><td>{u.departmentName ?? '—'}</td>
                  <td><Badge tone={u.isActive ? 'green' : 'gray'}>{u.isActive ? 'Aktif' : 'Pasif'}</Badge></td>
                  <td className="right-cell">
                    <div className="row">
                      <button className="btn small" onClick={() => setEditing(u)}>Düzenle</button>
                      <button className="btn small" onClick={() => toggle(u)}>{u.isActive ? 'Pasif yap' : 'Aktif yap'}</button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && (
        <StaffForm user={editing === 'new' ? null : editing} onClose={() => setEditing(null)} onDone={() => { setEditing(null); users.reload(); }} />
      )}
    </Card>
  );
}

/** Personel hesabı açma ve düzenleme (sekreter). */
function StaffForm({ user, onClose, onDone }: { user: User | null; onClose: () => void; onDone: () => void }) {
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const [v, setV] = useState({
    fullName: user?.fullName ?? '',
    registryNumber: user?.registryNumber ?? '',
    email: user?.email ?? '',
    phoneNumber: user?.phoneNumber ?? '',
    password: '',
    role: (user?.role ?? 'Advisor') as Exclude<Role, 'Student'>,
    departmentId: user?.departmentId ? String(user.departmentId) : '',
  });
  const [error, setError] = useState('');
  const needsDepartment = v.role !== 'FacultyAdmin';

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    const body = {
      fullName: v.fullName.trim(),
      registryNumber: v.registryNumber.trim(),
      email: v.email.trim(),
      phoneNumber: v.phoneNumber.trim() || null,
      role: v.role,
      departmentId: needsDepartment ? Number(v.departmentId) : null,
    };
    try {
      if (user) await api.put(`/api/users/${user.id}`, { ...body, newPassword: v.password || null });
      else await api.post('/api/users', { ...body, password: v.password });
      onDone();
    } catch (err) {
      setError(msg(err, user ? 'Kaydedilemedi.' : 'Hesap oluşturulamadı.'));
    }
  }

  return (
    <Modal title={user ? 'Personel bilgilerini düzenle' : 'Yeni personel hesabı'} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <Field label="Ad soyad"><input value={v.fullName} onChange={(e) => setV({ ...v, fullName: e.target.value })} required /></Field>
        <Field label="Sicil numarası"><input value={v.registryNumber} onChange={(e) => setV({ ...v, registryNumber: e.target.value })} required minLength={3} maxLength={20} /></Field>
        <Field label="Kurumsal e-posta" hint="Personel bu adresle giriş yapar."><input type="email" value={v.email} onChange={(e) => setV({ ...v, email: e.target.value })} required /></Field>
        <Field label="Telefon (isteğe bağlı)"><PhoneInput value={v.phoneNumber} onChange={(x) => setV({ ...v, phoneNumber: x })} /></Field>
        <Field label="Rol">
          <select value={v.role} onChange={(e) => setV({ ...v, role: e.target.value as Exclude<Role, 'Student'> })}>
            {staffRoles.map((r) => <option key={r} value={r}>{roleLabels[r]}</option>)}
          </select>
        </Field>
        {needsDepartment && (
          <Field label="Bölüm">
            <select value={v.departmentId} onChange={(e) => setV({ ...v, departmentId: e.target.value })} required>
              <option value="">Seçin</option>
              {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </Field>
        )}
        <Field label={user ? 'Yeni şifre (boş bırakılırsa değişmez)' : 'Başlangıç şifresi'} hint="En az 8 karakter, harf ve rakam.">
          <input type="password" value={v.password} onChange={(e) => setV({ ...v, password: e.target.value })} required={!user} autoComplete="new-password" />
        </Field>
        <button className="btn primary wide">{user ? 'Kaydet' : 'Hesabı oluştur'}</button>
      </form>
    </Modal>
  );
}

/* ── Resmî tatiller ───────────────────────────────────────── */

function Holidays() {
  const [year, setYear] = useState(new Date().getFullYear());
  const list = useLoad(() => api.get<Holiday[]>(`/api/calendar/holidays?year=${year}`), [year]);
  const [date, setDate] = useState('');
  const [name, setName] = useState('');
  const [error, setError] = useState('');

  async function add(e: FormEvent) {
    e.preventDefault();
    setError('');
    try {
      await api.post('/api/calendar/holidays', { date, name: name.trim() });
      setDate('');
      setName('');
      list.reload();
    } catch (err) {
      setError(msg(err, 'Tatil eklenemedi.'));
    }
  }

  async function remove(h: Holiday) {
    if (!window.confirm(`${fmtDate(h.date)} ${h.name} tatili listeden kaldırılsın mı?`)) return;
    setError('');
    try {
      await api.del(`/api/calendar/holidays/${h.id}`);
      list.reload();
    } catch (err) {
      setError(msg(err, 'Tatil silinemedi.'));
    }
  }

  return (
    <div className="two-col">
      <Card title="Resmî tatiller" subtitle="Tatil günleri çalışma planında seçilemez ve izin hesabına katılmaz.">
        <div className="row" style={{ marginBottom: 12 }}>
          <label className="row">Yıl <input type="number" value={year} onChange={(e) => setYear(Number(e.target.value))} style={{ width: 90 }} /></label>
        </div>
        {(error || list.error) && <Alert>{error || list.error}</Alert>}
        {list.data && list.data.length === 0 && <Empty>Bu yıl için tatil tanımlı değil.</Empty>}
        {list.data && list.data.length > 0 && (
          <table className="table">
            <thead><tr><th>Tarih</th><th>Ad</th><th /></tr></thead>
            <tbody>
              {list.data.map((h) => (
                <tr key={h.id}><td>{fmtDate(h.date)}</td><td>{h.name}</td><td className="right-cell"><button className="btn small danger" onClick={() => remove(h)}>Kaldır</button></td></tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>
      <Card title="Tatil ekle">
        <form onSubmit={add}>
          <Field label="Tarih"><input type="date" value={date} onChange={(e) => setDate(e.target.value)} required /></Field>
          <Field label="Ad"><input value={name} onChange={(e) => setName(e.target.value)} maxLength={150} required placeholder="Örn. Cumhuriyet Bayramı" /></Field>
          <button className="btn primary wide">Ekle</button>
        </form>
      </Card>
    </div>
  );
}

/* ── Sınav dönemleri ──────────────────────────────────────── */

function Exams() {
  const [year, setYear] = useState(new Date().getFullYear());
  const list = useLoad(() => api.get<ExamPeriod[]>(`/api/calendar/exam-periods?year=${year}`), [year]);
  const [name, setName] = useState('');
  const [start, setStart] = useState('');
  const [end, setEnd] = useState('');
  const [error, setError] = useState('');

  async function add(e: FormEvent) {
    e.preventDefault();
    setError('');
    try {
      await api.post('/api/calendar/exam-periods', { name: name.trim(), startDate: start, endDate: end });
      setName('');
      setStart('');
      setEnd('');
      list.reload();
    } catch (err) {
      setError(msg(err, 'Sınav dönemi eklenemedi.'));
    }
  }

  async function remove(p: ExamPeriod) {
    if (!window.confirm(`${p.name} sınav dönemi kaldırılsın mı?`)) return;
    setError('');
    try {
      await api.del(`/api/calendar/exam-periods/${p.id}`);
      list.reload();
    } catch (err) {
      setError(msg(err, 'Sınav dönemi silinemedi.'));
    }
  }

  return (
    <div className="two-col">
      <Card title="Sınav dönemleri" subtitle="Sınav haftalarında haftalık en az 1 gün çalışma şartı aranmaz.">
        <div className="row" style={{ marginBottom: 12 }}>
          <label className="row">Yıl <input type="number" value={year} onChange={(e) => setYear(Number(e.target.value))} style={{ width: 90 }} /></label>
        </div>
        {(error || list.error) && <Alert>{error || list.error}</Alert>}
        {list.data && list.data.length === 0 && <Empty>Bu yıl için sınav dönemi tanımlı değil.</Empty>}
        {list.data && list.data.length > 0 && (
          <table className="table">
            <thead><tr><th>Ad</th><th>Başlangıç</th><th>Bitiş</th><th /></tr></thead>
            <tbody>
              {list.data.map((p) => (
                <tr key={p.id}><td>{p.name}</td><td>{fmtDate(p.startDate)}</td><td>{fmtDate(p.endDate)}</td><td className="right-cell"><button className="btn small danger" onClick={() => remove(p)}>Kaldır</button></td></tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>
      <Card title="Sınav dönemi ekle">
        <form onSubmit={add}>
          <Field label="Ad"><input value={name} onChange={(e) => setName(e.target.value)} maxLength={150} required placeholder="Örn. Güz dönemi ara sınavları" /></Field>
          <Field label="Başlangıç"><input type="date" value={start} onChange={(e) => setStart(e.target.value)} required /></Field>
          <Field label="Bitiş"><input type="date" value={end} min={start} onChange={(e) => setEnd(e.target.value)} required /></Field>
          <button className="btn primary wide">Ekle</button>
        </form>
      </Card>
    </div>
  );
}

/* ── İzin ve devamsızlık sınırları ────────────────────────── */

function Policy() {
  const policy = useLoad(() => api.get<LeavePolicy>('/api/settings/leave'), []);
  const [v, setV] = useState<LeavePolicy | null>(null);
  const [error, setError] = useState('');
  const [done, setDone] = useState(false);
  const form = v ?? policy.data;

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (!form) return;
    setError('');
    setDone(false);
    try {
      setV(await api.put<LeavePolicy>('/api/settings/leave', form));
      setDone(true);
    } catch (err) {
      setError(msg(err, 'Ayarlar kaydedilemedi.'));
    }
  }

  const num = (key: keyof LeavePolicy) => (
    <input type="number" min={0} max={365} value={form?.[key] ?? 0} onChange={(e) => form && setV({ ...form, [key]: Number(e.target.value) })} required />
  );

  return (
    <Card title="İzin hakkı" subtitle="Tek bir izin hakkı vardır; izinler ve devamsızlıklar bu haktan düşer. Belirli bir öğrenci için farklı bir hak, öğrenci sayfasından verilebilir.">
      {(error || policy.error) && <Alert>{error || policy.error}</Alert>}
      {done && <Alert kind="info">Ayarlar kaydedildi.</Alert>}
      {form && (
        <form onSubmit={submit} style={{ maxWidth: 460 }}>
          <Field label="Yıllık izin hakkı (gün)">{num('leaveDayLimit')}</Field>
          <Field label="İzin uyarısı (kalan gün)" hint="Kalan izin bu değere indiğinde uyarı verilir.">{num('leaveWarningRemainingDays')}</Field>
          <Field label="Son ayda korunacak asgari bakiye (gün)" hint="Program bitiş tarihinin bulunduğu ayda izin hakkının tamamı kullanılamaz; en az bu kadar gün kalır. 0 yazılırsa kural kapanır.">{num('lastMonthMinRemainingDays')}</Field>
          <button className="btn primary">Kaydet</button>
        </form>
      )}
    </Card>
  );
}
