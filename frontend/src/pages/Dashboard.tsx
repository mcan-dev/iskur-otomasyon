import { Link } from 'react-router-dom';
import { api } from '../api/client';
import type { AbsenceNotice, Announcement, AttendanceComparison, Leave, LeaveAlert, LeaveBalance, Paged, PlanCalendar, StudentProfileFull, StudentSummary, StudentTask, WorkPlan, WorkRoster } from '../api/types';
import { AnnouncementForm, AnnouncementList } from '../components/Announcements';
import { useAuth } from '../auth/AuthContext';
import { Alert, Badge } from '../components/ui';
import { Icon } from '../components/Icon';
import { fmtDate, hoursLabel, leaveReasonLabels, monthYear, planStatusLabels, planTone, isoDate, todayIso } from '../format';
import { useTerm, useTermMonth } from '../auth/TermContext';
import { focusDay, type FocusDay } from '../roster';
import { menus, roleLabels } from '../layout/menu';
import { useLoad } from '../useLoad';

type Tone = 'blue' | 'amber' | 'green' | 'red';

function Tile({ icon, label, value, hint, tone = 'blue', to }: { icon: string; label: string; value: React.ReactNode; hint?: string; tone?: Tone; to?: string }) {
  const body = (
    <>
      <span className="tile-icon">
        <Icon name={icon} size={24} />
      </span>
      <div>
        <span className="tile-label">{label}</span>
        <strong className="tile-value">{value}</strong>
        {hint && <span className="tile-hint">{hint}</span>}
      </div>
    </>
  );
  // Panel tıklanınca ilgili sayfaya gider.
  return to ? (
    <Link to={to} className={`tile-card tile-link tone-bg-${tone}`} aria-label={`${label}: ayrıntılar`}>
      {body}
    </Link>
  ) : (
    <div className={`tile-card tone-bg-${tone}`}>{body}</div>
  );
}

/** Başlık ve sağ tarafta çerçeveli "tümü" düğmesi olan bölüm. */
function Section({ title, to, toLabel, children }: { title: string; to?: string; toLabel?: string; children: React.ReactNode }) {
  return (
    <section className="panel">
      <div className="panel-head">
        <h2>{title}</h2>
        {to && (
          <Link to={to} className="outline-btn">
            {toLabel ?? 'TÜMÜ'} <Icon name="arrow" size={16} />
          </Link>
        )}
      </div>
      {children}
    </section>
  );
}

export default function Dashboard() {
  const { user, switchRole } = useAuth();
  if (!user) return null;
  const items = menus[user.role].filter((m) => m.path !== '/');
  return (
    <>
      <div className="hero">
        <span className="tag">{roleLabels[user.actingRole ?? user.role]}</span>
        <h2>Merhaba, {user.fullName}</h2>
        {user.departmentName && <p>{user.departmentName}</p>}
        {(user.availableRoles?.length ?? 0) > 1 && (
          <div className="hero-roles">
            {user.availableRoles!.filter((x) => x !== (user.actingRole ?? user.role)).map((x) => (
              <button key={x} className="btn small" onClick={() => void switchRole(x).catch(() => undefined)}>{roleLabels[x]} görünümüne geç</button>
            ))}
          </div>
        )}
      </div>

      <TermStrip canStart={user.role === 'FacultyAdmin'} />

      {user.role === 'Student' ? <StudentSummary /> : <StaffSummary role={user.role} />}

      <Section title="Hızlı Erişim">
        <div className="quick">
          {items.map((m) => (
            <Link key={m.path} to={m.path} className="quick-item">
              <span className="tile">
                <Icon name={m.icon} size={22} />
              </span>
              <strong>{m.label}</strong>
            </Link>
          ))}
        </div>
      </Section>
    </>
  );
}

/** Etkin / görüntülenen dönem, geçmiş dönemlere geçiş ve (sekreter için) yeni dönem açma. */
function TermStrip({ canStart }: { canStart: boolean }) {
  const term = useTerm();
  if (!term.selected) return null;
  const others = term.terms.filter((t) => t.id !== term.selected!.id);
  return (
    <div className="term-strip">
      <div className="term-strip-main">
        <Icon name="calendar" size={20} />
        <span>
          <strong>{term.selected.label} dönemi</strong> {term.isArchive ? <Badge tone="amber">Arşiv</Badge> : <Badge tone="green">Etkin</Badge>}
          <small>{fmtDate(term.selected.startDate)} – {fmtDate(term.selected.endDate)}</small>
        </span>
      </div>
      <div className="term-strip-list">
        {others.length > 0 && <span className="muted small">Diğer dönemler:</span>}
        {others.map((t) => (
          <button key={t.id} className="btn small" onClick={() => term.select(t.id)}>{t.label}{t.isActive ? ' (etkin)' : ''}</button>
        ))}
        {canStart && !term.isArchive && <Link to="/tanimlar?sekme=terms&yeni=1" className="btn small primary">Yeni dönem aç</Link>}
      </div>
    </div>
  );
}

