using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IDashboardService
{
    Task<DashboardDto> GetAsync(int days, CancellationToken ct = default);
}

/// <summary>
/// The numbers a store manager checks first thing every morning:
/// sales, labour % and waste % (the two biggest controllable costs), plus what's running low.
/// </summary>
public class DashboardService(
    ShiftOpsDbContext db,
    IInventoryService inventory,
    BusinessClock clock,
    IOptions<StoreOptions> store) : IDashboardService
{
    public static readonly int[] AllowedPeriods = [7, 30];

    public async Task<DashboardDto> GetAsync(int days, CancellationToken ct = default)
    {
        if (!AllowedPeriods.Contains(days))
            throw new BusinessRuleException("Dashboard period must be 7 or 30 days.");

        var today = clock.Today;
        var start = today.AddDays(-(days - 1));

        // Two small GROUP BY queries instead of loading every report and waste row.
        var salesByDay = await db.ShiftReports.AsNoTracking()
            .Where(r => r.BusinessDate >= start && r.BusinessDate <= today)
            .GroupBy(r => r.BusinessDate)
            .Select(g => new { Date = g.Key, Sales = g.Sum(r => r.SalesTotal), Labour = g.Sum(r => r.LabourCost), Reports = g.Count() })
            .ToDictionaryAsync(x => x.Date, ct);

        var wasteByDay = await db.WasteEntries.AsNoTracking()
            .Where(w => w.BusinessDate >= start && w.BusinessDate <= today)
            .GroupBy(w => w.BusinessDate)
            .Select(g => new { Date = g.Key, Cost = g.Sum(w => w.TotalCost) })
            .ToDictionaryAsync(x => x.Date, x => x.Cost, ct);

        var daily = Enumerable.Range(0, days).Select(i =>
        {
            var date = start.AddDays(i);
            var sales = salesByDay.TryGetValue(date, out var s) ? s.Sales : 0;
            var labour = s?.Labour ?? 0;
            var waste = wasteByDay.GetValueOrDefault(date);
            return new DailyMetricDto(date, sales, labour,
                CostMetrics.PercentOfSales(labour, sales), waste, CostMetrics.PercentOfSales(waste, sales));
        }).ToList();

        var t = daily[^1]; // today is always the last day in the series
        var todaySummary = new TodaySummaryDto(today, t.Sales, t.LabourCost, t.LabourPercent, t.WasteCost, t.WastePercent,
            salesByDay.TryGetValue(today, out var todayRow) ? todayRow.Reports : 0);

        var totalSales = daily.Sum(d => d.Sales);
        var totalLabour = daily.Sum(d => d.LabourCost);
        var totalWaste = daily.Sum(d => d.WasteCost);
        var period = new PeriodTotalsDto(days, totalSales, totalLabour, CostMetrics.PercentOfSales(totalLabour, totalSales),
            totalWaste, CostMetrics.PercentOfSales(totalWaste, totalSales));

        var recent = await db.ShiftReports.AsNoTracking()
            .OrderByDescending(r => r.BusinessDate).ThenByDescending(r => r.SubmittedAtUtc)
            .Take(5)
            .Select(r => new
            {
                r.Id, r.BusinessDate, r.Shift, r.Status, Supervisor = r.Supervisor!.DisplayName,
                r.SalesTotal, r.OverShort, r.LabourCost,
            })
            .ToListAsync(ct);

        return new DashboardDto(
            store.Value.Name,
            todaySummary,
            period,
            await inventory.GetLowStockAsync(ct),
            recent.Select(r => new RecentShiftReportDto(r.Id, r.BusinessDate, r.Shift.ToString(), r.Status.ToString(),
                r.Supervisor, r.SalesTotal, r.OverShort, CostMetrics.PercentOfSales(r.LabourCost, r.SalesTotal))).ToList(),
            daily);
    }
}
