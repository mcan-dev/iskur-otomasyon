import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { Paged, StudentSummary } from '../api/types';

/** Tıklanınca öğrencileri listeleyen, ad veya öğrenci numarasıyla aranabilen tek öğrenci alanı. */
export default function StudentPicker({ value, onChange }: { value: StudentSummary | null; onChange: (s: StudentSummary | null) => void }) {
  const [text, setText] = useState('');
  const [results, setResults] = useState<StudentSummary[]>([]);
  const [open, setOpen] = useState(false);

  useEffect(() => {
    if (value || !open) {
      setResults([]);
      return;
    }
    const handle = window.setTimeout(() => {
      api
        .get<Paged<StudentSummary>>(`/api/students?page=1&pageSize=50&isActive=true&text=${encodeURIComponent(text.trim())}`)
        .then((r) => setResults(r.items))
        .catch(() => setResults([]));
    }, text ? 250 : 0);
    return () => window.clearTimeout(handle);
  }, [text, value, open]);

  if (value) {
    return (
      <div className="row">
        <span className="badge blue">{value.fullName} · {value.studentNumber}</span>
        <button type="button" className="btn small" onClick={() => onChange(null)}>Değiştir</button>
      </div>
    );
  }
  return (
    <div className="picker" onBlur={(e) => { if (!e.currentTarget.contains(e.relatedTarget as Node)) setOpen(false); }}>
      <input value={text} onFocus={() => setOpen(true)} onChange={(e) => setText(e.target.value)} placeholder="Öğrenci seçin ya da arayın" />
      {results.length > 0 && (
        <ul className="picker-list">
          {results.map((s) => (
            <li key={s.id}>
              <button type="button" onClick={() => { onChange(s); setOpen(false); setText(''); }}>
                {s.fullName} <span className="muted small">{s.studentNumber} · {s.departmentName}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
