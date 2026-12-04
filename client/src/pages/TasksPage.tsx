import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { ChecklistTask } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { ErrorBanner, Loading, PageHeader } from '../components/ui';
import { useApi } from '../lib/useApi';

/** The crew's task list: today's opening and closing checklist. Ticks are local to this device. */
export function TasksPage() {
  const { user } = useAuth();
  const { data, error, loading } = useApi<ChecklistTask[]>('/checklist-tasks');
  const [done, setDone] = useState<Record<number, boolean>>({});

  const phases = ['Opening', 'Closing'] as const;
  return (
    <>
      <PageHeader title={`Hi ${user?.displayName.split(' ')[0]} 👋`} subtitle="Today's opening and closing tasks"
        actions={<Link className="btn btn-primary" to="/waste">Log waste</Link>} />
      <ErrorBanner error={error} />
      {loading && <Loading />}
      <div className="grid two">
        {data && phases.map((phase) => {
          const tasks = data.filter((t) => t.phase === phase);
          const completed = tasks.filter((t) => done[t.id]).length;
          return (
            <section className="card" key={phase}>
              <h2>{phase} <span className="count">{completed}/{tasks.length}</span></h2>
              <ul className="checklist">
                {tasks.map((t) => (
                  <li key={t.id}>
                    <label>
                      <input type="checkbox" checked={!!done[t.id]} onChange={(e) => setDone((d) => ({ ...d, [t.id]: e.target.checked }))} />
                      <span className={done[t.id] ? 'done' : ''}>{t.description}</span>
                    </label>
                  </li>
                ))}
              </ul>
            </section>
          );
        })}
      </div>
    </>
  );
}
