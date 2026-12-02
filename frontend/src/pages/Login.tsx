import { useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate, useParams, useSearchParams } from 'react-router-dom';
import { useAuth, type LoginKind } from '../auth/AuthContext';
import { ApiError } from '../api/client';
import { Icon } from '../components/Icon';
import { Alert, Field } from '../components/ui';
import AuthShell from '../layout/AuthShell';

/**
 * Tek giriş sayfası: Öğrenci ya da Personel. Personel (fakülte sekreteri, birim sorumlusu,
 * sorumlu personel) kurumsal e-postası ve şifresiyle girer; rolü hesabından belirlenir.
 */
export default function Login() {
  const { tur } = useParams();
  const [search] = useSearchParams();
  const initial: LoginKind = (tur ?? search.get('tur')) === 'personel' || (tur && tur !== 'ogrenci') ? 'Staff' : 'Student';
  const { user, login } = useAuth();
  const navigate = useNavigate();
  const [kind, setKind] = useState<LoginKind>(initial);
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  if (user) return <Navigate to="/" replace />;
  const isStudent = kind === 'Student';

  function switchTo(next: LoginKind) {
    if (next === kind) return;
    setKind(next);
    setUsername('');
    setPassword('');
    setError('');
  }

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      await login(username.trim(), password, kind);
      navigate('/', { replace: true });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Giriş yapılamadı.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthShell>
      <form className="auth-card login-card" onSubmit={submit}>
        <div className="login-head">
          <h1>Sisteme Giriş</h1>
          <p className="muted">Kurumsal hesabınızla oturum açın</p>
        </div>

        <div className="seg" role="tablist" aria-label="Giriş türü">
          <button type="button" role="tab" aria-selected={isStudent} className={isStudent ? 'active' : ''} onClick={() => switchTo('Student')}>
            <Icon name="user" size={18} /> Öğrenci
          </button>
          <button type="button" role="tab" aria-selected={!isStudent} className={!isStudent ? 'active' : ''} onClick={() => switchTo('Staff')}>
            <Icon name="building" size={18} /> Personel
          </button>
        </div>

        {error && <Alert>{error}</Alert>}

        <Field label={isStudent ? 'Öğrenci e-postası' : 'Kurumsal e-posta'}>
          <input
            type="email"
            value={username}
            onChange={(e) => setUsername(e.target.value)}
            autoComplete="username"
            placeholder={isStudent ? 'ogrencino@ogr.selcuk.edu.tr' : 'ad.soyad@selcuk.edu.tr'}
            required
          />
        </Field>
        <Field label={isStudent ? 'OBİS şifresi' : 'Şifre'}>
          <input type="password" value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="current-password" required />
        </Field>

        <button className="btn primary wide" disabled={busy}>
          {busy ? 'Giriş yapılıyor…' : 'Giriş Yap'}
        </button>

        <p className="small muted center login-help">
          {isStudent ? (
            <>OBİS şifrenizi unuttuysanız OBİS üzerinden yenileyin.</>
          ) : (
            <>
              Fakülte sekreteri, birim sorumlusu ve sorumlu personel bu sekmeden girer. <Link to="/parolami-unuttum">Şifremi unuttum</Link>
            </>
          )}
        </p>
      </form>
    </AuthShell>
  );
}
