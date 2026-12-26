import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { useTerm } from '../auth/TermContext';
import type { Role } from '../api/types';
import { Icon } from '../components/Icon';
import { menus, roleLabels } from './menu';
import NotificationBell from './NotificationBell';
import { Accessibility, BackToTop, Brand, SiteFooter } from './SiteChrome';

export default function AppLayout() {
  const { user, logout, switchRole } = useAuth();
  const [switching, setSwitching] = useState(false);
  const [switchError, setSwitchError] = useState(false);
  const term = useTerm();
  const [collapsed, setCollapsed] = useState(false);
  const [drawer, setDrawer] = useState(false);
  const [userMenu, setUserMenu] = useState(false);
  const location = useLocation();
  const menuRef = useRef<HTMLDivElement>(null);

  // Sayfa değişince açık panelleri kapat.
  useEffect(() => {
    setDrawer(false);
    setUserMenu(false);
  }, [location.pathname]);

  // Kullanıcı menüsü dışına tıklanınca veya Esc ile kapanır.
  useEffect(() => {
    const click = (e: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(e.target as Node)) setUserMenu(false);
    };
    const key = (e: KeyboardEvent) => e.key === 'Escape' && setUserMenu(false);
    document.addEventListener('mousedown', click);
    document.addEventListener('keydown', key);
    return () => {
      document.removeEventListener('mousedown', click);
      document.removeEventListener('keydown', key);
    };
  }, []);

  if (!user) return null;

  // Dar ekranda menü çekmece gibi açılır, geniş ekranda daralır / genişler.
  const toggleMenu = () => (window.matchMedia('(max-width: 800px)').matches ? setDrawer((d) => !d) : setCollapsed((c) => !c));

  const acting = user.actingRole ?? user.role;
  const roles = user.availableRoles ?? [];

  async function changeRole(role: Role) {
    if (role === acting || switching) return;
    setSwitching(true);
    setSwitchError(false);
    try {
      await switchRole(role);
    } catch {
      setSwitching(false);
      setSwitchError(true);
    }
  }

  const items = menus[user.role];
  const current = items.find((m) => (m.path === '/' ? location.pathname === '/' : location.pathname.startsWith(m.path)));
  const title = current?.label ?? (location.pathname.startsWith('/ogrenciler/') ? 'Öğrenci Bilgileri' : 'İŞKUR Otomasyonu');
  const initials = user.fullName
    .split(' ')
    .filter((p) => p && !p.endsWith('.') && p !== 'Üyesi')   // unvan baş harfe katılmaz
    .slice(0, 2)
    .map((p) => p[0].toLocaleUpperCase('tr'))
    .join('');

  return (
    <div className={`shell ${collapsed ? 'collapsed' : ''} ${drawer ? 'drawer-open' : ''} ${term.isArchive ? 'archive-mode' : ''}`}>
      <header className="site-header">
        <div className="header-in">
          <button className="icon-btn menu-toggle" onClick={toggleMenu} aria-label="Menüyü aç veya kapat">
            <Icon name="menu" size={22} />
          </button>
          <Brand />
          <div className="header-actions">
            {term.terms.length > (user.role === 'Student' ? 1 : 0) && (
              <label className={`term-switch ${term.isArchive ? 'archive' : ''}`} title="Görüntülenen program dönemi">
                <Icon name="calendar" size={16} />
                <span className="sr-only">Program dönemi</span>
                <select value={term.selected?.id ?? ''} onChange={(e) => term.select(Number(e.target.value))}>
                  {term.terms.map((t) => (
                    <option key={t.id} value={t.id}>
                      {t.label} {t.isActive ? '(etkin)' : '(arşiv)'}
                    </option>
                  ))}
                </select>
              </label>
            )}
            <NotificationBell />
            <div className="user-menu" ref={menuRef}>
              <button className="user-btn" onClick={() => setUserMenu((u) => !u)} aria-expanded={userMenu}>
                <span className="avatar">{initials}</span>
                <span className="user-text">
                  <strong>{user.fullName}</strong>
                  <span>{roleLabels[acting]}</span>
                </span>
                <Icon name="chevron" size={16} />
              </button>
              {userMenu && (
                <div className="user-drop">
                  <div className="user-drop-head">
                    <strong>{user.fullName}</strong>
                    <span>{user.email}</span>
                    <span>{user.departmentName ?? 'Teknoloji Fakültesi'}</span>
                  </div>
                  {roles.length > 1 && (
                    <div className="role-switch" role="group" aria-label="Rol değiştir">
                      <span className="role-switch-title">Rol değiştir</span>
                      {roles.map((r) => (
                        <button key={r} className={r === acting ? 'active' : ''} aria-pressed={r === acting} disabled={switching} onClick={() => changeRole(r)}>
                          <Icon name={r === acting ? 'check' : 'user'} size={18} /> {roleLabels[r]}
                        </button>
                      ))}
                      {switchError && <span className="field-error small">Rol değiştirilemedi, tekrar deneyin.</span>}
                    </div>
                  )}
                  {user.role === 'Student' && (
                    <Link to="/profil">
                      <Icon name="user" size={18} /> Profilim
                    </Link>
                  )}
                  <button onClick={logout}>
                    <Icon name="logout" size={18} /> Çıkış yap
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>
      </header>

      <div className="body">
        <aside className="sidebar">
          <nav>
            {items.map((m) => (
              <NavLink key={m.path} to={m.path} end={m.path === '/'} className={({ isActive }) => (isActive ? 'nav-item active' : 'nav-item')} title={m.label}>
                <span className="nav-icon">
                  <Icon name={m.icon} size={19} />
                </span>
                <span className="nav-label">{m.label}</span>
              </NavLink>
            ))}
          </nav>
        </aside>
        {drawer && <div className="drawer-back" onClick={() => setDrawer(false)} />}

        <div className="main">
          {term.isArchive && term.selected && (
            <div className="archive-banner" role="status">
              <Icon name="clock" size={18} />
              <span>
                <strong>{term.selected.label} dönemi arşivi</strong> görüntüleniyor. Geçmiş dönem kayıtları yalnızca görüntülenebilir; değişiklik
                yapılamaz.
              </span>
              {term.active && (
                <button className="btn small" onClick={() => term.select(term.active!.id)}>
                  {term.active.label} dönemine dön
                </button>
              )}
            </div>
          )}
          <div className="page-head">
            <h1>{title}</h1>
          </div>
          <main className="content">
            <Outlet />
          </main>
        </div>
      </div>

      <SiteFooter />
      <Accessibility />
      <BackToTop />
    </div>
  );
}
