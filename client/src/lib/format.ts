const money = new Intl.NumberFormat('en-CA', { style: 'currency', currency: 'CAD' });
const money0 = new Intl.NumberFormat('en-CA', { style: 'currency', currency: 'CAD', maximumFractionDigits: 0 });

export const formatMoney = (n: number) => money.format(n);
export const formatMoneyShort = (n: number) => money0.format(n);
export const formatPercent = (n: number) => `${n.toFixed(1)}%`;
export const formatQty = (n: number) => (Number.isInteger(n) ? n.toString() : n.toFixed(1));

/** "2026-12-04" -> "Dec 4" without time-zone surprises (DateOnly has no time). */
export function formatDate(iso: string, withWeekday = false): string {
  const [y, m, d] = iso.split('-').map(Number);
  const date = new Date(y, m - 1, d);
  return date.toLocaleDateString('en-CA', { month: 'short', day: 'numeric', ...(withWeekday ? { weekday: 'short' } : {}) });
}

export const formatDateTime = (iso: string) =>
  new Date(iso).toLocaleString('en-CA', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });

/** Today's date (local) as yyyy-mm-dd, for date inputs. */
export function todayIso(): string {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export const reasonLabel = (r: string) => (r === 'CustomerReturn' ? 'Customer return' : r);

/** Local date N days ago as yyyy-mm-dd. */
export function daysAgoIso(days: number): string {
  const d = new Date();
  d.setDate(d.getDate() - days);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
