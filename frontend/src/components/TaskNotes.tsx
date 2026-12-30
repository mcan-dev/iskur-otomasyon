import type { TaskEvaluation } from '../api/types';
import { fmtDateTime, taskStatusLabels } from '../format';

/** Görevin değerlendirme notları; doğrudan görevin altında gösterilir. */
export function TaskNotes({ evaluations }: { evaluations: TaskEvaluation[] }) {
  if (evaluations.length === 0) return null;
  return (
    <div className="task-notes">
      <strong className="small">{evaluations.length > 1 ? 'Değerlendirme notları' : 'Değerlendirme notu'}</strong>
      {evaluations.map((e) => (
        <div key={e.id} className="task-note">
          {e.note ? <p>{e.note}</p> : <p className="muted">Not yazılmadı, yalnızca durum değiştirildi.</p>}
          <p className="muted small">
            {e.authorName} · {fmtDateTime(e.createdAt)}
            {e.newStatus && ` · ${taskStatusLabels[e.newStatus]} olarak işaretlendi`}
          </p>
        </div>
      ))}
    </div>
  );
}
