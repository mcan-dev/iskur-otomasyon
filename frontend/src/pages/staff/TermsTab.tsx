import { useEffect, useState, type FormEvent } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { api } from '../../api/client';
import type { ProgramTerm, StudentImportPreview, StudentImportResult } from '../../api/types';
import { useTerm } from '../../auth/TermContext';
import StudentImport, { importError, ImportResult } from '../../components/StudentImport';
import { Alert, Badge, Card, Field, Modal } from '../../components/ui';
import { academicYearOf, fmtDate, todayIso } from '../../format';

const label = (y: number) => `${y}-${y + 1}`;
const money = (n: number) => `${n.toLocaleString('tr-TR')} TL`;

/** Dönemin takvimde ne kadarının geçtiği (0-100). */
function progress(t: ProgramTerm) {
  const [a, b, now] = [t.startDate, t.endDate, todayIso()].map((d) => new Date(`${d}T00:00:00`).getTime());
  return Math.max(0, Math.min(100, Math.round(((now - a) / (b - a)) * 100)));
}

export default function TermsTab() {
  const term = useTerm();
  const [params, setParams] = useSearchParams();
  const [edit, setEdit] = useState<ProgramTerm | null>(null);
  const opening = params.get('yeni') === '1' && !term.isArchive;
  const setOpening = (on: boolean) => setParams(on ? { sekme: 'terms', yeni: '1' } : { sekme: 'terms' });

  if (opening) return <NewTerm onClose={() => setOpening(false)} />;
  const active = term.active;
  const past = term.terms.filter((t) => !t.isActive);

  return (
    <div className="stack">
      {active ? (
        <section className="term-hero">
          <div className="term-hero-main">
            <span className="term-hero-tag"><span className="term-dot live" /> Etkin dönem</span>
            <h2>{active.label}</h2>
            <p>{active.name}</p>
            <div className="term-progress" role="img" aria-label={`Dönemin yüzde ${progress(active)} kadarı geçti`}><i style={{ width: `${progress(active)}%` }} /></div>
            <div className="term-progress-ends"><span>{fmtDate(active.startDate)}</span><span>{fmtDate(active.endDate)}</span></div>
          </div>
          <div className="term-hero-side">
            <div><small>Günlük ücret</small><strong>{money(active.dailyWage)}</strong></div>
            {term.isArchive ? (
              <button className="btn" onClick={() => term.select(active.id)}>Etkin döneme dön</button>
            ) : (
              <>
                <button className="btn" onClick={() => setEdit(active)}>Düzenle</button>
                <button className="btn gold" onClick={() => setOpening(true)}>Yeni dönem aç</button>
              </>
            )}
          </div>
        </section>
      ) : (
        <Card title="Etkin dönem yok" subtitle="Öğrenci ekleyebilmek için ilk program dönemini açın.">
          <button className="btn primary" onClick={() => setOpening(true)}>Yeni dönem aç</button>
        </Card>
      )}
      {past.length > 0 && (
        <Card title="Geçmiş dönemler" subtitle="Kayıtlar olduğu gibi saklanır; görüntülenir, değiştirilemez.">
          <div className="term-cards">
            {past.map((t) => (
              <div key={t.id} className={`term-card ${term.selected?.id === t.id ? 'on' : ''}`}>
                <div className="row between"><strong>{t.label}</strong><Badge tone="gray">Arşiv</Badge></div>
                <span className="muted small">{fmtDate(t.startDate)} – {fmtDate(t.endDate)}</span>
                <span className="muted small">Günlük ücret {money(t.dailyWage)}</span>
                {term.selected?.id === t.id
                  ? <span className="small">✓ Görüntüleniyor</span>
                  : <button className="btn small" onClick={() => term.select(t.id)}>Kayıtları görüntüle</button>}
              </div>
            ))}
          </div>
        </Card>
      )}
      {edit && <EditTerm item={edit} onClose={() => setEdit(null)} />}
    </div>
  );
}

