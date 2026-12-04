using ShiftOps.Api.Domain;

namespace ShiftOps.Api.DTOs;

public record CreateWasteEntryRequest(
    int InventoryItemId,
    decimal Quantity,
    WasteReason Reason,
    ShiftType Shift,
    DateOnly? BusinessDate,
    string? Notes);

public record WasteEntryDto(
    int Id,
    int InventoryItemId,
    string ItemName,
    string Unit,
    decimal Quantity,
    WasteReason Reason,
    ShiftType Shift,
    DateOnly BusinessDate,
    decimal UnitCost,
    decimal TotalCost,
    string LoggedBy,
    DateTime CreatedAtUtc,
    string? Notes);

public record DailyWasteTotalDto(DateOnly Date, decimal TotalCost, int Entries);

public record WeeklyWasteTotalDto(DateOnly WeekStart, decimal TotalCost, int Entries);

public record WasteByReasonDto(WasteReason Reason, decimal TotalCost, int Entries);

public record TopWastedItemDto(int InventoryItemId, string ItemName, decimal Quantity, decimal TotalCost);

public record WasteSummaryDto(
    DateOnly From,
    DateOnly To,
    decimal TotalCost,
    int TotalEntries,
    List<DailyWasteTotalDto> Daily,
    List<WeeklyWasteTotalDto> Weekly,
    List<WasteByReasonDto> ByReason,
    List<TopWastedItemDto> TopItems);
