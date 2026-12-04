using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public interface IOrderService
{
    Task<SupplyOrderDto> GenerateSuggestedOrderAsync(CancellationToken ct = default);
    Task<List<SupplyOrderDto>> ListAsync(OrderStatus? status, CancellationToken ct = default);
    Task<SupplyOrderDto> GetAsync(int id, CancellationToken ct = default);
    Task<SupplyOrderDto> UpdateDraftAsync(int id, UpdateSupplyOrderRequest request, CancellationToken ct = default);
    Task<SupplyOrderDto> SubmitAsync(int id, CancellationToken ct = default);
    Task<SupplyOrderDto> ReceiveAsync(int id, ReceiveSupplyOrderRequest request, CancellationToken ct = default);
    Task DeleteDraftAsync(int id, CancellationToken ct = default);
}

/// <summary>
/// Supply ordering workflow:  Draft --submit--> Submitted --receive--> Received.
/// Only drafts can be edited; only submitted orders can be received; receiving adds stock.
/// </summary>
public class OrderService(ShiftOpsDbContext db, ICurrentUser currentUser, BusinessClock clock) : IOrderService
{
    public async Task<SupplyOrderDto> GenerateSuggestedOrderAsync(CancellationToken ct = default)
    {
        var existingDraft = await db.SupplyOrders.Where(o => o.Status == OrderStatus.Draft).Select(o => (int?)o.Id).FirstOrDefaultAsync(ct);
        if (existingDraft.HasValue)
            throw new ConflictException($"Draft order #{existingDraft} already exists. Edit or delete it before generating a new one.");

        var items = await db.InventoryItems.Where(i => i.IsActive).ToListAsync(ct);

        // Quantity already on the truck (submitted but not received) per item.
        var onOrder = await db.SupplyOrderLines
            .Where(l => db.SupplyOrders.Any(o => o.Id == l.SupplyOrderId && o.Status == OrderStatus.Submitted))
            .GroupBy(l => l.InventoryItemId)
            .Select(g => new { ItemId = g.Key, Qty = g.Sum(l => l.Quantity) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Qty, ct);

        var order = new SupplyOrder
        {
            Status = OrderStatus.Draft,
            CreatedAtUtc = clock.UtcNow,
            CreatedByUserId = currentUser.UserId,
            Notes = $"Auto-suggested from par levels on {clock.Today:yyyy-MM-dd}",
        };

        foreach (var item in items)
        {
            var qty = OrderSuggestionCalculator.SuggestQuantity(
                item.ParLevel, item.CurrentCount, item.CaseSize, onOrder.GetValueOrDefault(item.Id));
            if (qty <= 0) continue;

            order.Lines.Add(new SupplyOrderLine
            {
                InventoryItemId = item.Id,
                SuggestedQuantity = qty,
                Quantity = qty,
                UnitCost = item.UnitCost,
            });
        }

        if (order.Lines.Count == 0)
            throw new BusinessRuleException("Every item is at or above par (including stock already on order). Nothing to order.");

        db.SupplyOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return await GetAsync(order.Id, ct);
    }

    public async Task<List<SupplyOrderDto>> ListAsync(OrderStatus? status, CancellationToken ct = default)
    {
        var query = OrdersWithDetails().AsNoTracking();
        if (status.HasValue) query = query.Where(o => o.Status == status.Value);
        var orders = await query.OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.Id).ToListAsync(ct);
        return orders.Select(o => o.ToDto()).ToList();
    }

    public async Task<SupplyOrderDto> GetAsync(int id, CancellationToken ct = default) =>
        (await LoadAsync(id, ct)).ToDto();

    public async Task<SupplyOrderDto> UpdateDraftAsync(int id, UpdateSupplyOrderRequest request, CancellationToken ct = default)
    {
        var order = await LoadAsync(id, ct);
        EnsureStatus(order, OrderStatus.Draft, "edited");

        var ids = request.Lines.Select(l => l.InventoryItemId).ToList();
        var items = await db.InventoryItems.Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var missing = ids.Where(i => !items.ContainsKey(i)).ToList();
        if (missing.Count > 0) throw new NotFoundException($"Inventory item(s) not found: {string.Join(", ", missing)}.");

        var existing = order.Lines.ToDictionary(l => l.InventoryItemId);
        var requested = request.Lines.Where(l => l.Quantity > 0).ToDictionary(l => l.InventoryItemId);

        // Remove lines the manager zeroed out or dropped.
        foreach (var line in order.Lines.Where(l => !requested.ContainsKey(l.InventoryItemId)).ToList())
            order.Lines.Remove(line);

        foreach (var (itemId, req) in requested)
        {
            if (existing.TryGetValue(itemId, out var line))
            {
                line.Quantity = req.Quantity;
            }
            else
            {
                // Manager added an item the system didn't suggest (e.g. a promo next week).
                order.Lines.Add(new SupplyOrderLine
                {
                    InventoryItemId = itemId,
                    SuggestedQuantity = 0,
                    Quantity = req.Quantity,
                    UnitCost = items[itemId].UnitCost,
                });
            }
        }

        if (request.Notes is not null) order.Notes = request.Notes;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<SupplyOrderDto> SubmitAsync(int id, CancellationToken ct = default)
    {
        var order = await LoadAsync(id, ct);
        EnsureStatus(order, OrderStatus.Draft, "submitted");
        if (order.Lines.Count == 0) throw new BusinessRuleException("Cannot submit an order with no lines.");

        order.Status = OrderStatus.Submitted;
        order.SubmittedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return order.ToDto();
    }

    public async Task<SupplyOrderDto> ReceiveAsync(int id, ReceiveSupplyOrderRequest request, CancellationToken ct = default)
    {
        var order = await LoadAsync(id, ct);
        EnsureStatus(order, OrderStatus.Submitted, "received");

        var received = (request.Lines ?? []).ToDictionary(l => l.InventoryItemId, l => l.ReceivedQuantity);
        var unknown = received.Keys.Except(order.Lines.Select(l => l.InventoryItemId)).ToList();
        if (unknown.Count > 0)
            throw new BusinessRuleException($"Item(s) {string.Join(", ", unknown)} are not on this order.");

        foreach (var line in order.Lines)
        {
            // Default: the full ordered quantity arrived. Short shipments are entered explicitly.
            var qty = received.TryGetValue(line.InventoryItemId, out var r) ? r : line.Quantity;
            line.ReceivedQuantity = qty;
            line.InventoryItem!.CurrentCount += qty; // receiving is what actually puts stock on the shelf
        }

        order.Status = OrderStatus.Received;
        order.ReceivedAtUtc = clock.UtcNow;
        order.ReceivedByUserId = currentUser.UserId;
        await db.SaveChangesAsync(ct);
        return order.ToDto();
    }

    public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
    {
        var order = await LoadAsync(id, ct);
        EnsureStatus(order, OrderStatus.Draft, "deleted");
        db.SupplyOrders.Remove(order);
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<SupplyOrder> OrdersWithDetails() =>
        db.SupplyOrders
            .Include(o => o.CreatedBy)
            .Include(o => o.Lines).ThenInclude(l => l.InventoryItem)
            .AsSplitQuery();

    private async Task<SupplyOrder> LoadAsync(int id, CancellationToken ct) =>
        await OrdersWithDetails().SingleOrDefaultAsync(o => o.Id == id, ct)
        ?? throw NotFoundException.For<SupplyOrder>(id);

    private static void EnsureStatus(SupplyOrder order, OrderStatus required, string action)
    {
        if (order.Status != required)
            throw new ConflictException($"Order #{order.Id} is {order.Status}; only {required} orders can be {action}.");
    }
}
