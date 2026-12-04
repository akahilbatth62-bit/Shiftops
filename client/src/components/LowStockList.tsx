import type { LowStockItem } from '../api/types';
import { formatQty } from '../lib/format';
import { StatusBadge } from './ui';

/** Low-stock alert list. Items under 25% of par are "critical", the rest "low". */
export function LowStockList({ items }: { items: LowStockItem[] }) {
  if (items.length === 0) return <p className="muted">Everything is at or above par. 🎉</p>;

  return (
    <ul className="lowstock">
      {items.map((i) => {
        const pct = i.parLevel > 0 ? i.currentCount / i.parLevel : 0;
        const critical = pct < 0.25;
        return (
          <li key={i.id}>
            <div>
              <strong>{i.name}</strong>
              <div className="muted small">
                {formatQty(i.currentCount)} / {formatQty(i.parLevel)} {i.unit} · short {formatQty(i.shortfall)}
              </div>
              <div className="meter" aria-hidden="true">
                <span style={{ width: `${Math.min(100, pct * 100)}%` }} className={critical ? 'meter-critical' : 'meter-warning'} />
              </div>
            </div>
            <StatusBadge tone={critical ? 'critical' : 'warning'}>{critical ? 'Critical' : 'Low'}</StatusBadge>
          </li>
        );
      })}
    </ul>
  );
}
