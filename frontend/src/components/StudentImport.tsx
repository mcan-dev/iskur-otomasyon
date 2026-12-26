import { useState } from 'react';
import { api, ApiError } from '../api/client';
import type { Department, StudentImportPreview, StudentImportResult, StudentImportRow } from '../api/types';
import { useLoad } from '../useLoad';
import { Alert, Badge } from './ui';

export const importError = (err: unknown, fallback: string) =>
  err instanceof ApiError ? Object.values(err.fieldErrors).flat().join(' ') || err.message : fallback;

function save(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  URL.revokeObjectURL(url);
}

/** Yeni hesapların ilk giriş şifreleri; yalnızca ekleme yanıtında gelir. */
export function saveAccounts(result: StudentImportResult) {
  if (!result.accountsFile) return;
  const bytes = Uint8Array.from(atob(result.accountsFile), (c) => c.charCodeAt(0));
  save(new Blob([bytes], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }), 'ogrenci-giris-bilgileri.xlsx');
}

function saveTemplate() {
  const text = '\uFEFFSıra;Ad Soyad;Öğrenci No;Bölüm;T.C. Kimlik No;Telefon\r\n1;Örnek Öğrenci;260000001;Bilgisayar Mühendisliği;;05321234567\r\n';
  save(new Blob([text], { type: 'text/csv;charset=utf-8' }), 'ornek-ogrenci-listesi.csv');
}

/**
 * İŞKUR'da çalışacak öğrencilerin listesi: dosya okunur, bölümler eşleştirilir, eksikler ekranda tamamlanır.
 * Kaydetme bu bileşenin dışındadır (yeni dönem açılırken ya da Öğrenciler sayfasında).
 */
