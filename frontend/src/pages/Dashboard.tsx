import { Link } from 'react-router-dom';
import { api } from '../api/client';
import type { AbsenceNotice, Announcement, AttendanceComparison, Leave, LeaveAlert, LeaveBalance, Paged, PlanCalendar, StudentProfileFull, StudentSummary, StudentTask, WorkPlan, WorkRoster } from '../api/types';
import { AnnouncementForm, AnnouncementList } from '../components/Announcements';
import { useAuth } from '../auth/AuthContext';
import { Alert, Badge } from '../components/ui';
import { Icon } from '../components/Icon';
import { fmtDate, hoursLabel, leaveReasonLabels, planStatusLabels, planTone, todayIso } from '../format';
import { useTerm } from '../auth/TermContext';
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
  const { user } = useAuth();
  if (!user) return null;
  const items = menus[user.role].filter((m) => m.path !== '/');
  return (
    <>
      <div className="hero">
        <span className="tag">{roleLabels[user.role]}</span>
        <h2>Merhaba, {user.fullName}</h2>
        {user.departmentName && <p>{user.departmentName}</p>}
      </div>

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

function StudentSummary() {
  const now = new Date();
  const [year, month] = [now.getFullYear(), now.getMonth() + 1];
  const profile = useLoad(() => api.get<StudentProfileFull>('/api/students/me'), []);
  const balance = useLoad(() => api.get<LeaveBalance>(`/api/leaves/me/balance?year=${year}`), []);
  const calendar = useLoad(() => api.get<PlanCalendar>(`/api/work-plans/me/calendar?year=${year}&month=${month}`), []);
  const tasks = useLoad(() => api.get<StudentTask[]>('/api/tasks/me?status=Open'), []);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves/me'), []);
  const worked = useLoad(() => api.get<AttendanceComparison>(`/api/attendance/me/comparison?year=${year}&month=${month}`), []);

  const p = profile.data;
  const b = balance.data;
  const upcomingLeaves = leaves.data?.filter((l) => l.status === 'Approved' && l.startDate >= todayIso()).length;
  const planStatus = calendar.data?.planStatus;

  return (
    <>
      {(profile.error || balance.error) && <Alert kind="warn">Bazı bilgiler yüklenemedi.</Alert>}
      {p && !p.iban && <Alert kind="info">IBAN bilginiz kayıtlı değil. Profilim sayfasından ekleyebilirsiniz.</Alert>}
      {b?.warnings.map((w) => (
        <Alert key={w.code} kind="warn">
          {w.message}
        </Alert>
      ))}
      <div className="tiles">
        <Tile icon="clock" label="Bu ay çalışılan saat" value={worked.data?.hasApprovedPlan ? `${hoursLabel(worked.data.workedHours)} saat` : '–'} hint={worked.data?.hasApprovedPlan ? `${worked.data.attendedDays} / ${worked.data.plannedDays} gün` : 'Gönderilmiş plan yok'} tone="green" to="/gecmis" />
        <Tile icon="building" label="Çalıştığı birim" value={p?.currentUnit?.workUnitName ?? 'Atanmadı'} to="/profil" />
        <Tile icon="user" label="Sorumlu personel" value={p?.currentAdvisor?.advisorName ?? 'Atanmadı'} to="/profil" />
        <Tile icon="mail" label="Kalan izin hakkı" value={b ? `${Math.max(0, b.remaining)} gün` : '–'} hint={b ? (b.remaining <= 0 ? 'İzin hakkınız bitti' : `${b.year}-${b.year + 1} dönemi, ${b.limit} gün üzerinden`) : undefined} tone="green" to="/izinlerim" />
      </div>
      <Section title="Sizi Bekleyenler">
        <ul className="todo">
          <li>
            <Icon name="calendar" size={20} />
            <span>
              <strong>Bu ayın çalışma planı</strong>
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
              <strong>Açık görevler</strong>
            </span>
            <Badge tone={tasks.data?.length ? 'amber' : 'gray'}>{tasks.data ? tasks.data.length : '–'}</Badge>
            <Link to="/gorevlerim" className="outline-btn small">
              AÇ
            </Link>
          </li>
          <li>
            <Icon name="mail" size={20} />
            <span>
              <strong>Yaklaşan izin günlerim</strong>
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

/** Fakülte sekreteri ana sayfası: bugün çalışanlar, duyuru oluştur ve bekleyen işler önde. */
function SecretaryHome() {
  const now = new Date();
  const term = useTerm();
  const today = todayIso();
  const archiveEnd = term.isArchive && term.selected ? new Date(term.selected.endDate) : null;
  const year = archiveEnd ? archiveEnd.getFullYear() : now.getFullYear();
  const month = archiveEnd ? archiveEnd.getMonth() + 1 : now.getMonth() + 1;

  const students = useLoad(() => api.get<Paged<StudentSummary>>('/api/students?page=1&pageSize=1&isActive=true'), []);
  const roster = useLoad(() => api.get<WorkRoster>(`/api/work-roster?year=${now.getFullYear()}&month=${now.getMonth() + 1}`), []);
  const plans = useLoad(() => api.get<WorkPlan[]>(`/api/work-plans?year=${year}&month=${month}`), []);
  const alerts = useLoad(() => api.get<LeaveAlert[]>('/api/leaves/alerts'), []);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves?status=Approved'), []);
  const sent = useLoad(() => api.get<Announcement[]>('/api/announcements'), []);

  const todays = term.isArchive ? [] : roster.data?.days.find((d) => d.date === today)?.students ?? [];
  const attended = todays.filter((s) => s.status === 'Attended').length;
  const onLeave = todays.filter((s) => s.status === 'OnLeave').length;
  const waitingPlans = plans.data?.filter((p) => p.status === 'Resubmitted' || p.status === 'RevisionRequested') ?? [];
  const resubmitted = waitingPlans.filter((p) => p.status === 'Resubmitted').length;
  const notSent = plans.data?.filter((p) => p.status === 'Draft').length ?? 0;
  const weekAgo = new Date();
  weekAgo.setDate(weekAgo.getDate() - 7);
  const weekAgoIso = `${weekAgo.getFullYear()}-${String(weekAgo.getMonth() + 1).padStart(2, '0')}-${String(weekAgo.getDate()).padStart(2, '0')}`;
  const recentLeaves = (leaves.data ?? []).filter((l) => l.appliedOn >= weekAgoIso).sort((x, y) => (x.appliedOn < y.appliedOn ? 1 : -1));
  const todaysLeaves = (leaves.data ?? []).filter((l) => l.startDate <= today && l.endDate >= today);

  return (
    <>
      {(students.error || alerts.error || roster.error) && <Alert kind="warn">Bazı bilgiler yüklenemedi.</Alert>}
      <div className="tiles">
        <Tile icon="users" label="Aktif öğrenci" value={students.data?.totalCount ?? '–'} hint={term.selected ? `${term.selected.label} dönemi` : undefined} to="/ogrenciler" />
        <Tile icon="calendar" label="Bugün çalışan" value={roster.data ? todays.length : '–'} hint={roster.data ? `${attended} geldi · ${onLeave} izinli` : undefined} tone="green" to="/calisanlar" />
        <Tile icon="check" label="Plan işlemleri" value={plans.data ? waitingPlans.length : '–'} hint={plans.data ? `${resubmitted} yeniden gönderildi · ${notSent} taslak` : undefined} tone="amber" to="/plan-onaylari" />
        <Tile icon="mail" label="Bugün izinli" value={leaves.data ? todaysLeaves.length : '–'} hint={leaves.data ? `Son 7 günde ${recentLeaves.length} izin alındı` : undefined} tone="blue" to="/izinler" />
      </div>
      {alerts.data && <NearLimit alerts={alerts.data} to="/izinler" />}

      <div className="home-grid">
        <Section title={`Bugün Çalışan Öğrenciler · ${fmtDate(today)}`} to="/calisanlar" toLabel="TAKVİM">
          {term.isArchive ? (
            <p className="muted">Geçmiş dönem görüntüleniyor.</p>
          ) : todays.length === 0 ? (
            <p className="muted">Bugün çalışma planında olan öğrenci yok.</p>
          ) : (
            <div className="scroll-x">
              <table className="table compact">
                <thead><tr><th>Öğrenci</th><th>Bölüm</th><th>Birim</th><th>Durum</th></tr></thead>
                <tbody>
                  {todays.slice(0, 12).map((s) => (
                    <tr key={s.studentId}>
                      <td><Link to={`/ogrenciler/${s.studentId}`}>{s.studentName}</Link><div className="muted small">{s.studentNumber}</div></td>
                      <td>{s.departmentName}</td>
                      <td>{s.unitName ?? '—'}</td>
                      <td><Badge tone={rosterLabels[s.status]?.tone ?? 'gray'}>{rosterLabels[s.status]?.text ?? s.status}</Badge></td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {todays.length > 12 && <p className="muted small">ve {todays.length - 12} öğrenci daha</p>}
            </div>
          )}
        </Section>

        <Section title="Duyuru Oluştur" to="/duyurular" toLabel="DUYURULAR">
          {term.isArchive ? <p className="muted">Geçmiş dönemde duyuru yayımlanamaz.</p> : <AnnouncementForm compact onPublished={sent.reload} />}
          {sent.data && sent.data.length > 0 && (
            <div className="last-sent">
              <span className="field-label">Son yayımlanan</span>
              {sent.data.slice(0, 2).map((a) => (
                <div key={a.id} className="small"><strong>{a.title}</strong> <span className="muted">· {a.targetLabel} · {a.recipientCount} alıcı · {fmtDate(a.publishedAt.slice(0, 10))}</span></div>
              ))}
            </div>
          )}
        </Section>
      </div>

      <div className="home-grid">
        <Section title="Bekleyen Plan İşlemleri" to="/plan-onaylari" toLabel="PLANLAR">
          {waitingPlans.length === 0 ? (
            <p className="muted">Düzenleme bekleyen ya da yeniden gönderilen plan yok.</p>
          ) : (
            <ul className="todo">
              {waitingPlans.slice(0, 6).map((p) => (
                <li key={p.id}>
                  <Icon name="calendar" size={20} />
                  <span><strong>{p.studentName}</strong><small>{p.departmentName}</small></span>
                  <Badge tone={planTone[p.status]}>{planStatusLabels[p.status]}</Badge>
                </li>
              ))}
            </ul>
          )}
        </Section>
        <Section title="Son Alınan İzinler" to="/izinler" toLabel="TÜM İZİNLER">
          {recentLeaves.length === 0 ? (
            <p className="muted">Son 7 günde izin alınmadı.</p>
          ) : (
            <ul className="todo">
              {recentLeaves.slice(0, 6).map((l) => (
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

/** Birim sorumlusu ve sorumlu personel ana sayfası (kendi yetki alanı). */
function ScopedStaffHome() {
  const today = todayIso();
  const now = new Date();
  const term = useTerm();
  const students = useLoad(() => api.get<Paged<StudentSummary>>('/api/students?page=1&pageSize=1&isActive=true'), []);
  const alerts = useLoad(() => api.get<LeaveAlert[]>('/api/leaves/alerts'), []);
  const leaves = useLoad(() => api.get<Leave[]>('/api/leaves?status=Approved'), []);
  const notices = useLoad(() => api.get<AbsenceNotice[]>('/api/absence-notices?unreadOnly=true'), []);
  const roster = useLoad(() => api.get<WorkRoster>(`/api/work-roster?year=${now.getFullYear()}&month=${now.getMonth() + 1}`), []);

  const todays = term.isArchive ? [] : roster.data?.days.find((d) => d.date === today)?.students ?? [];
  const upcoming = leaves.data?.filter((l) => l.startDate >= today) ?? [];
  return (
    <>
      {(students.error || alerts.error) && <Alert kind="warn">Bazı bilgiler yüklenemedi.</Alert>}
      <div className="tiles">
        <Tile icon="users" label="Aktif öğrenci" value={students.data?.totalCount ?? '–'} hint="Yetki alanınızdaki kayıtlar" to="/ogrenciler" />
        <Tile icon="calendar" label="Bugün çalışan" value={roster.data ? todays.length : '–'} hint={roster.data ? `${todays.filter((s) => s.status === 'Attended').length} geldi` : undefined} tone="green" to="/calisanlar" />
        <Tile icon="mail" label="Yaklaşan izin günü" value={leaves.data ? upcoming.length : '–'} hint="Bugün ve sonrası" tone="amber" to="/izinler" />
        <Tile icon="bell" label="Okunmamış bildirim" value={notices.data ? notices.data.length : '–'} hint="Devamsızlık bildirimleri" tone="red" to="/bildirimler" />
      </div>
      {alerts.data && <NearLimit alerts={alerts.data} to="/izinler" />}
      <LatestAnnouncements />
      {todays.length > 0 && (
        <Section title="Bugün Çalışan Öğrenciler" to="/calisanlar" toLabel="TAKVİM">
          <div className="scroll-x">
            <table className="table compact">
              <thead><tr><th>Öğrenci</th><th>Bölüm</th><th>Durum</th></tr></thead>
              <tbody>
                {todays.slice(0, 10).map((s) => (
                  <tr key={s.studentId}>
                    <td><Link to={`/ogrenciler/${s.studentId}`}>{s.studentName}</Link></td>
                    <td>{s.departmentName}</td>
                    <td><Badge tone={rosterLabels[s.status]?.tone ?? 'gray'}>{rosterLabels[s.status]?.text ?? s.status}</Badge></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Section>
      )}
    </>
  );
}
