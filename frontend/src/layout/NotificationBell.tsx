import { useCallback, useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api/client';
import type { AppNotification, NotificationInbox } from '../api/types';
import { Icon } from '../components/Icon';
import { fmtDateTime } from '../format';

/** Üst çubuktaki bildirim kutusu: izin kullanımı ve iadesi, plan düzenleme talebi ve düzeltmesi. */
export default function NotificationBell() {
  const [inbox, setInbox] = useState<NotificationInbox | null>(null);
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);
  const navigate = useNavigate();

  const load = useCallback(() => {
    api.get<NotificationInbox>('/api/notifications').then(setInbox).catch(() => undefined);
  }, []);

  useEffect(() => {
    load();
    const timer = window.setInterval(load, 60_000);
    return () => window.clearInterval(timer);
  }, [load]);

  useEffect(() => {
    const click = (e: MouseEvent) => {
      if (ref.current && !ref.current.contains(e.target as Node)) setOpen(false);
    };
    const key = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false);
    document.addEventListener('mousedown', click);
    document.addEventListener('keydown', key);
    return () => {
      document.removeEventListener('mousedown', click);
      document.removeEventListener('keydown', key);
    };
  }, []);

  async function openItem(n: AppNotification) {
    setOpen(false);
    if (!n.isRead) {
      await api.post(`/api/notifications/${n.id}/read`).catch(() => undefined);
      load();
    }
    if (n.link) navigate(n.link);
  }

  async function readAll() {
    await api.post('/api/notifications/read-all').catch(() => undefined);
    load();
  }

  const unread = inbox?.unreadCount ?? 0;
  return (
    <div className="bell" ref={ref}>
      <button className="icon-btn bell-btn" onClick={() => { setOpen((o) => !o); if (!open) load(); }} aria-expanded={open}
        aria-label={unread > 0 ? `Bildirimler, ${unread} okunmamış` : 'Bildirimler'}>
        <Icon name="bell" size={20} />
        {unread > 0 && <span className="bell-count">{unread > 9 ? '9+' : unread}</span>}
      </button>
      {open && (
        <div className="bell-drop" role="dialog" aria-label="Bildirimler">
          <div className="bell-head">
            <strong>Bildirimler</strong>
            {unread > 0 && <button className="link-btn" onClick={readAll}>Tümünü okundu say</button>}
          </div>
          {!inbox?.items.length && <p className="muted small bell-empty">Bildiriminiz yok.</p>}
          <ul>
            {inbox?.items.map((n) => (
              <li key={n.id}>
                <button className={n.isRead ? '' : 'unread'} onClick={() => openItem(n)}>
                  <strong>{n.title}</strong>
                  <span>{n.message}</span>
                  <small>{fmtDateTime(n.createdAt)}</small>
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
