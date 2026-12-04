using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IInventoryService
{
    Task<List<InventoryItemDto>> GetItemsAsync(ItemCategory? category, bool lowStockOnly, bool includeInactive, CancellationToken ct = default);
    Task<InventoryItemDto> GetItemAsync(int id, CancellationToken ct = default);
    Task<InventoryItemDto> CreateItemAsync(CreateInventoryItemRequest request, CancellationToken ct = default);
    Task<InventoryItemDto> UpdateItemAsync(int id, UpdateInventoryItemRequest request, CancellationToken ct = default);
    Task DeactivateItemAsync(int id, CancellationToken ct = default);
    Task<List<LowStockItemDto>> GetLowStockAsync(CancellationToken ct = default);
    Task<InventoryCountDto> RecordCountAsync(CreateInventoryCountRequest request, CancellationToken ct = default);
    Task<List<InventoryCountDto>> GetCountsAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<InventoryCountDto> GetCountAsync(int id, CancellationToken ct = default);
}

public class InventoryService(ShiftOpsDbContext db, ICurrentUser currentUser, BusinessClock clock) : IInventoryService
{
    public async Task<List<InventoryItemDto>> GetItemsAsync(ItemCategory? category, bool lowStockOnly, bool includeInactive, CancellationToken ct = default)
    {
        // IQueryable lets us add WHERE clauses conditionally; nothing hits the database until ToListAsync.
        IQueryable<InventoryItem> query = db.InventoryItems.AsNoTracking();
        if (!includeInactive) query = query.Where(i => i.IsActive);
        if (category.HasValue) query = query.Where(i => i.Category == category.Value);
        // Note: we can't use the IsLowStock C# property here — EF can't translate it to SQL.
        if (lowStockOnly) query = query.Where(i => i.CurrentCount < i.ParLevel);

        var items = await query.OrderBy(i => i.Category).ThenBy(i => i.Name).ToListAsync(ct);
        return items.Select(i => i.ToDto()).ToList();
    }

    public async Task<InventoryItemDto> GetItemAsync(int id, CancellationToken ct = default) =>
        (await FindItemAsync(id, ct)).ToDto();

    public async Task<InventoryItemDto> CreateItemAsync(CreateInventoryItemRequest request, CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        await EnsureNameIsUniqueAsync(name, null, ct);

        var item = new InventoryItem
        {
            Name = name,
            Category = request.Category,
            Unit = request.Unit.Trim(),
            ParLevel = request.ParLevel,
            CurrentCount = request.CurrentCount,
            UnitCost = request.UnitCost,
            CaseSize = request.CaseSize,
        };
        db.InventoryItems.Add(item);
        await db.SaveChangesAsync(ct);
        return item.ToDto();
    }

    public async Task<InventoryItemDto> UpdateItemAsync(int id, UpdateInventoryItemRequest request, CancellationToken ct = default)
    {
        var item = await FindItemAsync(id, ct);
        var name = request.Name.Trim();
        await EnsureNameIsUniqueAsync(name, id, ct);

        // CurrentCount is deliberately NOT editable here: stock only changes through
        // counts, waste and deliveries, so every change has an audit trail.
        item.Name = name;
        item.Category = request.Category;
        item.Unit = request.Unit.Trim();
        item.ParLevel = request.ParLevel;
        item.UnitCost = request.UnitCost;
        item.CaseSize = request.CaseSize;
        item.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return item.ToDto();
    }

    public async Task DeactivateItemAsync(int id, CancellationToken ct = default)
    {
        // Soft delete: waste logs and orders still reference this item, so we keep the row.
        var item = await FindItemAsync(id, ct);
        item.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<LowStockItemDto>> GetLowStockAsync(CancellationToken ct = default)
    {
        var items = await db.InventoryItems.AsNoTracking()
            .Where(i => i.IsActive && i.CurrentCount < i.ParLevel)
            .ToListAsync(ct);

        // Biggest shortfall relative to par first: 0 of 10 is more urgent than 90 of 100.
        return items
            .OrderBy(i => i.ParLevel == 0 ? 1 : i.CurrentCount / i.ParLevel)
            .ThenBy(i => i.Name)
            .Select(i => i.ToLowStockDto())
            .ToList();
    }

    public async Task<InventoryCountDto> RecordCountAsync(CreateInventoryCountRequest request, CancellationToken ct = default)
    {
        var date = request.BusinessDate ?? clock.Today;
        if (date > clock.Today) throw new BusinessRuleException("Inventory counts cannot be dated in the future.");

        var ids = request.Lines.Select(l => l.InventoryItemId).ToList();
        var items = await db.InventoryItems.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var missing = ids.Where(id => !items.ContainsKey(id)).ToList();
        if (missing.Count > 0) throw new NotFoundException($"Inventory item(s) not found: {string.Join(", ", missing)}.");

        var count = new InventoryCount
        {
            BusinessDate = date,
            Shift = request.Shift,
            CountedByUserId = currentUser.UserId,
            CreatedAtUtc = clock.UtcNow,
            Notes = request.Notes,
        };

        foreach (var line in request.Lines)
        {
            var item = items[line.InventoryItemId];
            count.Lines.Add(new InventoryCountLine
            {
                InventoryItemId = item.Id,
                SystemQuantity = item.CurrentCount,
                CountedQuantity = line.CountedQuantity,
                Variance = line.CountedQuantity - item.CurrentCount,
            });
            // The physical count is the truth: it resets the system quantity.
            item.CurrentCount = line.CountedQuantity;
        }

        db.InventoryCounts.Add(count);
        // One SaveChanges = one database transaction: the count and the stock updates succeed or fail together.
        await db.SaveChangesAsync(ct);
        return await GetCountAsync(count.Id, ct);
    }

    public async Task<List<InventoryCountDto>> GetCountsAsync(DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var end = to ?? clock.Today;
        var start = from ?? end.AddDays(-13);
        var counts = await db.InventoryCounts.AsNoTracking()
            .Include(c => c.CountedBy)
            .Include(c => c.Lines).ThenInclude(l => l.InventoryItem)
            .Where(c => c.BusinessDate >= start && c.BusinessDate <= end)
            .OrderByDescending(c => c.BusinessDate).ThenByDescending(c => c.Id)
            .AsSplitQuery() // avoids a huge cartesian JOIN when loading lines
            .ToListAsync(ct);
        return counts.Select(c => c.ToDto()).ToList();
    }

    public async Task<InventoryCountDto> GetCountAsync(int id, CancellationToken ct = default)
    {
        var count = await db.InventoryCounts.AsNoTracking()
            .Include(c => c.CountedBy)
            .Include(c => c.Lines).ThenInclude(l => l.InventoryItem)
            .SingleOrDefaultAsync(c => c.Id == id, ct)
            ?? throw NotFoundException.For<InventoryCount>(id);
        return count.ToDto();
    }

    private async Task<InventoryItem> FindItemAsync(int id, CancellationToken ct) =>
        await db.InventoryItems.FindAsync([id], ct) ?? throw NotFoundException.For<InventoryItem>(id);

    private async Task EnsureNameIsUniqueAsync(string name, int? exceptId, CancellationToken ct)
    {
        var lower = name.ToLower();
        var exists = await db.InventoryItems.AnyAsync(i => i.Name.ToLower() == lower && i.Id != exceptId, ct);
        if (exists) throw new ConflictException($"An inventory item named '{name}' already exists.");
    }
}
