import { useState } from 'react';
import { Link } from 'react-router-dom';
import type { Dashboard } from '../api/types';
import { LabourChart, SalesChart, WasteChart } from '../components/Charts';
import { LowStockList } from '../components/LowStockList';
import { ErrorBanner, Loading, PageHeader, StatTile, StatusBadge } from '../components/ui';
import { formatDate, formatMoney, formatPercent } from '../lib/format';
import { useApi } from '../lib/useApi';

export function DashboardPage() {
  const [days, setDays] = useState<7 | 30>(7);
  const { data, error, loading } = useApi<Dashboard>(`/dashboard?days=${days}`);

  return (
    <>
      <PageHeader
        title="Dashboard"
        subtitle={data ? `${data.storeName} · ${formatDate(data.today.date, true)}` : undefined}
        actions={
          <div className="segmented" role="group" aria-label="Period">
            {[7, 30].map((d) => (
              <button key={d} className={days === d ? 'active' : ''} onClick={() => setDays(d as 7 | 30)}>
                Last {d} days
              </button>
            ))}
          </div>
        }
      />
      <ErrorBanner error={error} />
      {loading && !data && <Loading />}
      {data && (
        <>
          <section className="grid stats">
            <StatTile label="Today's sales" value={formatMoney(data.today.sales)} hint={`${data.today.shiftReportsSubmitted} shift report(s) in`} />
            <StatTile label="Labour % today" value={formatPercent(data.today.labourPercent)} hint={`${formatMoney(data.today.labourCost)} labour`} />
            <StatTile label="Waste % today" value={formatPercent(data.today.wastePercent)} hint={`${formatMoney(data.today.wasteCost)} wasted`} />
            <StatTile label={`${days}-day sales`} value={formatMoney(data.period.sales)}
              hint={`Labour ${formatPercent(data.period.labourPercent)} · Waste ${formatPercent(data.period.wastePercent)}`} />
          </section>

          <section className="grid two">
            <div className="card">
              <h2>Daily sales</h2>
              <SalesChart data={data.daily} />
            </div>
            <div className="card">
              <h2>Labour % of sales</h2>
              <LabourChart data={data.daily} />
            </div>
            <div className="card">
              <h2>Waste cost</h2>
              <WasteChart data={data.daily} />
            </div>
            <div className="card">
              <h2>Low stock <span className="count">{data.lowStock.length}</span></h2>
              <LowStockList items={data.lowStock} />
            </div>
          </section>

          <section className="card">
            <div className="card-header">
              <h2>Recent shift reports</h2>
              <Link to="/shift-reports">View all →</Link>
            </div>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr><th>Date</th><th>Shift</th><th>Supervisor</th><th className="num">Sales</th><th className="num">Labour %</th><th className="num">Over/short</th><th>Status</th></tr>
                </thead>
                <tbody>
                  {data.recentShiftReports.map((r) => (
                    <tr key={r.id}>
                      <td>{formatDate(r.businessDate, true)}</td>
                      <td>{r.shift}</td>
                      <td>{r.supervisor}</td>
                      <td className="num">{formatMoney(r.salesTotal)}</td>
                      <td className="num">{formatPercent(r.labourPercent)}</td>
                      <td className={`num ${Math.abs(r.overShort) > 5 ? 'text-critical' : ''}`}>{formatMoney(r.overShort)}</td>
                      <td><StatusBadge tone={r.status === 'Reviewed' ? 'good' : 'info'}>{r.status}</StatusBadge></td>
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
