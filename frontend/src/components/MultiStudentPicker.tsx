import { useEffect, useMemo, useRef, useState } from 'react';
import { api } from '../api/client';
import type { Paged, StudentSummary } from '../api/types';
import { Alert } from './ui';

/** Yetki alanındaki bütün aktif öğrenciler (sunucu sayfa başına en çok 100 kayıt verir). */
async function loadAll(): Promise<StudentSummary[]> {
  const page = (n: number) => api.get<Paged<StudentSummary>>(`/api/students?page=${n}&pageSize=100&isActive=true`);
  const first = await page(1);
  const rest = await Promise.all(Array.from({ length: first.totalPages - 1 }, (_, i) => page(i + 2)));
  return [first, ...rest].flatMap((p) => p.items);
}

const fold = (s: string) => s.toLocaleLowerCase('tr');

/** Tıklanınca öğrencileri listeleyen, aranabilen, çoklu ve "tümünü seç" destekli öğrenci alanı. */
export default function MultiStudentPicker({ value, onChange }: { value: Set<number>; onChange: (ids: Set<number>) => void }) {
  const [students, setStudents] = useState<StudentSummary[] | null>(null);
  const [error, setError] = useState('');
  const [open, setOpen] = useState(false);
  const [text, setText] = useState('');
  const [department, setDepartment] = useState('');
  const box = useRef<HTMLDivElement>(null);

  useEffect(() => {
    loadAll().then(setStudents).catch(() => setError('Öğrenciler yüklenemedi; sayfayı yenileyin.'));
  }, []);
  useEffect(() => {
    const click = (e: MouseEvent) => { if (box.current && !box.current.contains(e.target as Node)) setOpen(false); };
    document.addEventListener('mousedown', click);
    return () => document.removeEventListener('mousedown', click);
  }, []);

  const departments = useMemo(() => [...new Set((students ?? []).map((s) => s.departmentName))].sort((a, b) => a.localeCompare(b, 'tr')), [students]);
  const shown = useMemo(() => {
    const q = fold(text.trim());
    return (students ?? []).filter((s) => (!department || s.departmentName === department) && (!q || fold(s.fullName).includes(q) || s.studentNumber.includes(q)));
  }, [students, text, department]);
  const allShown = shown.length > 0 && shown.every((s) => value.has(s.id));
  const chosen = (students ?? []).filter((s) => value.has(s.id));

  function set(ids: number[], on: boolean) {
    const copy = new Set(value);
    ids.forEach((id) => (on ? copy.add(id) : copy.delete(id)));
    onChange(copy);
  }

  return (
    <div className="picker multi-picker" ref={box} onKeyDown={(e) => { if (e.key === 'Escape') setOpen(false); }}>
      <input
        value={text}
        onFocus={() => setOpen(true)}
        onClick={() => setOpen(true)}
        onChange={(e) => { setText(e.target.value); setOpen(true); }}
        onKeyDown={(e) => { if (e.key === 'Enter') e.preventDefault(); }}
        placeholder={value.size > 0 ? `${value.size} öğrenci seçildi` : 'Öğrenci seçin ya da arayın'}
        aria-label="Öğrenci ara ve seç"
      />
      {error && <Alert>{error}</Alert>}
      {open && !error && (
        <div className="multi-panel">
          {departments.length > 1 && (
            <select value={department} onChange={(e) => setDepartment(e.target.value)} aria-label="Bölüme göre süz">
              <option value="">Tüm bölümler</option>
              {departments.map((d) => <option key={d}>{d}</option>)}
            </select>
          )}
          <label className="multi-all">
            <input type="checkbox" checked={allShown} disabled={shown.length === 0} onChange={(e) => set(shown.map((s) => s.id), e.target.checked)} />
            <strong>Tümünü seç</strong> <span className="muted small">{students ? `${shown.length} öğrenci` : 'Yükleniyor…'}</span>
          </label>
          <div className="multi-list">
            {students && shown.length === 0 && <p className="muted small">Eşleşen öğrenci yok.</p>}
            {shown.map((s) => (
              <label key={s.id}>
                <input type="checkbox" checked={value.has(s.id)} onChange={(e) => set([s.id], e.target.checked)} />
                <span>{s.fullName}<small>{s.studentNumber} · {s.departmentName}</small></span>
              </label>
            ))}
          </div>
          <button type="button" className="btn small wide" onClick={() => setOpen(false)}>Tamam</button>
        </div>
      )}
      {chosen.length > 0 && (
        <div className="chips">
          {chosen.slice(0, 6).map((s) => (
            <span key={s.id} className="chip">{s.fullName}<button type="button" onClick={() => set([s.id], false)} aria-label={`${s.fullName} seçimini kaldır`}>×</button></span>
          ))}
          {chosen.length > 6 && <span className="muted small">ve {chosen.length - 6} öğrenci daha</span>}
          <button type="button" className="link-btn" onClick={() => onChange(new Set())}>Seçimi temizle</button>
        </div>
      )}
    </div>
  );
}