export default function StudentImport({ forNewTerm, value, onChange }: {
  forNewTerm: boolean;
  value: StudentImportPreview | null;
  onChange: (p: StudentImportPreview | null) => void;
}) {
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [onlyProblems, setOnlyProblems] = useState(false);
  const [fileName, setFileName] = useState('');

  async function run(action: () => Promise<StudentImportPreview>, fallback: string) {
    setError('');
    setBusy(true);
    try {
      onChange(await action());
      return true;
    } catch (err) {
      setError(importError(err, fallback));
      return false;
    } finally {
      setBusy(false);
    }
  }

  async function upload(file: File | undefined) {
    if (!file) return;
    const form = new FormData();
    form.append('file', file);
    setOnlyProblems(false);
    if (await run(() => api.upload<StudentImportPreview>(`/api/students/import/preview?newTerm=${forNewTerm}`, form), 'Dosya okunamadı.')) setFileName(file.name);
  }

  const check = (rows: StudentImportRow[]) => run(() => api.post<StudentImportPreview>('/api/students/import/check', { rows, forNewTerm }), 'Liste denetlenemedi.');
  const edit = (row: StudentImportRow, change: Partial<StudentImportRow>, verify: boolean) => {
    const rows = value!.rows.map((r) => (r === row ? { ...r, ...change } : r));
    if (verify) void check(rows);
    else onChange({ ...value!, rows });
  };

  const rows = value?.rows ?? [];
  const shown = onlyProblems ? rows.filter((r) => r.problems.length > 0) : rows;
  const byDepartment = (departments.data ?? []).map((d) => ({ name: d.name, count: rows.filter((r) => r.departmentId === d.id).length })).filter((d) => d.count > 0);

  return (
    <div className="stack">
      <label className={`drop-zone ${busy ? 'busy' : ''}`} onDragOver={(e) => e.preventDefault()} onDrop={(e) => { e.preventDefault(); void upload(e.dataTransfer.files[0]); }}>
        <input type="file" accept=".xlsx,.csv" disabled={busy} onChange={(e) => { void upload(e.target.files?.[0]); e.target.value = ''; }} />
        <strong>{busy ? 'Okunuyor…' : fileName ? `${fileName} · değiştirmek için tıklayın` : 'Excel listesini seçin ya da buraya bırakın'}</strong>
        <span className="muted small">Ad soyad, öğrenci no ve bölüm sütunları gerekir. T.C. kimlik no ve telefon varsa okunur; çalışma birimi sonra atanır.</span>
      </label>
      <div><button type="button" className="link-btn" onClick={saveTemplate}>Örnek listeyi indir</button></div>
      {error && <Alert>{error}</Alert>}
      {value && (
        <>
          <div className="row">
            <Badge tone="green">{value.ready} öğrenci hazır</Badge>
            {value.withProblems > 0 && <Badge tone="amber">{value.withProblems} satırda eksik var</Badge>}
            {byDepartment.map((d) => <span key={d.name} className="muted small">{d.name}: <strong>{d.count}</strong></span>)}
          </div>
          {value.withProblems > 0 && (
            <label className="row small"><input type="checkbox" checked={onlyProblems} onChange={(e) => setOnlyProblems(e.target.checked)} /> Yalnızca eksik satırları göster (eksik kalan satırlar eklenmez)</label>
          )}
          <div className="import-table">
            <table className="table compact">
              <thead><tr><th>Satır</th><th>Ad soyad</th><th>Öğrenci no</th><th>Bölüm</th><th>Durum</th><th /></tr></thead>
              <tbody>
                {shown.map((r) => (
                  <tr key={r.rowNumber}>
                    <td className="muted">{r.rowNumber}</td>
                    <td>{r.fullName || '—'}</td>
                    <td>
                      <input className="cell-input" value={r.studentNumber} maxLength={9} inputMode="numeric" aria-label={`${r.fullName} öğrenci no`}
                        onChange={(e) => edit(r, { studentNumber: e.target.value }, false)} onBlur={() => void check(value.rows)} />
                    </td>
                    <td>
                      <select className="cell-input" value={r.departmentId ?? ''} aria-label={`${r.fullName} bölümü`} onChange={(e) => edit(r, { departmentId: Number(e.target.value) || null }, true)}>
                        <option value="">Seçin</option>
                        {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                      </select>
                      {!r.departmentId && r.departmentText && <div className="muted small">Listede: {r.departmentText}</div>}
                    </td>
                    <td>
                      {r.problems.length > 0 ? <Badge tone="amber">{r.problems.join(', ')}</Badge>
                        : r.isReturning ? <Badge tone="blue">Önceki hesabı kullanılacak</Badge> : <Badge tone="green">Hazır</Badge>}
                    </td>
                    <td className="right-cell"><button type="button" className="btn small" onClick={() => void check(rows.filter((x) => x !== r))} disabled={rows.length === 1}>Çıkar</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}

/** Ekleme sonucu: kaç öğrenci eklendi, ilk şifreler ve atlanan satırlar. */
export function ImportResult({ result }: { result: StudentImportResult }) {
  return (
    <div className="stack">
      <Alert kind="info">
        {result.created + result.returning} öğrenci bölümlerine eklendi{result.returning > 0 ? ` (${result.returning} öğrencinin önceki hesabı kullanıldı)` : ''}. Çalışma birimini Öğrenciler sayfasından toplu atayabilirsiniz.
      </Alert>
      {result.accountsFile && (
        <div>
          <p>Yeni hesapların ilk giriş şifreleri bu dosyada. Şifreler sistemde saklanmaz, <strong>sayfadan ayrılmadan indirin</strong>.</p>
          <button type="button" className="btn primary" style={{ marginTop: 8 }} onClick={() => saveAccounts(result)}>Giriş bilgilerini indir</button>
        </div>
      )}
      {result.skipped.length > 0 && (
        <Alert kind="warn">Eklenmeyen {result.skipped.length} satır: {result.skipped.map((r) => `${r.fullName || r.rowNumber} (${r.problems.join(', ')})`).join('; ')}</Alert>
      )}
    </div>
  );
}
