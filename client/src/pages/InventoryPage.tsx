import { useMemo, useState, type FormEvent } from 'react';
import { api } from '../api/client';
import { categories, shifts, type InventoryCount, type InventoryItem, type ItemCategory, type ShiftType } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { ErrorBanner, Loading, PageHeader, StatusBadge } from '../components/ui';
import { formatDate, formatMoney, formatQty } from '../lib/format';
import { useApi } from '../lib/useApi';

export function InventoryPage() {
  const { hasRole } = useAuth();
  const isManager = hasRole('Manager');
  const [category, setCategory] = useState<ItemCategory | ''>('');
  const [lowOnly, setLowOnly] = useState(false);
  const [counting, setCounting] = useState(false);
  const [showAdd, setShowAdd] = useState(false);

  const query = `/inventory/items?${category ? `category=${category}&` : ''}lowStockOnly=${lowOnly}`;
  const items = useApi<InventoryItem[]>(query);
  const counts = useApi<InventoryCount[]>('/inventory/counts');

  const totalValue = useMemo(() => (items.data ?? []).reduce((s, i) => s + i.stockValue, 0), [items.data]);

  return (
    <>
      <PageHeader title="Inventory" subtitle={items.data ? `${items.data.length} items · stock value ${formatMoney(totalValue)}` : undefined}
        actions={
          <>
            {isManager && <button className="btn" onClick={() => setShowAdd((s) => !s)}>{showAdd ? 'Close' : 'Add item'}</button>}
            <button className="btn btn-primary" onClick={() => setCounting((c) => !c)}>{counting ? 'Cancel count' : 'Record count'}</button>
          </>
        } />

      {showAdd && <AddItemForm onDone={() => { setShowAdd(false); void items.reload(); }} />}

      <div className="filters">
        <select value={category} onChange={(e) => setCategory(e.target.value as ItemCategory | '')} aria-label="Category">
          <option value="">All categories</option>
          {categories.map((c) => <option key={c}>{c}</option>)}
        </select>
        <label className="inline"><input type="checkbox" checked={lowOnly} onChange={(e) => setLowOnly(e.target.checked)} /> Below par only</label>
      </div>

      <ErrorBanner error={items.error} />
      {items.loading && !items.data && <Loading />}
      {items.data && (counting
        ? <CountForm items={items.data} onDone={() => { setCounting(false); void items.reload(); void counts.reload(); }} />
        : <ItemTable items={items.data} canDelete={isManager} onChanged={items.reload} />)}

      <section className="card">
        <h2>Recent counts</h2>
        <ErrorBanner error={counts.error} />
        {counts.data && (
          <div className="table-wrap">
            <table>
              <thead><tr><th>Date</th><th>Shift</th><th>Counted by</th><th className="num">Items</th><th className="num">Variance cost</th></tr></thead>
              <tbody>
                {counts.data.slice(0, 7).map((c) => (
                  <tr key={c.id}>
                    <td>{formatDate(c.businessDate, true)}</td><td>{c.shift}</td><td>{c.countedBy}</td>
                    <td className="num">{c.lines.length}</td>
                    <td className={`num ${c.totalVarianceCost < 0 ? 'text-critical' : ''}`}>{formatMoney(c.totalVarianceCost)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  );
}

function ItemTable({ items, canDelete, onChanged }: { items: InventoryItem[]; canDelete: boolean; onChanged: () => void }) {
  const [error, setError] = useState<unknown>(null);
  async function deactivate(item: InventoryItem) {
    if (!confirm(`Deactivate ${item.name}?`)) return;
    try { await api(`/inventory/items/${item.id}`, { method: 'DELETE' }); onChanged(); } catch (e) { setError(e); }
  }
  return (
    <section className="card">
      <ErrorBanner error={error} />
      <div className="table-wrap">
        <table>
          <thead>
            <tr><th>Item</th><th>Category</th><th className="num">On hand</th><th className="num">Par</th><th>Unit</th><th className="num">Unit cost</th><th>Status</th>{canDelete && <th />}</tr>
          </thead>
          <tbody>
            {items.map((i) => (
              <tr key={i.id}>
                <td><strong>{i.name}</strong></td>
                <td>{i.category}</td>
                <td className="num">{formatQty(i.currentCount)}</td>
                <td className="num">{formatQty(i.parLevel)}</td>
                <td className="muted">{i.unit}</td>
                <td className="num">{formatMoney(i.unitCost)}</td>
                <td>{i.isLowStock ? <StatusBadge tone="warning">Below par</StatusBadge> : <StatusBadge tone="good">OK</StatusBadge>}</td>
                {canDelete && <td><button className="btn btn-ghost btn-sm" onClick={() => deactivate(i)}>Deactivate</button></td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

function CountForm({ items, onDone }: { items: InventoryItem[]; onDone: () => void }) {
  const [shift, setShift] = useState<ShiftType>('Close');
  const [values, setValues] = useState<Record<number, string>>({});
  const [error, setError] = useState<unknown>(null);
  const [saving, setSaving] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    // Only items the supervisor actually counted are sent; blanks are skipped.
    const lines = Object.entries(values)
      .filter(([, v]) => v.trim() !== '')
      .map(([id, v]) => ({ inventoryItemId: Number(id), countedQuantity: Number(v) }));
    if (lines.length === 0) { setError(new Error('Enter at least one counted quantity.')); return; }
    setSaving(true);
    try {
      await api('/inventory/counts', { method: 'POST', body: { shift, lines } });
      onDone();
    } catch (err) { setError(err); } finally { setSaving(false); }
  }

  return (
    <form className="card" onSubmit={submit}>
      <div className="card-header">
        <h2>Stock count</h2>
        <select value={shift} onChange={(e) => setShift(e.target.value as ShiftType)} aria-label="Shift">
          {shifts.map((s) => <option key={s}>{s}</option>)}
        </select>
      </div>
      <ErrorBanner error={error} />
      <div className="table-wrap">
        <table>
          <thead><tr><th>Item</th><th className="num">System</th><th>Counted</th><th className="num">Variance</th></tr></thead>
          <tbody>
            {items.map((i) => {
              const v = values[i.id];
              const variance = v !== undefined && v !== '' ? Number(v) - i.currentCount : null;
              return (
                <tr key={i.id}>
                  <td>{i.name} <span className="muted small">({i.unit})</span></td>
                  <td className="num">{formatQty(i.currentCount)}</td>
                  <td><input className="qty" type="number" min="0" step="any" value={v ?? ''} aria-label={`Counted ${i.name}`}
                    onChange={(e) => setValues((s) => ({ ...s, [i.id]: e.target.value }))} /></td>
                  <td className={`num ${variance !== null && variance < 0 ? 'text-critical' : ''}`}>{variance === null ? '—' : formatQty(variance)}</td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
      <div className="form-actions"><button className="btn btn-primary" disabled={saving}>Submit count</button></div>
    </form>
  );
}

function AddItemForm({ onDone }: { onDone: () => void }) {
  const [form, setForm] = useState({ name: '', category: 'Buns' as ItemCategory, unit: '', parLevel: '', currentCount: '0', unitCost: '', caseSize: '1' });
  const [error, setError] = useState<unknown>(null);
  const set = (k: keyof typeof form) => (e: { target: { value: string } }) => setForm((f) => ({ ...f, [k]: e.target.value }));

  async function submit(e: FormEvent) {
    e.preventDefault();
    try {
      await api('/inventory/items', {
        method: 'POST',
        body: { ...form, parLevel: Number(form.parLevel), currentCount: Number(form.currentCount), unitCost: Number(form.unitCost), caseSize: Number(form.caseSize) },
      });
      onDone();
    } catch (err) { setError(err); }
  }

  return (
    <form className="card form-grid" onSubmit={submit}>
      <ErrorBanner error={error} />
      <label>Name<input value={form.name} onChange={set('name')} required /></label>
      <label>Category<select value={form.category} onChange={set('category')}>{categories.map((c) => <option key={c}>{c}</option>)}</select></label>
      <label>Unit<input value={form.unit} onChange={set('unit')} placeholder="each, kg, sleeve…" required /></label>
      <label>Par level<input type="number" min="0" step="any" value={form.parLevel} onChange={set('parLevel')} required /></label>
      <label>On hand<input type="number" min="0" step="any" value={form.currentCount} onChange={set('currentCount')} /></label>
      <label>Unit cost ($)<input type="number" min="0" step="0.01" value={form.unitCost} onChange={set('unitCost')} required /></label>
      <label>Case size<input type="number" min="1" step="any" value={form.caseSize} onChange={set('caseSize')} /></label>
      <div className="form-actions"><button className="btn btn-primary">Save item</button></div>
    </form>
  );
}
