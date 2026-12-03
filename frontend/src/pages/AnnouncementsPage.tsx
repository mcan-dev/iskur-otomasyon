import { api } from '../api/client';
import type { Announcement } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { useTerm } from '../auth/TermContext';
import { AnnouncementForm, AnnouncementList } from '../components/Announcements';
import { Alert, Card } from '../components/ui';
import { useLoad } from '../useLoad';

/** Duyurular: sekreter yayımlar ve yayımladıklarını görür; diğer roller kendilerine ulaşan duyuruları görür. */
export default function AnnouncementsPage() {
  const { user } = useAuth();
  const isAdmin = user?.role === 'FacultyAdmin';
  return isAdmin ? <AdminAnnouncements /> : <MyAnnouncements />;
}

function AdminAnnouncements() {
  const term = useTerm();
  const list = useLoad(() => api.get<Announcement[]>('/api/announcements'), []);
  return (
    <div className="two-col">
      <Card title="Yayımlanan duyurular" subtitle={term.selected ? `${term.selected.label} dönemi` : undefined}>
        {list.error && <Alert>{list.error}</Alert>}
        {list.data && <AnnouncementList items={list.data} showMeta empty="Bu dönemde henüz duyuru yayımlanmadı." />}
      </Card>
      <Card title="Yeni duyuru" subtitle="Duyuru seçilen kişilerin bildirim kutusuna düşer ve ana sayfalarında görünür.">
        {term.isArchive ? <Alert kind="info">Geçmiş dönemde duyuru yayımlanamaz.</Alert> : <AnnouncementForm onPublished={list.reload} />}
      </Card>
    </div>
  );
}

function MyAnnouncements() {
  const list = useLoad(() => api.get<Announcement[]>('/api/announcements/me'), []);
  return (
    <Card title="Duyurular" subtitle="Fakülte sekreterliğinin size ulaştırdığı duyurular.">
      {list.error && <Alert>{list.error}</Alert>}
      {list.data && <AnnouncementList items={list.data} empty="Size ulaşan bir duyuru yok." />}
    </Card>
  );
}