function StudentSummary() {
  const { isArchive } = useTerm();
  const { year, month } = useTermMonth();
  const profile = useLoad(() => api.get<StudentProfileFull>('/api/students/me'), []);
  const balance = useLoad(() => api.get<LeaveBalance>(`/api/leaves/me/balance?year=${year}`), []);
  const calendar = useLoad(() => api.get<PlanCalendar>(`/api/work-plans/me/calendar?year=${year}&month=${month}`), []);
  const tasks = useLoad(() => api.get<StudentTask[]>(isArchive ? '/api/tasks/me' : '/api/tasks/me?status=Open'), []);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves/me'), []);
  const worked = useLoad(() => api.get<AttendanceComparison>(`/api/attendance/me/comparison?year=${year}&month=${month}`), []);

  const p = profile.data;
  const b = balance.data;
  const upcomingLeaves = leaves.data?.filter((l) => l.status === 'Approved' && (isArchive || l.startDate >= todayIso())).length;
  const planStatus = calendar.data?.planStatus;

  return (
    <>
      {(profile.error || balance.error) && <Alert kind="warn">Bilgiler yüklenemedi: {profile.error ?? balance.error}</Alert>}
      {p && !p.iban && <Alert kind="info">IBAN bilginiz kayıtlı değil. Profilim sayfasından ekleyebilirsiniz.</Alert>}
      {calendar.data && !calendar.data.courseDaysSaved && !isArchive && (
        <Alert kind="warn">Ders programınızı henüz kaydetmediniz; kaydetmeden çalışma günü seçemezsiniz. <Link to="/plan">Ders programını gir</Link></Alert>
      )}
      {b?.warnings.map((w) => (
        <Alert key={w.code} kind="warn">
          {w.message}
        </Alert>
      ))}
      <div className="tiles">
        <Tile icon="clock" label={isArchive ? `Çalışılan saat · ${monthYear(year, month)}` : 'Bu ay çalışılan saat'} value={worked.data?.hasApprovedPlan ? `${hoursLabel(worked.data.workedHours)} saat` : '–'} hint={worked.data?.hasApprovedPlan ? `${worked.data.attendedDays} / ${worked.data.plannedDays} gün` : 'Gönderilmiş plan yok'} tone="green" to="/gecmis" />
        <Tile icon="building" label="Çalıştığı birim" value={p?.currentUnit?.workUnitName ?? 'Atanmadı'} to="/profil" />
        <Tile icon="user" label="Sorumlu personel" value={p?.currentAdvisor?.advisorName ?? 'Atanmadı'} to="/profil" />
        <Tile icon="mail" label="Kalan izin hakkı" value={b ? `${Math.max(0, b.remaining)} gün` : '–'} hint={b ? (b.remaining <= 0 ? 'İzin hakkınız bitmiştir' : `${b.year}-${b.year + 1} dönemi, ${b.limit} gün üzerinden`) : undefined} tone="green" to="/izinlerim" />
      </div>
      <Section title={isArchive ? 'Dönem Özeti' : 'Sizi Bekleyenler'}>
        <ul className="todo">
          <li>
            <Icon name="calendar" size={20} />
            <span>
              <strong>{isArchive ? `${monthYear(year, month)} çalışma planı` : 'Bu ayın çalışma planı'}</strong>
              {calendar.data && calendar.data.canEdit && <small>Son düzenleme tarihi {fmtDate(calendar.data.editDeadline)}</small>}
            </span>
            {planStatus ? <Badge tone={planTone[planStatus]}>{planStatusLabels[planStatus]}</Badge> : <Badge>Gönderilmedi</Badge>}
            <Link to="/plan" className="outline-btn small">
              AÇ
            </Link>
          </li>
          <li>
            <Icon name="tasks" size={20} />
            <span>
              <strong>{isArchive ? 'Dönem boyunca verilen görev' : 'Açık görevler'}</strong>
            </span>
            <Badge tone={tasks.data?.length ? 'amber' : 'gray'}>{tasks.data ? tasks.data.length : '–'}</Badge>
            <Link to="/gorevlerim" className="outline-btn small">
              AÇ
            </Link>
          </li>
          <li>
            <Icon name="mail" size={20} />
            <span>
              <strong>{isArchive ? 'Dönem boyunca alınan izin' : 'Yaklaşan izin günlerim'}</strong>
            </span>
            <Badge tone={upcomingLeaves ? 'blue' : 'gray'}>{upcomingLeaves ?? '–'}</Badge>
            <Link to="/izinlerim" className="outline-btn small">
              AÇ
            </Link>
          </li>
        </ul>
      </Section>
      <LatestAnnouncements />
    </>
  );
}

