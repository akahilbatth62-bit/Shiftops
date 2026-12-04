namespace ShiftOps.Api.DTOs;

public record TodaySummaryDto(
    DateOnly Date,
    decimal Sales,
    decimal LabourCost,
    decimal LabourPercent,
    decimal WasteCost,
    decimal WastePercent,
    int ShiftReportsSubmitted);

public record DailyMetricDto(
    DateOnly Date,
    decimal Sales,
    decimal LabourCost,
    decimal LabourPercent,
    decimal WasteCost,
    decimal WastePercent);

public record RecentShiftReportDto(int Id, DateOnly BusinessDate, string Shift, string Status, string Supervisor, decimal SalesTotal, decimal OverShort, decimal LabourPercent);

public record DashboardDto(
    string StoreName,
    TodaySummaryDto Today,
    PeriodTotalsDto Period,
    List<LowStockItemDto> LowStock,
    List<RecentShiftReportDto> RecentShiftReports,
    List<DailyMetricDto> Daily);

public record PeriodTotalsDto(int Days, decimal Sales, decimal LabourCost, decimal LabourPercent, decimal WasteCost, decimal WastePercent);