function EditTerm({ item, onClose }: { item: ProgramTerm; onClose: () => void }) {
  const term = useTerm();
  const [v, setV] = useState({ name: item.name, startDate: item.startDate, endDate: item.endDate, dailyWage: String(item.dailyWage) });
  const [error, setError] = useState('');
  async function submit(e: FormEvent) {
    e.preventDefault();
    setError('');
    try {
      await api.put('/api/terms/active', { name: v.name.trim() || null, startDate: v.startDate, endDate: v.endDate, dailyWage: Number(v.dailyWage) });
      await term.reload();
      onClose();
    } catch (err) {
      setError(importError(err, 'Kaydedilemedi.'));
    }
  }
  return (
    <Modal title={`${item.label} dönemini düzenle`} onClose={onClose}>
      <form onSubmit={submit}>
        {error && <Alert>{error}</Alert>}
        <Field label="Ad"><input value={v.name} onChange={(e) => setV({ ...v, name: e.target.value })} maxLength={150} /></Field>
        <div className="grid-2">
          <Field label="Başlangıç"><input type="date" value={v.startDate} onChange={(e) => setV({ ...v, startDate: e.target.value })} required /></Field>
          <Field label="Bitiş"><input type="date" value={v.endDate} onChange={(e) => setV({ ...v, endDate: e.target.value })} required /></Field>
        </div>
        <Field label="Günlük ücret (TL)" hint="Ödeme özetinde çalışılan gün sayısıyla çarpılır."><input type="number" min={1} step="0.01" value={v.dailyWage} onChange={(e) => setV({ ...v, dailyWage: e.target.value })} required /></Field>
        <button className="btn primary wide">Kaydet</button>
      </form>
    </Modal>
  );
}

const steps = ['Dönem bilgileri', 'Öğrenci listesi', 'Onay'];

