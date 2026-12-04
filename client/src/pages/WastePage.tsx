import { useState, type FormEvent } from 'react';
import { api } from '../api/client';
import { shifts, wasteReasons, type InventoryItem, type ShiftType, type WasteEntry, type WasteReason, type WasteSummary } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { WasteChart } from '../components/Charts';
import { ErrorBanner, PageHeader, StatTile } from '../components/ui';
import { daysAgoIso, formatDate, formatDateTime, formatMoney, formatQty, reasonLabel } from '../lib/format';
import { useApi } from '../lib/useApi';

export function WastePage() {
  const { hasRole } = useAuth();
  const canViewReports = hasRole('Manager', 'Supervisor');
  const [range, setRange] = useState<7 | 30>(7);
  const fromIso = daysAgoIso(range - 1);

  const summary = useApi<WasteSummary>(canViewReports ? `/waste/summary?from=${fromIso}` : null);
  const entries = useApi<WasteEntry[]>(canViewReports ? '/waste' : null);
  const [lastLogged, setLastLogged] = useState<WasteEntry | null>(null);

  const onLogged = (e: WasteEntry) => { setLastLogged(e); void summary.reload(); void entries.reload(); };

  return (
    <>
      <PageHeader title="Waste log" subtitle="Log anything thrown away. Cost is calculated automatically." />
      <WasteForm onLogged={onLogged} />
      {lastLogged && (
        <div className="alert alert-success" role="status">
          Logged {formatQty(lastLogged.quantity)} {lastLogged.unit} {lastLogged.itemName} — {formatMoney(lastLogged.totalCost)}
        </div>
      )}

      {canViewReports && (
        <>
          <div className="segmented" role="group" aria-label="Range">
            {[7, 30].map((d) => (
              <button key={d} className={range === d ? 'active' : ''} onClick={() => setRange(d as 7 | 30)}>Last {d} days</button>
            ))}
          </div>
          <ErrorBanner error={summary.error} />
          {summary.data && (
            <>
              <section className="grid stats">
                <StatTile label="Total waste" value={formatMoney(summary.data.totalCost)} hint={`${summary.data.totalEntries} entries`} />
                <StatTile label="Daily average" value={formatMoney(summary.data.totalCost / summary.data.daily.length)} />
                <StatTile label="Top reason" value={summary.data.byReason[0] ? reasonLabel(summary.data.byReason[0].reason) : '—'}
                  hint={summary.data.byReason[0] ? formatMoney(summary.data.byReason[0].totalCost) : undefined} />
              </section>
              <section className="grid two">
                <div className="card">
                  <h2>Waste cost by day</h2>
                  <WasteChart data={summary.data.daily.map((d) => ({ date: d.date, wasteCost: d.totalCost }))} />
                </div>
                <div className="card">
                  <h2>Top wasted items</h2>
                  <table>
                    <thead><tr><th>Item</th><th className="num">Qty</th><th className="num">Cost</th></tr></thead>
                    <tbody>
                      {summary.data.topItems.map((t) => (
                        <tr key={t.inventoryItemId}><td>{t.itemName}</td><td className="num">{formatQty(t.quantity)}</td><td className="num">{formatMoney(t.totalCost)}</td></tr>
                      ))}
                    </tbody>
                  </table>
                  <h3>Weekly totals</h3>
                  <table>
                    <tbody>
                      {summary.data.weekly.map((w) => (
                        <tr key={w.weekStart}><td>Week of {formatDate(w.weekStart)}</td><td className="num">{formatMoney(w.totalCost)}</td></tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </section>
            </>
          )}
          <section className="card">
            <h2>Recent entries</h2>
            <div className="table-wrap">
              <table>
                <thead><tr><th>When</th><th>Item</th><th className="num">Qty</th><th>Reason</th><th>Shift</th><th>By</th><th className="num">Cost</th></tr></thead>
                <tbody>
                  {(entries.data ?? []).slice(0, 25).map((e) => (
                    <tr key={e.id}>
                      <td>{formatDateTime(e.createdAtUtc)}</td><td>{e.itemName}</td><td className="num">{formatQty(e.quantity)}</td>
                      <td>{reasonLabel(e.reason)}</td><td>{e.shift}</td><td>{e.loggedBy}</td><td className="num">{formatMoney(e.totalCost)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </>
      )}
    </>
  );
}

function WasteForm({ onLogged }: { onLogged: (e: WasteEntry) => void }) {
  const items = useApi<InventoryItem[]>('/inventory/items');
  const [itemId, setItemId] = useState('');
  const [quantity, setQuantity] = useState('');
  const [reason, setReason] = useState<WasteReason>('Expired');
  const [shift, setShift] = useState<ShiftType>('Open');
  const [notes, setNotes] = useState('');
  const [error, setError] = useState<unknown>(null);
  const [saving, setSaving] = useState(false);

  const item = items.data?.find((i) => i.id === Number(itemId));
  const estimate = item && quantity ? item.unitCost * Number(quantity) : null;

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setSaving(true);
    try {
      const entry = await api<WasteEntry>('/waste', {
        method: 'POST',
        body: { inventoryItemId: Number(itemId), quantity: Number(quantity), reason, shift, notes: notes || null },
      });
      setQuantity(''); setNotes('');
      onLogged(entry);
    } catch (err) { setError(err); } finally { setSaving(false); }
  }

  return (
    <form className="card form-grid" onSubmit={submit} aria-label="Log waste">
      <ErrorBanner error={error ?? items.error} />
      <label>Item
        <select value={itemId} onChange={(e) => setItemId(e.target.value)} required>
          <option value="">Choose an item…</option>
          {items.data?.map((i) => <option key={i.id} value={i.id}>{i.name} ({i.unit})</option>)}
        </select>
      </label>
      <label>Quantity<input type="number" min="0" step="any" value={quantity} onChange={(e) => setQuantity(e.target.value)} required /></label>
      <label>Reason
        <select value={reason} onChange={(e) => setReason(e.target.value as WasteReason)}>
          {wasteReasons.map((r) => <option key={r} value={r}>{reasonLabel(r)}</option>)}
        </select>
      </label>
      <label>Shift
        <select value={shift} onChange={(e) => setShift(e.target.value as ShiftType)}>{shifts.map((s) => <option key={s}>{s}</option>)}</select>
      </label>
      <label className="span-2">Notes<input value={notes} onChange={(e) => setNotes(e.target.value)} maxLength={500} /></label>
      <div className="form-actions">
        {estimate !== null && <span className="muted">≈ {formatMoney(estimate)}</span>}
        <button className="btn btn-primary" disabled={saving}>Log waste</button>
      </div>
    </form>
  );
}
