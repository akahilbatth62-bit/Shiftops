import { Bar, BarChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import type { DailyMetric } from '../api/types';
import { formatDate, formatMoney, formatMoneyShort, formatPercent } from '../lib/format';

// One series per chart, so no legend is needed: the card title names the series.
// Labour % and waste $ are different scales, so they get separate charts (never a dual axis).
const ink = { grid: '#e7e7e7', axis: '#666666' };
const series = { sales: '#257de0', labour: '#f47230', waste: '#00b894' };

const axisProps = { stroke: ink.axis, fontSize: 12, tickLine: false, axisLine: false } as const;

function tickDate(days: number) {
  return (d: string) => formatDate(d, days <= 7);
}

export function SalesChart({ data }: { data: DailyMetric[] }) {
  return (
    <ResponsiveContainer width="100%" height={240}>
      <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap={2}>
        <CartesianGrid vertical={false} stroke={ink.grid} />
        <XAxis dataKey="date" tickFormatter={tickDate(data.length)} {...axisProps} minTickGap={12} />
        <YAxis tickFormatter={formatMoneyShort} width={64} {...axisProps} />
        <Tooltip formatter={(v) => [formatMoney(Number(v)), 'Sales']} labelFormatter={(d) => formatDate(String(d), true)} cursor={{ fill: '#f2f2f2' }} />
        <Bar isAnimationActive={false} dataKey="sales" fill={series.sales} radius={[4, 4, 0, 0]} maxBarSize={36} />
      </BarChart>
    </ResponsiveContainer>
  );
}

export function LabourChart({ data }: { data: DailyMetric[] }) {
  const withSales = data.filter((d) => d.sales > 0);
  return (
    <ResponsiveContainer width="100%" height={240}>
      <LineChart data={withSales} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
        <CartesianGrid vertical={false} stroke={ink.grid} />
        <XAxis dataKey="date" tickFormatter={tickDate(data.length)} {...axisProps} minTickGap={12} />
        <YAxis tickFormatter={(v) => `${v}%`} width={44} domain={[0, 40]} ticks={[0, 10, 20, 30, 40]} {...axisProps} />
        <Tooltip formatter={(v) => [formatPercent(Number(v)), 'Labour % of sales']} labelFormatter={(d) => formatDate(String(d), true)} />
        <Line isAnimationActive={false} type="monotone" dataKey="labourPercent" stroke={series.labour} strokeWidth={2} dot={data.length <= 7 ? { r: 4 } : false} activeDot={{ r: 5 }} />
      </LineChart>
    </ResponsiveContainer>
  );
}

export function WasteChart({ data }: { data: { date: string; wasteCost: number }[] }) {
  return (
    <ResponsiveContainer width="100%" height={240}>
      <BarChart data={data} margin={{ top: 8, right: 8, bottom: 0, left: 0 }} barCategoryGap={2}>
        <CartesianGrid vertical={false} stroke={ink.grid} />
        <XAxis dataKey="date" tickFormatter={tickDate(data.length)} {...axisProps} minTickGap={12} />
        <YAxis tickFormatter={formatMoneyShort} width={56} {...axisProps} />
        <Tooltip formatter={(v) => [formatMoney(Number(v)), 'Waste cost']} labelFormatter={(d) => formatDate(String(d), true)} cursor={{ fill: '#f2f2f2' }} />
        <Bar isAnimationActive={false} dataKey="wasteCost" fill={series.waste} radius={[4, 4, 0, 0]} maxBarSize={36} />
      </BarChart>
    </ResponsiveContainer>
  );
}
