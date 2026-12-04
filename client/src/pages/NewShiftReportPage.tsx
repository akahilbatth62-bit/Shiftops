import { useEffect, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api/client';
import { shifts, type ChecklistTask, type ShiftType } from '../api/types';
import { CashSummary } from '../components/CashSummary';
import { ErrorBanner, PageHeader } from '../components/ui';
import { labourPercent } from '../lib/cash';
import { formatPercent, todayIso } from '../lib/format';
import { useApi } from '../lib/useApi';

const DEFAULT_RATE = 17.6;

export function NewShiftReportPage() {
  const navigate = useNavigate();
  const tasks = useApi<ChecklistTask[]>('/checklist-tasks');
  const [businessDate, setBusinessDate] = useState(todayIso());
  const [shift, setShift] = useState<ShiftType>('Close');
  const [f, setF] = useState({ salesTotal: '', cashSales: '', openingFloat: '300', payouts: '0', countedCash: '', labourHours: '', notes: '' });
  const [ticks, setTicks] = useState<Record<number, boolean>>({});
  const [error, setError] = useState<unknown>(null);
  const [saving, setSaving] = useState(false);

  // Opening/Mid shifts show the opening checklist; the closing shift shows the closing one.
  const phase = shift === 'Close' ? 'Closing' : 'Opening';
  const phaseTasks = (tasks.data ?? []).filter((t) => t.phase === phase);
  useEffect(() => setTicks({}), [phase]);

  const n = (v: string) => Number(v) || 0;
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF((s) => ({ ...s, [k]: e.target.value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await api('/shift-reports', {
        method: 'POST',
        body: {
          businessDate, shift,
          salesTotal: n(f.salesTotal), cashSales: n(f.cashSales), openingFloat: n(f.openingFloat), payouts: n(f.payouts),
          countedCash: n(f.countedCash), labourHours: n(f.labourHours), notes: f.notes || null,
          checklist: phaseTasks.map((t) => ({ phase: t.phase, description: t.description, isCompleted: !!ticks[t.id] })),
        },
      });
      navigate('/shift-reports');
    } catch (err) {
      setError(err);
      window.scrollTo({ top: 0 });
    } finally {
      setSaving(false);
    }
  }

  return (
    <>
      <PageHeader title="New shift report" subtitle="Expected cash, over/short and labour cost are recalculated by the server on submit." />
      <ErrorBanner error={error ?? tasks.error} />
      <form onSubmit={submit} className="grid two">
        <section className="card form-grid">
          <h2 className="span-2">Shift</h2>
          <label>Business date<input type="date" value={businessDate} max={todayIso()} onChange={(e) => setBusinessDate(e.target.value)} required /></label>
          <label>Shift<select value={shift} onChange={(e) => setShift(e.target.value as ShiftType)}>{shifts.map((s) => <option key={s}>{s}</option>)}</select></label>
          <h2 className="span-2">Sales & labour</h2>
          <label>Total sales ($)<input type="number" min="0" step="0.01" value={f.salesTotal} onChange={set('salesTotal')} required /></label>
          <label>Labour hours<input type="number" min="0" step="0.25" value={f.labourHours} onChange={set('labourHours')} required /></label>
          <p className="span-2 muted">Labour cost ≈ {formatPercent(labourPercent(n(f.labourHours), DEFAULT_RATE, n(f.salesTotal)))} of sales</p>
          <h2 className="span-2">Cash drawer</h2>
          <label>Opening float ($)<input type="number" min="0" step="0.01" value={f.openingFloat} onChange={set('openingFloat')} /></label>
          <label>Cash sales ($)<input type="number" min="0" step="0.01" value={f.cashSales} onChange={set('cashSales')} required /></label>
          <label>Payouts ($)<input type="number" min="0" step="0.01" value={f.payouts} onChange={set('payouts')} /></label>
          <label>Counted cash ($)<input type="number" min="0" step="0.01" value={f.countedCash} onChange={set('countedCash')} required /></label>
          <div className="span-2">
            <CashSummary openingFloat={n(f.openingFloat)} cashSales={n(f.cashSales)} payouts={n(f.payouts)} countedCash={n(f.countedCash)} />
          </div>
        </section>
        <section className="card">
          <h2>{phase} checklist</h2>
          <ul className="checklist">
            {phaseTasks.map((t) => (
              <li key={t.id}><label>
                <input type="checkbox" checked={!!ticks[t.id]} onChange={(e) => setTicks((s) => ({ ...s, [t.id]: e.target.checked }))} />
                <span>{t.description}</span>
              </label></li>
            ))}
          </ul>
          <label>Notes<textarea rows={4} value={f.notes} onChange={set('notes')} maxLength={1000} /></label>
          <div className="form-actions"><button className="btn btn-primary" disabled={saving}>{saving ? 'Submitting…' : 'Submit report'}</button></div>
        </section>
      </form>
    </>
  );
}