/** Sınıra yaklaşan öğrenciler: ana sayfada yer kaplamasın diye tek satırlık kısa liste. */
function NearLimit({ alerts, to }: { alerts: LeaveAlert[]; to: string }) {
  if (alerts.length === 0) return null;
  return (
    <div className="near-limit">
      <span className="near-limit-head"><Icon name="alert" size={16} /> Sınıra yaklaşan / aşan: <strong>{alerts.length}</strong></span>
      <span className="near-limit-names">
        {alerts.slice(0, 5).map((x) => (
          <span key={x.studentId} className="pill">{x.studentName} · {Math.max(0, x.balance.remaining)} gün</span>
        ))}
        {alerts.length > 5 && <span className="muted small">+{alerts.length - 5}</span>}
      </span>
      <Link to={to} className="outline-btn small">TÜMÜ</Link>
    </div>
  );
}

function LatestAnnouncements() {
  const list = useLoad(() => api.get<Announcement[]>('/api/announcements/me'), []);
  if (!list.data || list.data.length === 0) return null;
  return (
    <Section title="Duyurular" to="/duyurular" toLabel="TÜM DUYURULAR">
      <AnnouncementList items={list.data.slice(0, 3)} />
    </Section>
  );
}

const rosterLabels: Record<string, { text: string; tone: 'green' | 'amber' | 'red' | 'gray' | 'blue' }> = {
  Attended: { text: 'Geldi', tone: 'green' },
  Planned: { text: 'Bekleniyor', tone: 'blue' },
  OnLeave: { text: 'İzinli', tone: 'amber' },
  Missing: { text: 'Gelmedi', tone: 'red' },
};

function StaffSummary({ role }: { role: string }) {
  return role === 'FacultyAdmin' ? <SecretaryHome /> : <ScopedStaffHome />;
}

/** Bugünün (ya da sıradaki / son çalışma gününün) öğrenci tablosu. */
function FocusTable({ focus, loading, error, limit, withUnit }: { focus: FocusDay | null; loading: boolean; error: string; limit: number; withUnit?: boolean }) {
  if (loading && !focus) return <p className="muted">Yükleniyor…</p>;
  if (error) return <Alert kind="warn">Çalışma listesi yüklenemedi: {error}</Alert>;
  if (!focus) return <p className="muted">Bu ay için gönderilmiş çalışma planı yok.</p>;
  const list = focus.day.students;
  const text = (st: string) => (focus.kind === 'next' && st === 'Planned' ? 'Planlı' : focus.kind === 'last' && st === 'Attended' ? 'Çalıştı' : rosterLabels[st]?.text ?? st);
  return (
    <div className="scroll-x">
      {focus.kind === 'next' && <p className="muted small focus-note">Bugün çalışma planında kimse yok (hafta sonu ya da tatil); sıradaki çalışma günü gösteriliyor.</p>}
      <table className="table compact">
        <thead><tr><th>Öğrenci</th><th>Bölüm</th>{withUnit && <th>Birim</th>}<th>Durum</th></tr></thead>
        <tbody>
          {list.slice(0, limit).map((s) => (
            <tr key={s.studentId}>
              <td><Link to={`/ogrenciler/${s.studentId}`}>{s.studentName}</Link><div className="muted small">{s.studentNumber}</div></td>
              <td>{s.departmentName}</td>
              {withUnit && <td>{s.unitName ?? '—'}</td>}
              <td><Badge tone={rosterLabels[s.status]?.tone ?? 'gray'}>{text(s.status)}</Badge></td>
            </tr>
          ))}
        </tbody>
      </table>
      {list.length > limit && <p className="muted small">ve {list.length - limit} öğrenci daha</p>}
    </div>
  );
}

const focusTile = (f: FocusDay | null) => (f?.kind === 'next' ? 'Sıradaki gün çalışacak' : f?.kind === 'last' ? 'Son çalışma günü' : 'Bugün çalışan');
const focusTitle = (f: FocusDay | null) => (!f || f.kind === 'today' ? `Bugün Çalışan Öğrenciler · ${fmtDate(todayIso())}` : `${f.kind === 'next' ? 'Sıradaki Çalışma Günü' : 'Son Çalışma Günü'} · ${f.dateText}`);

