import type { ReactNode } from 'react';
import type { CashStatus } from '../api/types';
import { formatMoney } from '../lib/format';

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <div className="page-header">
      <div>
        <h1>{title}</h1>
        {subtitle && <p className="muted">{subtitle}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </div>
  );
}

export function StatTile({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="card stat">
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {hint && <div className="stat-hint">{hint}</div>}
    </div>
  );
}

export function ErrorBanner({ error }: { error: unknown }) {
  if (!error) return null;
  const message = error instanceof Error ? error.message : String(error);
  return <div className="alert alert-error" role="alert">{message}</div>;
}

export function Loading() {
  return <p className="muted" aria-busy="true">Loading…</p>;
}

/** Status is never shown by colour alone: every badge has an icon and a word. */
export function StatusBadge({ tone, children }: { tone: 'good' | 'warning' | 'critical' | 'neutral' | 'info'; children: ReactNode }) {
  const icon = { good: '✓', warning: '!', critical: '✕', neutral: '•', info: '•' }[tone];
  return (
    <span className={`badge badge-${tone}`}>
      <span aria-hidden="true">{icon}</span> {children}
    </span>
  );
}

export function CashBadge({ status, overShort }: { status: CashStatus; overShort: number }) {
  const tone = status === 'Balanced' ? 'good' : status === 'Short' ? 'critical' : 'warning';
  const sign = overShort > 0 ? '+' : '';
  return <StatusBadge tone={tone}>{status} {sign}{formatMoney(overShort)}</StatusBadge>;
}
