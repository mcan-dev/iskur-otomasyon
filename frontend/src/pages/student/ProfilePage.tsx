import { useEffect, useState, type FormEvent } from 'react';
import { api, ApiError, firstError } from '../../api/client';
import type { Department, StudentProfileFull, WorkLifetime } from '../../api/types';
import { Alert, Badge, Card, Field, Modal, PhoneInput } from '../../components/ui';
import { useAuth } from '../../auth/AuthContext';
import { useTerm } from '../../auth/TermContext';
import { fmtDate } from '../../format';
import { useLoad } from '../../useLoad';

export default function ProfilePage() {
  const profile = useLoad(() => api.get<StudentProfileFull>('/api/students/me'), []);
  const lifetime = useLoad(() => api.get<WorkLifetime>('/api/work-plans/me/lifetime'), []);
  const p = profile.data;
  const l = lifetime.data;
  const { isArchive } = useTerm();
  const [editing, setEditing] = useState(false);

  return (
    <div className="two-col">
      <div className="stack">
        <Card title="Kişisel bilgilerim">
          {profile.error && <Alert>{profile.error}</Alert>}
          {p && (
            <dl className="kv">
              <dt>Ad soyad</dt><dd>{p.fullName}</dd>
              <dt>E-posta</dt><dd>{p.email}</dd>
              <dt>T.C. kimlik no</dt><dd>{p.nationalId || <span className="muted">Yazılmadı, bilgilerinizi düzenleyin</span>}</dd>
              <dt>Öğrenci numarası</dt><dd>{p.studentNumber}</dd>
              <dt>Bölüm</dt><dd>{p.departmentName}</dd>
              <dt>Öğrenim</dt><dd>{p.isEveningEducation ? 'II. Öğretim' : 'Örgün'}</dd>
              <dt>Kayıt yılı</dt><dd>{p.registrationYear}</dd>
              <dt>Durum</dt><dd><Badge tone={p.isActive ? 'green' : 'gray'}>{p.isActive ? 'Aktif' : 'Pasif'}</Badge></dd>
              <dt>Çalıştığı birim</dt><dd>{p.currentUnit?.workUnitName ?? 'Henüz atanmadı'}</dd>
              <dt>Sorumlu personel</dt><dd>{p.currentAdvisor?.advisorName ?? 'Henüz atanmadı'}</dd>
              {l && (
                <>
                  <dt>Çalışılan gün</dt>
                  <dd>{l.workedDays} gün <span className="muted small">(en fazla {l.limit} gün)</span></dd>
                  <dt>Kalan gün</dt>
                  <dd>{l.remainingDays} gün{l.upcomingPlannedDays > 0 && <span className="muted small"> · {l.upcomingPlannedDays} gün planlarda</span>}</dd>
                </>
              )}
            </dl>
          )}
          {p && !isArchive && <button className="btn" style={{ marginTop: 14 }} onClick={() => setEditing(true)}>Bilgilerimi düzenle</button>}
        </Card>
        {p && editing && <EditIdentity profile={p} onClose={() => setEditing(false)} onSaved={profile.reload} />}
        {p && <EditContact profile={p} onSaved={profile.reload} />}
        {p && (
          <Card title="Geçmiş" subtitle="Programa katılım, birim ve sorumlu personel geçmişiniz.">
            <h3 className="sub">Programa katılım</h3>
            <ul className="plain">
              {p.participations.map((x) => (
                <li key={x.id}>
                  {fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}
                  {x.endReason && <span className="muted"> ({x.endReason})</span>}
                </li>
              ))}
            </ul>
            <h3 className="sub">Çalışma birimi</h3>
            <ul className="plain">
              {p.unitHistory.length === 0 && <li className="muted">Henüz atanmadı</li>}
              {p.unitHistory.map((x) => (
                <li key={x.id}>{x.workUnitName}: {fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}</li>
              ))}
            </ul>
            <h3 className="sub">Sorumlu personel</h3>
            <ul className="plain">
              {p.advisorHistory.length === 0 && <li className="muted">Henüz atanmadı</li>}
              {p.advisorHistory.map((x) => (
                <li key={x.id}>{x.advisorName}: {fmtDate(x.startDate)} – {x.endDate ? fmtDate(x.endDate) : 'devam ediyor'}</li>
              ))}
            </ul>
          </Card>
        )}
      </div>
      <Card title="Şifre">
        <p className="muted">
          Bu sisteme OBİS şifrenizle giriş yapıyorsunuz. Şifrenizi değiştirmek veya yenilemek için OBİS'i kullanın ya da bilgi işleme başvurun.
        </p>
      </Card>
    </div>
  );
}