/** Yükleniyorken "…", hata varsa "–", yüklenince değer. */
const shown = (x: { data: unknown; loading: boolean }, value: React.ReactNode) => (x.data ? value : x.loading ? '…' : '–');

/** Yetki alanındaki öğrenci sayısı: etkin dönemde aktif öğrenciler, arşivde dönemin bütün öğrencileri. */
function useHomeData() {
  const term = useTerm();
  const { year, month } = useTermMonth();
  const active = term.isArchive ? '' : '&isActive=true';
  const students = useLoad(() => api.get<Paged<StudentSummary>>(`/api/students?page=1&pageSize=1${active}`), []);
  const roster = useLoad(() => api.get<WorkRoster>(`/api/work-roster?year=${year}&month=${month}`), []);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves?status=Approved'), []);
  const focus = focusDay(roster.data?.days, term.isArchive);
  const status = (st: string) => focus?.day.students.filter((s) => s.status === st).length ?? 0;
  const focusHint = !focus ? undefined
    : focus.kind === 'next' ? `${focus.dateText} · ${status('OnLeave')} izinli`
    : focus.kind === 'last' ? `${focus.dateText} · ${status('Attended')} çalıştı`
    : `${status('Attended')} geldi · ${status('OnLeave')} izinli`;
  return { term, year, month, students, roster, leaves, focus, focusHint };
}

