import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../../api/client';
import type { Absence, Leave, LeaveAlert } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { useTermMonth } from '../../auth/TermContext';
import { Alert, Card, Empty, Field } from '../../components/ui';
import { monthName } from '../../format';
import { useLoad } from '../../useLoad';
import { AbsenceTable, Filters, LeaveTable } from './parts';

type Tab = 'leaves' | 'absences' | 'alerts';

export default function LeavesStaffPage() {
  const { user } = useAuth();
  const [tab, setTab] = useState<Tab>('leaves');
  const term = useTermMonth();

  return (
    <div className="stack">
      <div className="row between">
        <div className="tabs">
          <button className={`tab ${tab === 'leaves' ? 'active' : ''}`} onClick={() => setTab('leaves')}>İzinler</button>
          <button className={`tab ${tab === 'absences' ? 'active' : ''}`} onClick={() => setTab('absences')}>Devamsızlıklar</button>
          <button className={`tab ${tab === 'alerts' ? 'active' : ''}`} onClick={() => setTab('alerts')}>Sınıra yaklaşanlar</button>
        </div>
        {term.label && <span className="muted small">{term.label} dönemi</span>}
      </div>
      {tab === 'leaves' && <Leaves canCancel={user?.role === 'FacultyAdmin'} />}
      {tab === 'absences' && <Absences canRevoke={user?.role === 'FacultyAdmin'} />}
      {tab === 'alerts' && <Alerts />}
    </div>
  );
}

function Leaves({ canCancel }: { canCancel: boolean }) {
  const term = useTermMonth();
  const [status, setStatus] = useState('Approved');
  const [month, setMonth] = useState('');
  // Liste seçili dönemle sınırlıdır; ay seçilirse o ayın dönem içindeki yılı gönderilir.
  const query = new URLSearchParams();
  if (status) query.set('status', status);
  if (month) {
    query.set('year', String(term.yearOfMonth(Number(month))));
    query.set('month', month);
  }
  const leaves = useLoad(() => api.get<Leave[]>(`/api/leaves?${query}`), [query.toString()]);
  return (
    <Card
      title="Öğrenci izinleri"
      subtitle="İzinler öğrenci tarafından çalışma günlerinden seçilir ve onay beklemeden geçerli olur. Fakülte sekreteri gerekirse iptal eder."
    >
      <Filters>
        <Field label="Durum">
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">Tümü</option>
            <option value="Approved">Geçerli</option>
            <option value="Cancelled">İptal edilen</option>
          </select>
        </Field>
        <Field label="Ay">
          <select value={month} onChange={(e) => setMonth(e.target.value)}>
            <option value="">Tüm dönem</option>
            {[9, 10, 11, 12, 1, 2, 3, 4, 5, 6, 7, 8].map((m) => (
              <option key={m} value={m}>{monthName(m)} {term.yearOfMonth(m)}</option>
            ))}
          </select>
        </Field>
      </Filters>
      {leaves.error && <Alert>{leaves.error}</Alert>}
      {leaves.data && <LeaveTable leaves={leaves.data} canCancel={canCancel} onChanged={leaves.reload} />}
    </Card>
  );
}

function Absences({ canRevoke }: { canRevoke: boolean }) {
  const absences = useLoad(() => api.get<Absence[]>('/api/absences'), []);
  return (
    <Card title="Devamsızlık kayıtları">
      {absences.error && <Alert>{absences.error}</Alert>}
      {absences.data && <AbsenceTable absences={absences.data} canRevoke={canRevoke} onChanged={absences.reload} />}
    </Card>
  );
}

function Alerts() {
  const navigate = useNavigate();
  const alerts = useLoad(() => api.get<LeaveAlert[]>('/api/leaves/alerts'), []);
  return (
    <Card title="İzin hakkına yaklaşan / hakkı aşan öğrenciler">
      {alerts.error && <Alert>{alerts.error}</Alert>}
      {alerts.data?.length === 0 && <Empty>Sınıra yaklaşan öğrenci yok.</Empty>}
      {alerts.data && alerts.data.length > 0 && (
        <table className="table">
          <thead><tr><th>Öğrenci</th><th>Bölüm</th><th>Kalan izin</th><th>Kullanılan</th><th>Uyarı</th></tr></thead>
          <tbody>
            {alerts.data.map((a) => (
              <tr key={a.studentId} className="link-row" onClick={() => navigate(`/ogrenciler/${a.studentId}`)}>
                <td>{a.studentName}</td>
                <td>{a.departmentName}</td>
                <td>{Math.max(0, a.balance.remaining)} gün</td>
                <td>{a.balance.used} / {a.balance.limit} gün</td>
                <td>{a.balance.warnings.map((w) => w.message).join(' ')}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </Card>
  );
}
