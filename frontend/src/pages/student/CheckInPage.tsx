import { useEffect, useRef, useState, type FormEvent } from 'react';
import { api, ApiError } from '../../api/client';
import type { Attendance, AttendanceComparison } from '../../api/types';
import { Alert, Badge, Card, Empty, MonthPicker, Stat } from '../../components/ui';
import { fmtDate, fmtDateTime, fmtTime, outcomeLabels, outcomeTone } from '../../format';
import { decode, decodePhoto, loadDecoder } from '../../qrDecode';
import { useTerm, useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';

// Canlı kamera yalnızca güvenli bağlantıda (https ya da localhost) açılır; diğerlerinde fotoğraf çekilerek okutulur.
const hasCamera = !!navigator.mediaDevices?.getUserMedia;

export default function CheckInPage() {
  const { isArchive } = useTerm();
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const records = useLoad(() => api.get<Attendance[]>(`/api/attendance/me?year=${year}&month=${month}`), [year, month]);
  const comparison = useLoad(() => api.get<AttendanceComparison>(`/api/attendance/me/comparison?year=${year}&month=${month}`), [year, month]);
  const [result, setResult] = useState<{ ok: boolean; text: string } | null>(null);

  async function checkIn(value: string) {
    setResult(null);
    const digits = value.replace(/\s/g, '');
    // 6 haneli sayı: elle yazılan kod; diğerleri karekod içeriği.
    const body = /^\d{6}$/.test(digits) ? { code: digits } : { token: value.trim() };
    try {
      await api.post('/api/attendance/check-in', body);
      setResult({ ok: true, text: 'Devam kaydınız alındı.' });
      records.reload();
      comparison.reload();
    } catch (err) {
      setResult({ ok: false, text: err instanceof ApiError ? err.message : 'Devam kaydı alınamadı.' });
    }
  }

  const c = comparison.data;
  return (
    <div className="stack">
      {!isArchive && <div className="two-col">
        <Card title="Karekod ile devam" subtitle="Çalışma günü fakültedeki ekranda gösterilen karekodu okutun. Kod her 30 saniyede yenilenir.">
          {result && <div style={{ marginBottom: 12 }}><Alert kind={result.ok ? 'info' : 'error'}>{result.text}</Alert></div>}
          <Scanner onToken={checkIn} />
        </Card>
        <ManualToken onSubmit={checkIn} />
      </div>}

      <Card title="Devam durumum">
        <div className="row between" style={{ marginBottom: 12 }}>
          <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
        </div>
        {comparison.error && <Alert>{comparison.error}</Alert>}
        {c && !c.hasApprovedPlan && <Alert kind="info">Bu ay için gönderilmiş planınız yok; devam karşılaştırması yapılamıyor.</Alert>}
        {c && c.hasApprovedPlan && (
          <>
            <div className="stats">
              <Stat label="Planlanan gün" value={c.plannedDays} />
              <Stat label="Gelinen gün" value={c.attendedDays} tone="green" />
              <Stat label="İzinli" value={c.leaveDays} tone="blue" />
              <Stat label="Gelmedi" value={c.recordedAbsenceDays + c.missingDays} tone="red" />
            </div>
            <table className="table" style={{ marginTop: 14 }}>
              <thead><tr><th>Tarih</th><th>Durum</th></tr></thead>
              <tbody>
                {c.days.map((d) => (
                  <tr key={d.date}>
                    <td>{fmtDate(d.date)}</td>
                    <td><Badge tone={outcomeTone[d.outcome]}>{outcomeLabels[d.outcome]}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </>
        )}
      </Card>

      <Card title="Devam kayıtlarım">
        {records.data?.length === 0 && <Empty>Bu ay devam kaydınız yok.</Empty>}
        {records.data && records.data.length > 0 && (
          <table className="table">
            <thead><tr><th>Tarih</th><th>Oturum</th><th>Kayıt zamanı</th><th></th></tr></thead>
            <tbody>
              {records.data.map((r) => (
                <tr key={r.id}>
                  <td>{fmtDate(r.date)}</td>
                  <td>{fmtTime(r.sessionStart)} – {fmtTime(r.sessionEnd)}</td>
                  <td>{fmtDateTime(r.checkedInAt)}</td>
                  <td>
                    {r.isVoided ? <Badge tone="gray">İptal edildi</Badge> : r.isManual ? <Badge tone="blue">Elle girildi</Badge> : <Badge tone="green">Karekod</Badge>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </Card>
    </div>
  );
}

function ManualToken({ onSubmit }: { onSubmit: (value: string) => void }) {
  const [code, setCode] = useState('');
  function submit(e: FormEvent) {
    e.preventDefault();
    if (code.trim()) onSubmit(code);
    setCode('');
  }
  return (
    <Card title="Kod yazarak devam" subtitle="Karekodu okutamıyorsanız ekranda karekodun altında yazan 6 haneli kodu yazın. Kod 30 saniyede bir değişir.">
      <form onSubmit={submit}>
        <input
          className="wide-input code-input"
          value={code}
          onChange={(e) => setCode(e.target.value.replace(/[^0-9 ]/g, '').slice(0, 7))}
          placeholder="000 000"
          inputMode="numeric"
          autoComplete="one-time-code"
        />
        <button className="btn primary wide" style={{ marginTop: 10 }} disabled={code.replace(/\s/g, '').length !== 6}>Devamımı kaydet</button>
      </form>
    </Card>
  );
}

function Scanner({ onToken }: { onToken: (token: string) => void }) {
  const video = useRef<HTMLVideoElement>(null);
  const photo = useRef<HTMLInputElement>(null);
  const [active, setActive] = useState(false);
  const [reading, setReading] = useState(false);
  const [error, setError] = useState('');
  const handler = useRef(onToken);
  handler.current = onToken;

  useEffect(() => {
    if (!active) return;
    let stream: MediaStream | null = null;
    let timer = 0;
    let stopped = false;
    const stop = () => stream?.getTracks().forEach((t) => t.stop());

    (async () => {
      try {
        const [jsQR, opened] = await Promise.all([
          loadDecoder(),
          navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment', width: { ideal: 1280 } } }),
        ]);
        stream = opened;
        if (stopped || !video.current) return stop();
        video.current.srcObject = stream;
        await video.current.play();
        timer = window.setInterval(() => {
          const v = video.current;
          const found = v && decode(jsQR, v, v.videoWidth, v.videoHeight, 640);
          if (!found) return;
          window.clearInterval(timer);
          setActive(false);
          handler.current(found);
        }, 250);
      } catch {
        if (stopped) return;
        setError('Kameraya erişilemedi. Tarayıcının kamera iznini açın ya da "Fotoğraf çekerek okut" düğmesini kullanın.');
        setActive(false);
      }
    })();

    return () => {
      stopped = true;
      window.clearInterval(timer);
      stop();
    };
  }, [active]);

  async function readPhoto(file?: File) {
    if (!file) return;
    setError('');
    setReading(true);
    const found = await decodePhoto(file).catch(() => null);
    setReading(false);
    if (found) handler.current(found);
    else setError('Fotoğrafta karekod okunamadı. Karekodu ortalayıp biraz daha yakından, net çekin.');
  }

  return (
    <div className="stack">
      {error && <Alert>{error}</Alert>}
      {active ? (
        <>
          <div className="scan-box"><video ref={video} muted playsInline /></div>
          <button className="btn" onClick={() => setActive(false)}>Kamerayı kapat</button>
        </>
      ) : (
        <div className="row">
          {hasCamera && <button className="btn primary" onClick={() => { setError(''); setActive(true); }}>Kamerayı aç ve okut</button>}
          <button className={`btn ${hasCamera ? '' : 'primary'}`} disabled={reading} onClick={() => photo.current?.click()}>
            {reading ? 'Okunuyor…' : 'Fotoğraf çekerek okut'}
          </button>
        </div>
      )}
      <input ref={photo} type="file" accept="image/*" capture="environment" hidden
        onChange={(e) => { readPhoto(e.target.files?.[0]); e.target.value = ''; }} />
    </div>
  );
}