/** Yeni dönem: bilgiler → İŞKUR'da çalışacak öğrencilerin listesi → onay. Liste onaydan önce kaydedilmez. */
function NewTerm({ onClose }: { onClose: () => void }) {
  const term = useTerm();
  // Dönem açılınca "etkin dönem" değişir; ekrandaki metinler açılmadan önceki dönemi göstermeye devam eder.
  const [previous] = useState(term.active);
  const nextYear = previous ? previous.year + 1 : academicYearOf(new Date());
  const defaults = (y: number) => ({ year: y, name: '', startDate: `${y}-09-01`, endDate: `${y + 1}-06-30`, dailyWage: String(previous?.dailyWage ?? 1375) });
  const [step, setStep] = useState(0);
  const [v, setV] = useState(() => defaults(nextYear));
  const [list, setList] = useState<StudentImportPreview | null>(null);
  const [opened, setOpened] = useState(false);
  const [result, setResult] = useState<StudentImportResult | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');

  useEffect(() => { window.scrollTo({ top: 0 }); }, [step, opened]);

  async function start() {
    setBusy(true);
    setError('');
    let isOpen = opened;
    try {
      if (!isOpen) {
        await api.post('/api/terms', { year: v.year, name: v.name.trim() || null, startDate: v.startDate, endDate: v.endDate, dailyWage: Number(v.dailyWage) });
        isOpen = true;
        setOpened(true);
      }
      if (list && list.ready > 0) setResult(await api.post<StudentImportResult>('/api/students/import', { rows: list.rows, forNewTerm: false }));
      await term.reload();
    } catch (err) {
      setError(isOpen ? `Dönem açıldı ancak öğrenciler eklenemedi: ${importError(err, 'sunucuya ulaşılamadı.')}` : importError(err, 'Dönem açılamadı.'));
      if (isOpen) await term.reload();
    } finally {
      setBusy(false);
    }
  }

  if (opened && !busy) {
    return (
      <Card title={`${label(v.year)} dönemi açıldı`} subtitle={previous ? `${previous.label} dönemi arşive alındı.` : undefined}>
        <div className="stack">
          {error && <><Alert>{error}</Alert><div><button className="btn primary" onClick={start}>Öğrencileri yeniden ekle</button></div></>}
          {result && <ImportResult result={result} />}
          {!result && !error && <Alert kind="info">Dönem öğrenci listesi olmadan açıldı. Listeyi Öğrenciler sayfasındaki "Listeden ekle" düğmesiyle ekleyebilirsiniz.</Alert>}
          <div className="row">
            <Link to="/ogrenciler" className="btn">Öğrencilere git, birim ata</Link>
            <button className="btn" onClick={onClose}>Dönemlere dön</button>
          </div>
        </div>
      </Card>
    );
  }

  return (
    <Card title="Yeni dönem aç" subtitle="Personel, bölümler, birimler ve ayarlar aynen kalır. Öğrenciler yüklediğiniz listeden eklenir.">
      <ol className="stepper">
        {steps.map((s, i) => <li key={s} className={i === step ? 'on' : i < step ? 'done' : ''} aria-current={i === step ? 'step' : undefined}><span>{i < step ? '✓' : i + 1}</span>{s}</li>)}
      </ol>
      {error && <Alert>{error}</Alert>}

      {step === 0 && (
        <form className="narrow" onSubmit={(e) => { e.preventDefault(); setStep(1); }}>
          <Field label="Dönem">
            <select value={v.year} onChange={(e) => setV(defaults(Number(e.target.value)))}>
              {[0, 1, 2].map((i) => nextYear + i).map((y) => <option key={y} value={y}>{label(y)}</option>)}
            </select>
          </Field>
          <Field label="Ad (isteğe bağlı)"><input value={v.name} onChange={(e) => setV({ ...v, name: e.target.value })} maxLength={150} placeholder={`${label(v.year)} Dönemi`} /></Field>
          <div className="grid-2">
            <Field label="Başlangıç"><input type="date" value={v.startDate} min={`${v.year}-01-01`} max={`${v.year}-12-31`} onChange={(e) => setV({ ...v, startDate: e.target.value })} required /></Field>
            <Field label="Bitiş"><input type="date" value={v.endDate} min={v.startDate} max={`${v.year + 1}-12-31`} onChange={(e) => setV({ ...v, endDate: e.target.value })} required /></Field>
          </div>
          <Field label="Günlük ücret (TL)"><input type="number" min={1} step="0.01" value={v.dailyWage} onChange={(e) => setV({ ...v, dailyWage: e.target.value })} required /></Field>
          <div className="row"><button className="btn primary">Devam</button><button type="button" className="btn" onClick={onClose}>Vazgeç</button></div>
        </form>
      )}

      {step === 1 && (
        <div className="stack">
          <StudentImport forNewTerm value={list} onChange={setList} />
          <div className="row">
            <button className="btn primary" disabled={!list || list.ready === 0} onClick={() => setStep(2)}>Devam{list ? `: ${list.ready} öğrenci` : ''}</button>
            <button className="btn" onClick={() => setStep(0)}>Geri</button>
            {!list && <button className="link-btn" onClick={() => setStep(2)}>Listeyi sonra ekleyeceğim</button>}
          </div>
        </div>
      )}

      {step === 2 && (
        <div className="stack narrow">
          <dl className="kv">
            <dt>Dönem</dt><dd><strong>{label(v.year)}</strong></dd>
            <dt>Tarihler</dt><dd>{fmtDate(v.startDate)} – {fmtDate(v.endDate)}</dd>
            <dt>Günlük ücret</dt><dd>{money(Number(v.dailyWage))}</dd>
            <dt>Öğrenciler</dt>
            <dd>{list ? `${list.ready} öğrenci bölümlerine eklenecek` : 'Liste sonra eklenecek'}{list && list.withProblems > 0 && <span className="muted"> · {list.withProblems} eksik satır atlanacak</span>}</dd>
          </dl>
          {previous && <Alert kind="warn"><strong>{previous.label}</strong> dönemi arşive alınacak: bundan sonra yalnızca görüntülenebilir. Bu işlem geri alınamaz.</Alert>}
          <div className="row">
            <button className="btn primary" onClick={start} disabled={busy}>{busy ? 'Açılıyor, öğrenciler ekleniyor…' : 'Dönemi aç'}</button>
            <button className="btn" onClick={() => setStep(1)} disabled={busy}>Geri</button>
          </div>
        </div>
      )}
    </Card>
  );
}
