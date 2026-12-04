using ShiftOps.Api.Domain;

namespace ShiftOps.Api.DTOs;

public record InventoryItemDto(
    int Id,
    string Name,
    ItemCategory Category,
    string Unit,
    decimal ParLevel,
    decimal CurrentCount,
    decimal UnitCost,
    decimal CaseSize,
    bool IsActive,
    bool IsLowStock,
    decimal StockValue);

public record CreateInventoryItemRequest(
    string Name,
    ItemCategory Category,
    string Unit,
    decimal ParLevel,
    decimal CurrentCount,
    decimal UnitCost,
    decimal CaseSize = 1);

public record UpdateInventoryItemRequest(
    string Name,
    ItemCategory Category,
    string Unit,
    decimal ParLevel,
    decimal UnitCost,
    decimal CaseSize,
    bool IsActive);

public record LowStockItemDto(int Id, string Name, ItemCategory Category, string Unit, decimal ParLevel, decimal CurrentCount, decimal Shortfall);

public record InventoryCountLineRequest(int InventoryItemId, decimal CountedQuantity);

public record CreateInventoryCountRequest(
    DateOnly? BusinessDate,
    ShiftType Shift,
    List<InventoryCountLineRequest> Lines,
    string? Notes);

public record InventoryCountLineDto(int InventoryItemId, string ItemName, string Unit, decimal SystemQuantity, decimal CountedQuantity, decimal Variance, decimal VarianceCost);

public record InventoryCountDto(
    int Id,
    DateOnly BusinessDate,
    ShiftType Shift,
    string CountedBy,
    DateTime CreatedAtUtc,
    string? Notes,
    decimal TotalVarianceCost,
    List<InventoryCountLineDto> Lines);
