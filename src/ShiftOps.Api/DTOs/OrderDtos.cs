using ShiftOps.Api.Domain;

namespace ShiftOps.Api.DTOs;

public record SupplyOrderLineDto(
    int Id,
    int InventoryItemId,
    string ItemName,
    ItemCategory Category,
    string Unit,
    decimal CurrentCount,
    decimal ParLevel,
    decimal CaseSize,
    decimal SuggestedQuantity,
    decimal Quantity,
    decimal? ReceivedQuantity,
    decimal UnitCost,
    decimal LineTotal);

public record SupplyOrderDto(
    int Id,
    OrderStatus Status,
    DateTime CreatedAtUtc,
    string CreatedBy,
    DateTime? SubmittedAtUtc,
    DateTime? ReceivedAtUtc,
    string? Notes,
    decimal Total,
    int LineCount,
    List<SupplyOrderLineDto> Lines);

public record UpdateOrderLineRequest(int InventoryItemId, decimal Quantity);

/// <summary>Replaces the draft's lines. Lines with Quantity 0 are removed.</summary>
public record UpdateSupplyOrderRequest(List<UpdateOrderLineRequest> Lines, string? Notes);

public record ReceiveOrderLineRequest(int InventoryItemId, decimal ReceivedQuantity);

/// <summary>Optional per-line received quantities; omitted lines are assumed received in full.</summary>
public record ReceiveSupplyOrderRequest(List<ReceiveOrderLineRequest>? Lines);
