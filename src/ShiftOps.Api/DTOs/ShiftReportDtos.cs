using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;

namespace ShiftOps.Api.DTOs;

public record ChecklistItemRequest(ChecklistPhase Phase, string Description, bool IsCompleted);

public record CreateShiftReportRequest(
    DateOnly? BusinessDate,
    ShiftType Shift,
    decimal SalesTotal,
    decimal CashSales,
    decimal OpeningFloat,
    decimal Payouts,
    decimal CountedCash,
    decimal LabourHours,
    decimal? HourlyRate,
    List<ChecklistItemRequest>? Checklist,
    string? Notes);

public record ReviewShiftReportRequest(string? ManagerComment);

public record ChecklistItemDto(int Id, ChecklistPhase Phase, string Description, bool IsCompleted);

public record ShiftReportDto(
    int Id,
    DateOnly BusinessDate,
    ShiftType Shift,
    ShiftReportStatus Status,
    string Supervisor,
    decimal SalesTotal,
    decimal CashSales,
    decimal OpeningFloat,
    decimal Payouts,
    decimal ExpectedCash,
    decimal CountedCash,
    decimal OverShort,
    CashStatus CashStatus,
    decimal LabourHours,
    decimal HourlyRate,
    decimal LabourCost,
    decimal LabourPercent,
    int ChecklistCompleted,
    int ChecklistTotal,
    string? Notes,
    DateTime SubmittedAtUtc,
    string? ReviewedBy,
    DateTime? ReviewedAtUtc,
    string? ManagerComment,
    List<ChecklistItemDto> Checklist);

public record ChecklistTaskDto(int Id, ChecklistPhase Phase, string Description, int SortOrder);

/// <summary>Live preview the UI can call while the supervisor types (no data saved).</summary>
public record CashPreviewRequest(decimal OpeningFloat, decimal CashSales, decimal Payouts, decimal CountedCash);
