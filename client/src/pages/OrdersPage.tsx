import { useEffect, useState } from 'react';
import { api } from '../api/client';
import type { OrderStatus, SupplyOrder } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { ErrorBanner, Loading, PageHeader, StatusBadge } from '../components/ui';
import { formatDateTime, formatMoney, formatQty } from '../lib/format';
import { useApi } from '../lib/useApi';

const tone = (s: OrderStatus) => (s === 'Received' ? 'good' : s === 'Submitted' ? 'info' : 'neutral');

export function OrdersPage() {
  const { hasRole } = useAuth();
  const isManager = hasRole('Manager');
  const orders = useApi<SupplyOrder[]>('/orders');
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [error, setError] = useState<unknown>(null);

  const selected = orders.data?.find((o) => o.id === selectedId) ?? null;

  async function suggest() {
    setError(null);
    try {
      const draft = await api<SupplyOrder>('/orders/suggest', { method: 'POST' });
      await orders.reload();
      setSelectedId(draft.id);
    } catch (e) { setError(e); }
  }

  return (
    <>
      <PageHeader title="Supply orders" subtitle="Suggested quantities = par − on hand − already on order, rounded up to full cases."
        actions={isManager && <button className="btn btn-primary" onClick={suggest}>Generate suggested order</button>} />
      <ErrorBanner error={error ?? orders.error} />
      {orders.loading && !orders.data && <Loading />}

      <div className="grid orders-layout">
        <section className="card">
          <h2>Order history</h2>
          <ul className="order-list">
            {orders.data?.map((o) => (
              <li key={o.id}>
                <button className={o.id === selectedId ? 'active' : ''} onClick={() => setSelectedId(o.id)}>
                  <span><strong>#{o.id}</strong> · {formatDateTime(o.createdAtUtc)}</span>
                  <span className="muted small">{o.lineCount} lines · {formatMoney(o.total)}</span>
                  <StatusBadge tone={tone(o.status)}>{o.status}</StatusBadge>
                </button>
              </li>
            ))}
          </ul>
        </section>
        {selected ? <OrderDetail key={selected.id + selected.status} order={selected} isManager={isManager} onChanged={orders.reload} />
          : <section className="card muted">Select an order to see its lines.</section>}
      </div>
    </>
  );
}

function OrderDetail({ order, isManager, onChanged }: { order: SupplyOrder; isManager: boolean; onChanged: () => Promise<void> }) {
  const editable = isManager && order.status === 'Draft';
  const [qty, setQty] = useState<Record<number, string>>({});
  const [received, setReceived] = useState<Record<number, string>>({});
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    setQty(Object.fromEntries(order.lines.map((l) => [l.inventoryItemId, String(l.quantity)])));
    setReceived(Object.fromEntries(order.lines.map((l) => [l.inventoryItemId, String(l.quantity)])));
  }, [order]);

  const draftTotal = order.lines.reduce((s, l) => s + Number(qty[l.inventoryItemId] ?? l.quantity) * l.unitCost, 0);

  async function run(fn: () => Promise<unknown>) {
    setBusy(true); setError(null);
    try { await fn(); await onChanged(); } catch (e) { setError(e); } finally { setBusy(false); }
  }

  const save = () => run(() => api(`/orders/${order.id}`, {
    method: 'PUT',
    body: { lines: order.lines.map((l) => ({ inventoryItemId: l.inventoryItemId, quantity: Number(qty[l.inventoryItemId] || 0) })) },
  }));
  const submit = () => run(async () => { await save(); await api(`/orders/${order.id}/submit`, { method: 'POST' }); });
  const receive = () => run(() => api(`/orders/${order.id}/receive`, {
    method: 'POST',
    body: { lines: order.lines.map((l) => ({ inventoryItemId: l.inventoryItemId, receivedQuantity: Number(received[l.inventoryItemId] || 0) })) },
  }));
  const remove = () => run(() => api(`/orders/${order.id}`, { method: 'DELETE' }));

  return (
    <section className="card">
      <div className="card-header">
        <h2>Order #{order.id} <StatusBadge tone={tone(order.status)}>{order.status}</StatusBadge></h2>
        <strong>{formatMoney(editable ? draftTotal : order.total)}</strong>
      </div>
      {order.notes && <p className="muted">{order.notes}</p>}
      <ErrorBanner error={error} />
      <div className="table-wrap">
        <table>
          <thead>
            <tr><th>Item</th><th className="num">On hand / par</th><th className="num">Case</th><th className="num">Suggested</th><th className="num">Order qty</th>
              {order.status !== 'Draft' && <th className="num">Received</th>}<th className="num">Line total</th></tr>
          </thead>
          <tbody>
            {order.lines.map((l) => (
              <tr key={l.id}>
                <td>{l.itemName} <span className="muted small">({l.unit})</span></td>
                <td className="num">{formatQty(l.currentCount)} / {formatQty(l.parLevel)}</td>
                <td className="num">{formatQty(l.caseSize)}</td>
                <td className="num">{formatQty(l.suggestedQuantity)}</td>
                <td className="num">
                  {editable
                    ? <input className="qty" type="number" min="0" step={l.caseSize} value={qty[l.inventoryItemId] ?? ''} aria-label={`Quantity ${l.itemName}`}
                        onChange={(e) => setQty((s) => ({ ...s, [l.inventoryItemId]: e.target.value }))} />
                    : formatQty(l.quantity)}
                </td>
                {order.status === 'Submitted' && (
                  <td className="num"><input className="qty" type="number" min="0" step="any" value={received[l.inventoryItemId] ?? ''} aria-label={`Received ${l.itemName}`}
                    onChange={(e) => setReceived((s) => ({ ...s, [l.inventoryItemId]: e.target.value }))} /></td>
                )}
                {order.status === 'Received' && <td className="num">{formatQty(l.receivedQuantity ?? 0)}</td>}
                <td className="num">{formatMoney(editable ? Number(qty[l.inventoryItemId] || 0) * l.unitCost : l.lineTotal)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="form-actions">
        {editable && (
          <>
            <button className="btn btn-ghost" onClick={remove} disabled={busy}>Delete draft</button>
            <button className="btn" onClick={save} disabled={busy}>Save changes</button>
            <button className="btn btn-primary" onClick={submit} disabled={busy}>Submit to supplier</button>
          </>
        )}
        {order.status === 'Submitted' && <button className="btn btn-primary" onClick={receive} disabled={busy}>Receive delivery</button>}
      </div>
    </section>
  );
}
