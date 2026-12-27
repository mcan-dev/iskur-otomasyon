import { useState } from 'react';
import { api } from '../../api/client';
import type { Department, WorkPlan } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Alert, Card, Empty, Field, MonthPicker } from '../../components/ui';
import { monthStarted, monthYear } from '../../format';
import { useTermMonth } from '../../auth/TermContext';
import { useLoad } from '../../useLoad';
import { Filters, PlanItem } from './parts';

export default function PlansReviewPage() {
  const { user } = useAuth();
  const termMonth = useTermMonth();
  const [year, setYear] = useState(termMonth.year);
  const [month, setMonth] = useState(termMonth.month);
  const [status, setStatus] = useState('');
  const [departmentId, setDepartmentId] = useState('');

  const departments = useLoad(() => api.get<Department[]>('/api/departments'), []);
  const query = new URLSearchParams({ year: String(year), month: String(month) });
  if (status) query.set('status', status);
  if (departmentId) query.set('departmentId', departmentId);
  const plans = useLoad(() => api.get<WorkPlan[]>(`/api/work-plans?${query}`), [query.toString()]);

  return (
    <Card title="Çalışma planları" subtitle="Planlar onaylanmaz; reddetmediğiniz plan, ayı başlayınca kendiliğinden geçerli olur. Süren ay için öğrenciden notla düzenleme isteyebilir ya da planı düzeltebilirsiniz.">
      <div className="row between" style={{ marginBottom: 12 }}>
        <MonthPicker year={year} month={month} onChange={(y, m) => { setYear(y); setMonth(m); }} />
      </div>
      <Filters>
        <Field label="Durum">
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">Tümü</option>
            <option value="Submitted">{monthStarted(year, month) ? 'Geçerli' : 'Gönderildi'}</option>
            <option value="RevisionRequested">Düzenleme istendi</option>
            <option value="Rejected">Reddedildi</option>
            <option value="Resubmitted">Yeniden gönderildi</option>
            <option value="Draft">Taslak (gönderilmedi)</option>
          </select>
        </Field>
        <Field label="Bölüm">
          <select value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
            <option value="">Tümü</option>
            {departments.data?.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
          </select>
        </Field>
      </Filters>
      {year * 12 + month < new Date().getFullYear() * 12 + new Date().getMonth() + 1 && (
        <Alert kind="info">Geçmiş bir ayı görüntülüyorsunuz. Geçmiş ayların planları yalnızca görüntülenebilir; düzeltme ya da düzenleme isteği yapılamaz.</Alert>
      )}
      {plans.error && <Alert>{plans.error}</Alert>}
      {plans.loading && <p className="muted">Yükleniyor…</p>}
      {plans.data?.length === 0 && <Empty>{monthYear(year, month)} için kriterlere uyan plan yok.{termMonth.label && ` ${termMonth.label} dönemi eylül–haziran arasıdır.`}</Empty>}
      {plans.data && plans.data.length > 0 && <p className="muted small">{plans.data.length} plan</p>}
      <div className="stack">
        {plans.data?.map((p) => <PlanItem key={p.id} plan={p} canReview={user?.role === 'FacultyAdmin'} onChanged={plans.reload} />)}
      </div>
    </Card>
  );
}
