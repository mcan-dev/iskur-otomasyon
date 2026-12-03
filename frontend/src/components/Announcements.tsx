import { useState, type FormEvent } from 'react';
import { api, ApiError, firstError } from '../api/client';
import type { Announcement, AnnouncementAudience, Department, WorkUnit } from '../api/types';
import { fmtDateTime } from '../format';
import { useLoad } from '../useLoad';
import { Alert, Empty, Field } from './ui';

export const audienceLabels: Record<AnnouncementAudience, string> = {
  Everyone: 'Herkes',
  Students: 'Öğrenciler',
  Staff: 'Personel',
};

/**
 * Duyuru oluşturma formu (fakülte sekreteri). Kitle seçilir; bölüm/birim seçilmezse bütün fakülteye gider.
 * compact: ana sayfadaki kısa hâli (hedef seçimi açılır bölümde).
 */
export function AnnouncementForm({ compact = false, onPublished }: { compact?: boolean; onPublished?: (a: Announcement) => void }) {
  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const units = useLoad(() => api.get<WorkUnit[]>('/api/work-units'), []);
  const [title, setTitle] = useState('');
  const [body, setBody] = useState('');
  const [audience, setAudience] = useState<AnnouncementAudience>('Everyone');
  const [scope, setScope] = useState<'all' | 'chosen'>('all');
  const [deptIds, setDeptIds] = useState<number[]>([]);
  const [unitIds, setUnitIds] = useState<number[]>([]);
  const [error, setError] = useState<ApiError | null>(null);
  const [done, setDone] = useState<Announcement | null>(null);
  const [busy, setBusy] = useState(false);

  const toggle = (list: number[], set: (v: number[]) => void, id: number) =>
    set(list.includes(id) ? list.filter((x) => x !== id) : [...list, id]);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setDone(null);
    if (scope === 'chosen' && deptIds.length === 0 && unitIds.length === 0) {
      setError(new ApiError(400, 'En az bir bölüm ya da çalışma birimi seçin veya "Tüm fakülte"yi işaretleyin.'));
      return;
    }
    setBusy(true);
    try {
      const a = await api.post<Announcement>('/api/announcements', {
        title, body, audience,
        departmentIds: scope === 'chosen' ? deptIds : [],
        workUnitIds: scope === 'chosen' ? unitIds : [],
      });
      setDone(a);
      setTitle('');
      setBody('');
      setDeptIds([]);
      setUnitIds([]);
      onPublished?.(a);
    } catch (err) {
      setError(err instanceof ApiError ? err : new ApiError(0, 'Duyuru yayımlanamadı.'));
    } finally {
      setBusy(false);
    }
  }

  const general = error && Object.keys(error.fieldErrors).length === 0 ? error.message : undefined;
  return (
    <form onSubmit={submit} className="announce-form">
      {general && <Alert>{general}</Alert>}
      {done && <Alert kind="info">Duyuru yayımlandı: {done.recipientCount} kişiye ulaştı ({done.targetLabel}).</Alert>}
      <Field label="Başlık" error={firstError(error, 'title')}>
        <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} required placeholder="Örn. Yarıyıl tatilinde çalışma düzeni" />
      </Field>
      <Field label="Duyuru metni" error={firstError(error, 'body')}>
        <textarea value={body} onChange={(e) => setBody(e.target.value)} maxLength={2000} rows={compact ? 3 : 5} required />
      </Field>
      <div className={compact ? 'stack-tight' : 'grid-2'}>
        <Field label="Kime" error={firstError(error, 'audience')}>
          <select value={audience} onChange={(e) => setAudience(e.target.value as AnnouncementAudience)}>
            {(Object.keys(audienceLabels) as AnnouncementAudience[]).map((k) => <option key={k} value={k}>{audienceLabels[k]}</option>)}
          </select>
        </Field>
        <Field label="Kapsam">
          <select value={scope} onChange={(e) => setScope(e.target.value as 'all' | 'chosen')}>
            <option value="all">Tüm fakülte</option>
            <option value="chosen">Seçili bölüm / birimler</option>
          </select>
        </Field>
      </div>
      {scope === 'chosen' && (
        <div className="target-pick">
          <div>
            <span className="field-label">Bölümler</span>
            <div className="chips">
              {departments.data?.map((d) => (
                <label key={d.id} className={`chip ${deptIds.includes(d.id) ? 'on' : ''}`}>
                  <input type="checkbox" checked={deptIds.includes(d.id)} onChange={() => toggle(deptIds, setDeptIds, d.id)} />
                  {d.name}
                </label>
              ))}
            </div>
          </div>
          <div>
            <span className="field-label">Çalışma birimleri</span>
            <div className="chips">
              {units.data?.filter((u) => u.isActive).map((u) => (
                <label key={u.id} className={`chip ${unitIds.includes(u.id) ? 'on' : ''}`}>
                  <input type="checkbox" checked={unitIds.includes(u.id)} onChange={() => toggle(unitIds, setUnitIds, u.id)} />
                  {u.name}
                </label>
              ))}
            </div>
          </div>
          <p className="muted small">Bölüm seçilirse o bölümün öğrencileri ve personeli; birim seçilirse o birimde çalışan öğrenciler ve sorumlu personeli alır.</p>
        </div>
      )}
      <button className="btn primary" disabled={busy}>{busy ? 'Yayımlanıyor…' : 'Duyuruyu yayımla'}</button>
    </form>
  );
}

export function AnnouncementList({ items, showMeta = false, empty = 'Duyuru yok.' }: { items: Announcement[]; showMeta?: boolean; empty?: string }) {
  if (items.length === 0) return <Empty>{empty}</Empty>;
  return (
    <ul className="announce-list">
      {items.map((a) => (
        <li key={a.id}>
          <div className="row between">
            <strong>{a.title}</strong>
            <span className="muted small">{fmtDateTime(a.publishedAt)}</span>
          </div>
          <p>{a.body}</p>
          <span className="muted small">
            {a.createdByName}{showMeta && <> · {a.targetLabel} · {a.recipientCount} alıcı</>}
          </span>
        </li>
      ))}
    </ul>
  );
}
