import { useState } from 'react';
import { api } from '../../api/client';
import type { StudentTask, TaskStatus } from '../../api/types';
import { Alert, Badge, Card, Empty } from '../../components/ui';
import { TaskNotes } from '../../components/TaskNotes';
import { fmtDate, taskStatusLabels, taskTone } from '../../format';
import { useLoad } from '../../useLoad';

const filters: { value: TaskStatus | ''; label: string }[] = [
  { value: '', label: 'Tümü' },
  { value: 'Open', label: 'Açık' },
  { value: 'Completed', label: 'Tamamlandı' },
  { value: 'NotCompleted', label: 'Tamamlanmadı' },
];

export default function TasksPage() {
  const [status, setStatus] = useState<TaskStatus | ''>('');
  const tasks = useLoad(() => api.get<StudentTask[]>(`/api/tasks/me${status ? `?status=${status}` : ''}`), [status]);

  return (
    <Card title="Görevlerim" subtitle="Sorumlu personelinizin veya biriminizin verdiği görevler ve değerlendirme notları.">
      <div className="tabs" style={{ marginBottom: 14 }}>
        {filters.map((f) => (
          <button key={f.value} className={`tab ${status === f.value ? 'active' : ''}`} onClick={() => setStatus(f.value)}>
            {f.label}
          </button>
        ))}
      </div>
      {tasks.error && <Alert>{tasks.error}</Alert>}
      {tasks.data?.length === 0 && <Empty>Görev bulunmuyor.</Empty>}
      <div className="stack">
        {tasks.data?.map((t) => (
          <div key={t.id} className="list-item">
            <div className="row between">
              <strong>{t.title}</strong>
              <div className="row">
                {t.isOverdue && <Badge tone="red">Süresi geçti</Badge>}
                <Badge tone={taskTone[t.status]}>{taskStatusLabels[t.status]}</Badge>
              </div>
            </div>
            <p className="muted small">
              Veren: {t.assignedByName} · Verilme {fmtDate(t.assignedDate)} · Son tarih {fmtDate(t.dueDate)}
            </p>
            {t.description && <p>{t.description}</p>}
            <TaskNotes evaluations={t.evaluations} />
          </div>
        ))}
      </div>
    </Card>
  );
}
