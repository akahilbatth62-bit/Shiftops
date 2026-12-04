import { reconcileCash } from '../lib/cash';
import { formatMoney } from '../lib/format';
import { CashBadge } from './ui';

/** Live "expected vs counted" box shown while a supervisor fills in the shift report. */
export function CashSummary(props: { openingFloat: number; cashSales: number; payouts: number; countedCash: number; tolerance?: number }) {
  const r = reconcileCash(props.openingFloat, props.cashSales, props.payouts, props.countedCash, props.tolerance);
  return (
    <div className="cash-summary" aria-live="polite">
      <div><span className="muted">Expected in drawer</span><strong data-testid="expected-cash">{formatMoney(r.expectedCash)}</strong></div>
      <div><span className="muted">Counted</span><strong>{formatMoney(props.countedCash)}</strong></div>
      <div><span className="muted">Over / short</span><CashBadge status={r.status} overShort={r.overShort} /></div>
    </div>
  );
}
