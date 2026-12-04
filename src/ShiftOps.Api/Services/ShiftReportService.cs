using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IShiftReportService
{
    Task<ShiftReportDto> SubmitAsync(CreateShiftReportRequest request, CancellationToken ct = default);
    Task<List<ShiftReportDto>> ListAsync(DateOnly? from, DateOnly? to, ShiftReportStatus? status, CancellationToken ct = default);
    Task<ShiftReportDto> GetAsync(int id, CancellationToken ct = default);
    Task<ShiftReportDto> ReviewAsync(int id, ReviewShiftReportRequest request, CancellationToken ct = default);
    CashReconciliationResult PreviewCash(CashPreviewRequest request);
}

public class ShiftReportService(
    ShiftOpsDbContext db,
    ICurrentUser currentUser,
    BusinessClock clock,
    IOptions<StoreOptions> storeOptions) : IShiftReportService
{
    private readonly StoreOptions _store = storeOptions.Value;

    public async Task<ShiftReportDto> SubmitAsync(CreateShiftReportRequest request, CancellationToken ct = default)
    {
        var date = request.BusinessDate ?? clock.Today;
        if (date > clock.Today) throw new BusinessRuleException("Shift reports cannot be submitted for a future date.");

        // Checked here for a friendly message; the unique index is the real guarantee.
        if (await db.ShiftReports.AnyAsync(r => r.BusinessDate == date && r.Shift == request.Shift, ct))
            throw new ConflictException($"A {request.Shift} shift report for {date:yyyy-MM-dd} already exists.");

        var cash = CashReconciliation.Calculate(
            request.OpeningFloat, request.CashSales, request.Payouts, request.CountedCash, _store.CashVarianceTolerance);
        var rate = request.HourlyRate ?? _store.DefaultHourlyRate;

        var report = new ShiftReport
        {
            BusinessDate = date,
            Shift = request.Shift,
            Status = ShiftReportStatus.Submitted,
            SupervisorUserId = currentUser.UserId,
            SalesTotal = request.SalesTotal,
            CashSales = request.CashSales,
            OpeningFloat = request.OpeningFloat,
            Payouts = request.Payouts,
            CountedCash = request.CountedCash,
            // Derived numbers are computed server-side and stored, so reports are
            // tamper-proof and historical totals don't change if the formula changes later.
            ExpectedCash = cash.ExpectedCash,
            OverShort = cash.OverShort,
            LabourHours = request.LabourHours,
            HourlyRate = rate,
            LabourCost = CostMetrics.LabourCost(request.LabourHours, rate),
            Notes = request.Notes,
            SubmittedAtUtc = clock.UtcNow,
        };

        var checklist = request.Checklist;
        if (checklist is null || checklist.Count == 0)
        {
            // No checklist sent: start from the store's template, all unticked.
            checklist = await db.ChecklistTasks.Where(t => t.IsActive)
                .OrderBy(t => t.Phase).ThenBy(t => t.SortOrder)
                .Select(t => new ChecklistItemRequest(t.Phase, t.Description, false))
                .ToListAsync(ct);
        }
        report.ChecklistItems.AddRange(checklist.Select(c => new ShiftReportChecklistItem
        {
            Phase = c.Phase,
            Description = c.Description.Trim(),
            IsCompleted = c.IsCompleted,
        }));

        db.ShiftReports.Add(report);
        await db.SaveChangesAsync(ct);
        return await GetAsync(report.Id, ct);
    }

    public async Task<List<ShiftReportDto>> ListAsync(DateOnly? from, DateOnly? to, ShiftReportStatus? status, CancellationToken ct = default)
    {
        var end = to ?? clock.Today;
        var start = from ?? end.AddDays(-29);
        var query = WithDetails().AsNoTracking().Where(r => r.BusinessDate >= start && r.BusinessDate <= end);
        if (status.HasValue) query = query.Where(r => r.Status == status.Value);

        var reports = await query.OrderByDescending(r => r.BusinessDate).ThenByDescending(r => r.SubmittedAtUtc).ToListAsync(ct);
        return reports.Select(r => r.ToDto(_store.CashVarianceTolerance)).ToList();
    }

    public async Task<ShiftReportDto> GetAsync(int id, CancellationToken ct = default)
    {
        var report = await WithDetails().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct)
                     ?? throw NotFoundException.For<ShiftReport>(id);
        return report.ToDto(_store.CashVarianceTolerance);
    }

    public async Task<ShiftReportDto> ReviewAsync(int id, ReviewShiftReportRequest request, CancellationToken ct = default)
    {
        var report = await db.ShiftReports.FindAsync([id], ct) ?? throw NotFoundException.For<ShiftReport>(id);
        if (report.Status == ShiftReportStatus.Reviewed)
            throw new ConflictException($"Shift report #{id} has already been reviewed.");

        report.Status = ShiftReportStatus.Reviewed;
        report.ReviewedByUserId = currentUser.UserId;
        report.ReviewedAtUtc = clock.UtcNow;
        report.ManagerComment = request.ManagerComment;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public CashReconciliationResult PreviewCash(CashPreviewRequest r) =>
        CashReconciliation.Calculate(r.OpeningFloat, r.CashSales, r.Payouts, r.CountedCash, _store.CashVarianceTolerance);

    private IQueryable<ShiftReport> WithDetails() =>
        db.ShiftReports
            .Include(r => r.Supervisor)
            .Include(r => r.ReviewedBy)
            .Include(r => r.ChecklistItems)
            .AsSplitQuery();
}
