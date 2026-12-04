using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IWasteService
{
    Task<WasteEntryDto> LogAsync(CreateWasteEntryRequest request, CancellationToken ct = default);
    Task<List<WasteEntryDto>> ListAsync(DateOnly? from, DateOnly? to, ShiftType? shift, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
    Task<WasteSummaryDto> GetSummaryAsync(DateOnly? from, DateOnly? to, int top = 5, CancellationToken ct = default);
}

public class WasteService(ShiftOpsDbContext db, ICurrentUser currentUser, BusinessClock clock) : IWasteService
{
    public const int MaxRangeDays = 366;

    public async Task<WasteEntryDto> LogAsync(CreateWasteEntryRequest request, CancellationToken ct = default)
    {
        var date = request.BusinessDate ?? clock.Today;
        if (date > clock.Today) throw new BusinessRuleException("Waste cannot be logged for a future date.");

        var item = await db.InventoryItems.FindAsync([request.InventoryItemId], ct)
                   ?? throw NotFoundException.For<InventoryItem>(request.InventoryItemId);
        if (!item.IsActive) throw new BusinessRuleException($"'{item.Name}' is no longer an active item.");

        var entry = new WasteEntry
        {
            InventoryItemId = item.Id,
            Quantity = request.Quantity,
            Reason = request.Reason,
            Shift = request.Shift,
            BusinessDate = date,
            UnitCost = item.UnitCost,
            // Cost is calculated on the server, never trusted from the client.
            TotalCost = CostMetrics.WasteCost(request.Quantity, item.UnitCost),
            LoggedByUserId = currentUser.UserId,
            CreatedAtUtc = clock.UtcNow,
            Notes = request.Notes,
        };

        // Wasted product is gone from the shelf, so stock goes down (never below zero).
        item.CurrentCount = Math.Max(0, item.CurrentCount - request.Quantity);

        db.WasteEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        await db.Entry(entry).Reference(e => e.LoggedBy).LoadAsync(ct);
        return entry.ToDto();
    }

    public async Task<List<WasteEntryDto>> ListAsync(DateOnly? from, DateOnly? to, ShiftType? shift, CancellationToken ct = default)
    {
        var (start, end) = ResolveRange(from, to, defaultDays: 7);
        var query = db.WasteEntries.AsNoTracking()
            .Include(w => w.InventoryItem)
            .Include(w => w.LoggedBy)
            .Where(w => w.BusinessDate >= start && w.BusinessDate <= end);
        if (shift.HasValue) query = query.Where(w => w.Shift == shift.Value);

        var entries = await query.OrderByDescending(w => w.BusinessDate).ThenByDescending(w => w.CreatedAtUtc).ToListAsync(ct);
        return entries.Select(w => w.ToDto()).ToList();
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var entry = await db.WasteEntries.Include(w => w.InventoryItem).SingleOrDefaultAsync(w => w.Id == id, ct)
                    ?? throw NotFoundException.For<WasteEntry>(id);
        // Undo the stock deduction made when it was logged (mistaken entry).
        if (entry.InventoryItem is not null) entry.InventoryItem.CurrentCount += entry.Quantity;
        db.WasteEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<WasteSummaryDto> GetSummaryAsync(DateOnly? from, DateOnly? to, int top = 5, CancellationToken ct = default)
    {
        var (start, end) = ResolveRange(from, to, defaultDays: 7);
        var inRange = db.WasteEntries.AsNoTracking().Where(w => w.BusinessDate >= start && w.BusinessDate <= end);

        // GroupBy + Sum is translated into SQL "GROUP BY ... SUM(...)", so only the totals
        // travel over the network, not every waste row.
        var daily = await inRange
            .GroupBy(w => w.BusinessDate)
            .Select(g => new DailyWasteTotalDto(g.Key, g.Sum(w => w.TotalCost), g.Count()))
            .ToListAsync(ct);

        var byReason = await inRange
            .GroupBy(w => w.Reason)
            .Select(g => new WasteByReasonDto(g.Key, g.Sum(w => w.TotalCost), g.Count()))
            .ToListAsync(ct);

        var topItems = await inRange
            .GroupBy(w => new { w.InventoryItemId, w.InventoryItem!.Name })
            .Select(g => new TopWastedItemDto(g.Key.InventoryItemId, g.Key.Name, g.Sum(w => w.Quantity), g.Sum(w => w.TotalCost)))
            .ToListAsync(ct);

        // Fill days with no waste with zero so charts don't skip dates.
        var dailyByDate = daily.ToDictionary(d => d.Date);
        var allDays = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1)
            .Select(i => start.AddDays(i))
            .Select(d => dailyByDate.TryGetValue(d, out var v) ? v : new DailyWasteTotalDto(d, 0, 0))
            .ToList();

        // Weeks start on Monday (how most Canadian QSR labour/food-cost weeks are reported).
        var weekly = allDays
            .GroupBy(d => WeekStart(d.Date))
            .Select(g => new WeeklyWasteTotalDto(g.Key, g.Sum(d => d.TotalCost), g.Sum(d => d.Entries)))
            .OrderBy(w => w.WeekStart)
            .ToList();

        return new WasteSummaryDto(
            start, end,
            allDays.Sum(d => d.TotalCost),
            allDays.Sum(d => d.Entries),
            allDays,
            weekly,
            byReason.OrderByDescending(r => r.TotalCost).ToList(),
            topItems.OrderByDescending(t => t.TotalCost).Take(Math.Clamp(top, 1, 50)).ToList());
    }

    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private (DateOnly Start, DateOnly End) ResolveRange(DateOnly? from, DateOnly? to, int defaultDays)
    {
        var end = to ?? clock.Today;
        var start = from ?? end.AddDays(-(defaultDays - 1));
        if (start > end) throw new BusinessRuleException("'from' must be on or before 'to'.");
        if (end.DayNumber - start.DayNumber + 1 > MaxRangeDays)
            throw new BusinessRuleException($"Date range cannot exceed {MaxRangeDays} days.");
        return (start, end);
    }
}
