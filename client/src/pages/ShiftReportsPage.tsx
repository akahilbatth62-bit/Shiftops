import { Fragment, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api/client';
import type { ShiftReport } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { CashBadge, ErrorBanner, Loading, PageHeader, StatusBadge } from '../components/ui';
import { formatDate, formatDateTime, formatMoney, formatPercent } from '../lib/format';
import { useApi } from '../lib/useApi';

export function ShiftReportsPage() {
  const { hasRole } = useAuth();
  const [status, setStatus] = useState('');
  const reports = useApi<ShiftReport[]>(`/shift-reports${status ? `?status=${status}` : ''}`);
  const [openId, setOpenId] = useState<number | null>(null);

  return (
    <>
      <PageHeader title="Shift reports" subtitle="Last 30 days"
        actions={<Link className="btn btn-primary" to="/shift-reports/new">New shift report</Link>} />
      <div className="filters">
        <select value={status} onChange={(e) => setStatus(e.target.value)} aria-label="Status">
          <option value="">All statuses</option><option>Submitted</option><option>Reviewed</option>
        </select>
      </div>
      <ErrorBanner error={reports.error} />
      {reports.loading && !reports.data && <Loading />}
      <section className="card">
        <div className="table-wrap">
          <table>
            <thead>
              <tr><th>Date</th><th>Shift</th><th>Supervisor</th><th className="num">Sales</th><th className="num">Labour</th><th>Cash</th><th className="num">Checklist</th><th>Status</th></tr>
            </thead>
            <tbody>
              {reports.data?.map((r) => (
                <Fragment key={r.id}>
                  <tr className="clickable" onClick={() => setOpenId(openId === r.id ? null : r.id)}>
                    <td>{formatDate(r.businessDate, true)}</td>
                    <td>{r.shift}</td>
                    <td>{r.supervisor}</td>
                    <td className="num">{formatMoney(r.salesTotal)}</td>
                    <td className="num">{formatPercent(r.labourPercent)}</td>
                    <td><CashBadge status={r.cashStatus} overShort={r.overShort} /></td>
                    <td className="num">{r.checklistCompleted}/{r.checklistTotal}</td>
                    <td><StatusBadge tone={r.status === 'Reviewed' ? 'good' : 'info'}>{r.status}</StatusBadge></td>
                  </tr>
                  {openId === r.id && (
                    <tr className="detail-row">
                      <td colSpan={8}><ReportDetail report={r} canReview={hasRole('Manager')} onReviewed={reports.reload} /></td>
                    </tr>
                  )}
                </Fragment>
              ))}
            </tbody>
          </table>
        </div>
      </section>
    </>
  );
}

function ReportDetail({ report: r, canReview, onReviewed }: { report: ShiftReport; canReview: boolean; onReviewed: () => void }) {
  const [comment, setComment] = useState('');
  const [error, setError] = useState<unknown>(null);

  async function review() {
    try {
      await api(`/shift-reports/${r.id}/review`, { method: 'POST', body: { managerComment: comment || null } });
      onReviewed();
    } catch (e) { setError(e); }
  }

  return (
    <div className="report-detail">
      <dl>
        <dt>Total sales</dt><dd>{formatMoney(r.salesTotal)}</dd>
        <dt>Cash sales</dt><dd>{formatMoney(r.cashSales)}</dd>
        <dt>Opening float</dt><dd>{formatMoney(r.openingFloat)}</dd>
        <dt>Payouts</dt><dd>{formatMoney(r.payouts)}</dd>
        <dt>Expected cash</dt><dd>{formatMoney(r.expectedCash)}</dd>
        <dt>Counted cash</dt><dd>{formatMoney(r.countedCash)}</dd>
        <dt>Labour</dt><dd>{r.labourHours} h × {formatMoney(r.hourlyRate)} = {formatMoney(r.labourCost)}</dd>
        <dt>Submitted</dt><dd>{formatDateTime(r.submittedAtUtc)}</dd>
      </dl>
      <ul className="checklist compact">
        {r.checklist.map((c) => <li key={c.id}>{c.isCompleted ? '✓' : '✕'} {c.description}</li>)}
      </ul>
      {r.notes && <p><strong>Notes:</strong> {r.notes}</p>}
      {r.status === 'Reviewed' && <p className="muted">Reviewed by {r.reviewedBy}{r.managerComment ? ` — “${r.managerComment}”` : ''}</p>}
      <ErrorBanner error={error} />
      {canReview && r.status === 'Submitted' && (
        <div className="form-actions">
          <input placeholder="Manager comment (optional)" value={comment} onChange={(e) => setComment(e.target.value)} />
          <button className="btn btn-primary" onClick={review}>Mark reviewed</button>
        </div>
      )}
    </div>
  );
}