/** Öğrenci listeden hatalı gelen ya da değişen kayıt bilgilerini kendisi düzeltir. */
function EditIdentity({ profile, onClose, onSaved }: { profile: StudentProfileFull; onClose: () => void; onSaved: () => void }) {
  const { refresh } = useAuth();
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const [form, setForm] = useState({
    fullName: profile.fullName,
    studentNumber: profile.studentNumber,
    nationalId: profile.nationalId ?? '',
    departmentId: String(profile.departmentId),
    isEveningEducation: String(profile.isEveningEducation ?? false),
    registrationYear: String(profile.registrationYear),
  });
  const [error, setError] = useState<ApiError | null>(null);
  const [busy, setBusy] = useState(false);
  const set = (k: keyof typeof form, digits = false) => (e: { target: { value: string } }) => {
    const value = digits ? e.target.value.replace(/\D/g, '') : e.target.value;
    setForm((f) => ({ ...f, [k]: value }));
  };

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      await api.put('/api/students/me/identity', {
        fullName: form.fullName,
        studentNumber: form.studentNumber,
        nationalId: form.nationalId,
        departmentId: Number(form.departmentId),
        isEveningEducation: form.isEveningEducation === 'true',
        registrationYear: Number(form.registrationYear),
      });
      await refresh();
      onSaved();
      onClose();
    } catch (err) {
      setError(err instanceof ApiError ? err : new ApiError(0, 'Kaydedilemedi.'));
      setBusy(false);
    }
  }

  const general = error && Object.keys(error.fieldErrors).length === 0 ? error.message : undefined;
  const departmentChanged = Number(form.departmentId) !== profile.departmentId;
  const numberChanged = form.studentNumber !== profile.studentNumber;
  return (
    <Modal title="Bilgilerimi düzenle" onClose={onClose}>
      <form onSubmit={submit}>
        {general && <Alert>{general}</Alert>}
        <p className="muted small" style={{ marginBottom: 12 }}>Yaptığınız değişiklik fakülte sekreterine bildirilir.</p>
        <Field label="Ad soyad" error={firstError(error, 'fullName')}><input value={form.fullName} onChange={set('fullName')} required /></Field>
        <Field label="Öğrenci numarası" error={firstError(error, 'studentNumber')} hint={numberChanged ? 'Giriş yaptığınız öğrenci e-postası da yeni numaraya göre değişir.' : undefined}>
          <input value={form.studentNumber} onChange={set('studentNumber', true)} maxLength={9} inputMode="numeric" required />
        </Field>
        <Field label="T.C. kimlik no" error={firstError(error, 'nationalId')}><input value={form.nationalId} onChange={set('nationalId', true)} maxLength={11} inputMode="numeric" required /></Field>
        <Field label="Bölüm" error={firstError(error, 'departmentId')} hint={departmentChanged ? 'Bölümünüz değişince sorumlu personel atamanız kapanır; sekreter yeniden atar.' : undefined}>
          <select value={form.departmentId} onChange={set('departmentId')}>
            {!departments.data && <option value={form.departmentId}>{profile.departmentName}</option>}
            {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        </Field>
        <div className="grid-2">
          <Field label="Öğrenim"><select value={form.isEveningEducation} onChange={set('isEveningEducation')}><option value="false">Örgün</option><option value="true">II. Öğretim</option></select></Field>
          <Field label="Kayıt yılı" error={firstError(error, 'registrationYear')}><input type="number" value={form.registrationYear} onChange={set('registrationYear')} required /></Field>
        </div>
        <button className="btn primary wide" disabled={busy}>{busy ? 'Kaydediliyor…' : 'Kaydet'}</button>
      </form>
    </Modal>
  );
}

function EditContact({ profile, onSaved }: { profile: StudentProfileFull; onSaved: () => void }) {
  const [phone, setPhone] = useState(profile.phoneNumber ?? '');
  const [iban, setIban] = useState(profile.iban);
  const [holder, setHolder] = useState(profile.fullName);
  const [confirm, setConfirm] = useState(false);
  const [error, setError] = useState<ApiError | null>(null);
  const [done, setDone] = useState(false);

  useEffect(() => {
    setPhone(profile.phoneNumber ?? '');
    setIban(profile.iban);
  }, [profile]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setDone(false);
    try {
      await api.put('/api/students/me', { phoneNumber: phone, iban, ibanHolderName: holder, confirmOwnIban: confirm });
      setDone(true);
      onSaved();
    } catch (err) {
      setError(err instanceof ApiError ? err : new ApiError(0, 'Kaydedilemedi.'));
    }
  }

  const general = error && Object.keys(error.fieldErrors).length === 0 ? error.message : undefined;
  return (
    <Card
      title="İletişim ve IBAN"
      subtitle="IBAN kendi adınıza, şubesi olan bir bankadaki hesabınıza ait olmalıdır. Enpara, Papara gibi dijital/sanal banka hesapları kabul edilmez."
    >
      <form onSubmit={submit}>
        {general && <Alert>{general}</Alert>}
        {done && <Alert kind="info">Bilgileriniz güncellendi.</Alert>}
        <div className="grid-2">
          <Field label="Cep telefonu" error={firstError(error, 'phoneNumber')}>
            <PhoneInput value={phone} onChange={setPhone} required />
          </Field>
          <Field label="IBAN" error={firstError(error, 'iban')}>
            <input value={iban} onChange={(e) => setIban(e.target.value.toUpperCase())} required />
          </Field>
          <Field label="Hesap sahibinin adı soyadı" error={firstError(error, 'ibanHolderName')}>
            <input value={holder} onChange={(e) => setHolder(e.target.value)} required />
          </Field>
        </div>
        <label className="row" style={{ margin: '8px 0 12px', flexWrap: 'nowrap', alignItems: 'flex-start' }}>
          <input type="checkbox" style={{ marginTop: 3 }} checked={confirm} onChange={(e) => setConfirm(e.target.checked)} />
          <span>Bu IBAN bana aittir ve şubesi olan bir bankadaki hesabımdır.</span>
        </label>
        {firstError(error, 'confirmOwnIban') && <Alert>{firstError(error, 'confirmOwnIban')}</Alert>}
        <button className="btn primary">Kaydet</button>
      </form>
    </Card>
  );
}