/** Fakülte sekreteri ana sayfası: çalışanlar, duyuru oluştur ve bekleyen işler önde. */
function SecretaryHome() {
  const { term, year, month, students, roster, leaves, focus, focusHint } = useHomeData();
  const plans = useLoad(() => api.get<WorkPlan[]>(`/api/work-plans?year=${year}&month=${month}`), []);
  const sent = useLoad(() => api.get<Announcement[]>('/api/announcements'), []);

  const today = todayIso();
  const waitingPlans = plans.data?.filter((p) => p.status === 'Resubmitted' || p.status === 'RevisionRequested') ?? [];
  const resubmitted = waitingPlans.filter((p) => p.status === 'Resubmitted').length;
  const notSent = plans.data?.filter((p) => p.status === 'Draft').length ?? 0;
  const weekAgo = new Date();
  weekAgo.setDate(weekAgo.getDate() - 7);
  const byApplied = [...(leaves.data ?? [])].sort((x, y) => (x.appliedOn < y.appliedOn ? 1 : -1));
  const lastWeek = byApplied.filter((l) => l.appliedOn >= isoDate(weekAgo));
  const recentLeaves = byApplied.slice(0, 6);
  const upcomingLeaves = (leaves.data ?? []).filter((l) => l.endDate >= today).length;
  // Bekleyen işlem yoksa (ya da arşivde) ayın planları listelenir; bölüm boş kalmaz.
  const listed = !term.isArchive && waitingPlans.length > 0 ? waitingPlans : plans.data ?? [];

  return (
    <>
      {students.error && roster.error && <Alert kind="warn">Sunucuya ulaşılamadı; sayfayı yenileyin.</Alert>}
      <div className="tiles">
        <Tile icon="users" label={term.isArchive ? 'Dönemin öğrencileri' : 'Aktif öğrenci'} value={shown(students, students.data?.totalCount)} hint={term.selected ? `${term.selected.label} dönemi` : undefined} to="/ogrenciler" />
        <Tile icon="calendar" label={focusTile(focus)} value={shown(roster, focus?.day.students.length ?? 0)} hint={focusHint} tone="green" to="/calisanlar" />
        {term.isArchive
          ? <Tile icon="check" label={`${monthYear(year, month)} planları`} value={shown(plans, plans.data?.length)} hint="Dönemin son ayı" tone="amber" to="/plan-onaylari" />
          : <Tile icon="check" label="Plan işlemleri" value={shown(plans, waitingPlans.length)} hint={plans.data ? `${plans.data.length} plan · ${resubmitted} yeniden gönderildi · ${notSent} taslak` : undefined} tone="amber" to="/plan-onaylari" />}
        <Tile icon="mail" label={term.isArchive ? 'Alınan izin' : 'Bugün ve sonrası izinli'} value={shown(leaves, term.isArchive ? leaves.data?.length : upcomingLeaves)} hint={leaves.data ? (term.isArchive ? 'Dönem boyunca' : `Son 7 günde ${lastWeek.length} izin alındı`) : undefined} tone="blue" to="/izinler" />
      </div>
      <div className="home-grid">
        <Section title={focusTitle(focus)} to="/calisanlar" toLabel="TAKVİM">
          <FocusTable focus={focus} loading={roster.loading} error={roster.error} limit={12} withUnit />
        </Section>

        <Section title={term.isArchive ? 'Dönemin Duyuruları' : 'Duyuru Oluştur'} to="/duyurular" toLabel="DUYURULAR">
          {!term.isArchive && <AnnouncementForm compact onPublished={sent.reload} />}
          {sent.data && sent.data.length > 0 && (
            <div className="last-sent">
              <span className="field-label">{term.isArchive ? 'Yayımlananlar' : 'Son yayımlanan'}</span>
              {sent.data.slice(0, term.isArchive ? 6 : 2).map((a) => (
                <div key={a.id} className="small"><strong>{a.title}</strong> <span className="muted">· {a.targetLabel} · {a.recipientCount} alıcı · {fmtDate(a.publishedAt.slice(0, 10))}</span></div>
              ))}
            </div>
          )}
        </Section>
      </div>

      <div className="home-grid">
        <Section title={!term.isArchive && waitingPlans.length > 0 ? 'Bekleyen Plan İşlemleri' : `Çalışma Planları · ${monthYear(year, month)}`} to="/plan-onaylari" toLabel="PLANLAR">
          {plans.loading && !plans.data ? <p className="muted">Yükleniyor…</p> : listed.length === 0 ? (
            <p className="muted">Bu ay için plan yok.</p>
          ) : (
            <ul className="todo">
              {listed.slice(0, 6).map((p) => (
                <li key={p.id}>
                  <Icon name="calendar" size={20} />
                  <span><strong>{p.studentName}</strong><small>{p.departmentName} · {p.plannedDays} gün</small></span>
                  <Badge tone={planTone[p.status]}>{planStatusLabels[p.status]}</Badge>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title="Son Alınan İzinler" to="/izinler" toLabel="TÜM İZİNLER">
          {leaves.loading && !leaves.data ? <p className="muted">Yükleniyor…</p> : recentLeaves.length === 0 ? (
            <p className="muted">Bu dönemde izin alınmadı.</p>
          ) : (
            <ul className="todo">
              {recentLeaves.map((l) => (
                <li key={l.id}>
                  <Icon name="mail" size={20} />
                  <span><strong>{l.studentName}</strong><small>{fmtDate(l.startDate)} · {leaveReasonLabels[l.reason] ?? ''}</small></span>
                  <span className="muted small">{fmtDate(l.appliedOn)}</span>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </>
  );
}

/** Bölüm başkanı / yardımcısı ve öğretim elemanı ana sayfası (kendi yetki alanı). */
function ScopedStaffHome() {
  const { term, students, roster, leaves, focus, focusHint } = useHomeData();
  const alerts = useLoad(() => api.get<LeaveAlert[]>('/api/leaves/alerts'), []);
  const notices = useLoad(() => api.get<AbsenceNotice[]>(`/api/absence-notices${term.isArchive ? '' : '?unreadOnly=true'}`), []);

  const upcoming = (leaves.data ?? []).filter((l) => term.isArchive || l.startDate >= todayIso());
  return (
    <>
      {(students.error || alerts.error) && <Alert kind="warn">Bilgiler yüklenemedi: {students.error || alerts.error}</Alert>}
      <div className="tiles">
        <Tile icon="users" label={term.isArchive ? 'Dönemin öğrencileri' : 'Aktif öğrenci'} value={shown(students, students.data?.totalCount)} hint="Yetki alanınızdaki kayıtlar" to="/ogrenciler" />
        <Tile icon="calendar" label={focusTile(focus)} value={shown(roster, focus?.day.students.length ?? 0)} hint={focusHint} tone="green" to="/calisanlar" />
        <Tile icon="mail" label={term.isArchive ? 'Alınan izin' : 'Yaklaşan izin günü'} value={shown(leaves, upcoming.length)} hint={term.isArchive ? 'Dönem boyunca' : 'Bugün ve sonrası'} tone="amber" to="/izinler" />
        <Tile icon="bell" label={term.isArchive ? 'Devamsızlık bildirimi' : 'Okunmamış bildirim'} value={shown(notices, notices.data?.length)} hint={term.isArchive ? 'Dönem boyunca' : 'Devamsızlık bildirimleri'} tone="red" to="/bildirimler" />
      </div>
      {!term.isArchive && alerts.data && <NearLimit alerts={alerts.data} to="/izinler" />}
      <Section title={focusTitle(focus)} to="/calisanlar" toLabel="TAKVİM">
        <FocusTable focus={focus} loading={roster.loading} error={roster.error} limit={10} />
      </Section>
      <LatestAnnouncements />
    </>
  );
}
