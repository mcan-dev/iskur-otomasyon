import { useEffect, useRef, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { useTerm } from '../auth/TermContext';
import { fmtDate } from '../format';
import { Icon } from './Icon';

/** Üst çubuktaki dönem seçici: etkin dönem ve arşiv dönemleri. */
export default function TermMenu({ canManage }: { canManage: boolean }) {
  const term = useTerm();
  const [open, setOpen] = useState(false);
  const box = useRef<HTMLDivElement>(null);
  const location = useLocation();

  useEffect(() => setOpen(false), [location]);
  useEffect(() => {
    const click = (e: MouseEvent) => { if (box.current && !box.current.contains(e.target as Node)) setOpen(false); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('mousedown', click);
    document.addEventListener('keydown', key);
    return () => { document.removeEventListener('mousedown', click); document.removeEventListener('keydown', key); };
  }, []);

  if (!term.selected) return null;
  return (
    <div className="term-menu" ref={box}>
      <button className={`term-btn ${term.isArchive ? 'archive' : ''}`} onClick={() => setOpen((o) => !o)} aria-expanded={open} aria-label="Program dönemi seç">
        <Icon name="calendar" size={17} />
        <span className="term-btn-text"><small>{term.isArchive ? 'Arşiv dönemi' : 'Etkin dönem'}</small><strong>{term.selected.label}</strong></span>
        <Icon name="chevron" size={15} />
      </button>
      {open && (
        <div className="term-drop">
          <span className="term-drop-title">Program dönemi</span>
          {term.terms.map((t) => {
            const on = t.id === term.selected!.id;
            return (
              <button key={t.id} className={`term-option ${on ? 'on' : ''}`} aria-pressed={on} onClick={() => (on ? setOpen(false) : term.select(t.id))}>
                <span className={`term-dot ${t.isActive ? 'live' : ''}`} />
                <span className="term-option-text"><strong>{t.label}</strong><small>{fmtDate(t.startDate)} – {fmtDate(t.endDate)}</small></span>
                <span className={`badge ${t.isActive ? 'green' : 'gray'}`}>{t.isActive ? 'Etkin' : 'Arşiv'}</span>
                {on && <strong aria-hidden="true">✓</strong>}
              </button>
            );
          })}
          {canManage && !term.isArchive && (
            <div className="term-drop-foot">
              <Link to="/tanimlar?sekme=terms">Dönemleri yönet</Link>
              <Link to="/tanimlar?sekme=terms&yeni=1" className="btn small primary">Yeni dönem aç</Link>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
