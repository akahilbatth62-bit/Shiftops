using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

/// <summary>
/// Hand-written entity → DTO mapping. A library like AutoMapper would work too,
/// but explicit code is easier to read, debug and explain in an interview.
/// </summary>
internal static class Mappings
{
    public static UserDto ToDto(this User u) => new(u.Id, u.Username, u.DisplayName, u.Role.ToString());

    public static InventoryItemDto ToDto(this InventoryItem i) => new(
        i.Id, i.Name, i.Category, i.Unit, i.ParLevel, i.CurrentCount, i.UnitCost, i.CaseSize,
        i.IsActive, i.IsLowStock, Math.Round(i.CurrentCount * i.UnitCost, 2));

    public static LowStockItemDto ToLowStockDto(this InventoryItem i) => new(
        i.Id, i.Name, i.Category, i.Unit, i.ParLevel, i.CurrentCount, i.ParLevel - i.CurrentCount);

    public static WasteEntryDto ToDto(this WasteEntry w) => new(
        w.Id, w.InventoryItemId, w.InventoryItem?.Name ?? "", w.InventoryItem?.Unit ?? "",
        w.Quantity, w.Reason, w.Shift, w.BusinessDate, w.UnitCost, w.TotalCost,
        w.LoggedBy?.DisplayName ?? "", w.CreatedAtUtc, w.Notes);

    public static InventoryCountDto ToDto(this InventoryCount c)
    {
        var lines = c.Lines.Select(l => new InventoryCountLineDto(
            l.InventoryItemId, l.InventoryItem?.Name ?? "", l.InventoryItem?.Unit ?? "",
            l.SystemQuantity, l.CountedQuantity, l.Variance,
            Math.Round(l.Variance * (l.InventoryItem?.UnitCost ?? 0), 2))).ToList();
        return new InventoryCountDto(c.Id, c.BusinessDate, c.Shift, c.CountedBy?.DisplayName ?? "",
            c.CreatedAtUtc, c.Notes, lines.Sum(l => l.VarianceCost), lines);
    }

    public static SupplyOrderDto ToDto(this SupplyOrder o)
    {
        var lines = o.Lines
            .OrderBy(l => l.InventoryItem?.Category).ThenBy(l => l.InventoryItem?.Name)
            .Select(l => new SupplyOrderLineDto(
                l.Id, l.InventoryItemId, l.InventoryItem?.Name ?? "",
                l.InventoryItem?.Category ?? default, l.InventoryItem?.Unit ?? "",
                l.InventoryItem?.CurrentCount ?? 0, l.InventoryItem?.ParLevel ?? 0, l.InventoryItem?.CaseSize ?? 1,
                l.SuggestedQuantity, l.Quantity, l.ReceivedQuantity, l.UnitCost, Math.Round(l.LineTotal, 2)))
            .ToList();
        return new SupplyOrderDto(o.Id, o.Status, o.CreatedAtUtc, o.CreatedBy?.DisplayName ?? "",
            o.SubmittedAtUtc, o.ReceivedAtUtc, o.Notes, Math.Round(o.Total, 2), lines.Count, lines);
    }

    public static ShiftReportDto ToDto(this ShiftReport r, decimal cashTolerance)
    {
        var cash = CashReconciliation.Calculate(r.OpeningFloat, r.CashSales, r.Payouts, r.CountedCash, cashTolerance);
        return new ShiftReportDto(
            r.Id, r.BusinessDate, r.Shift, r.Status, r.Supervisor?.DisplayName ?? "",
            r.SalesTotal, r.CashSales, r.OpeningFloat, r.Payouts, r.ExpectedCash, r.CountedCash, r.OverShort,
            cash.Status, r.LabourHours, r.HourlyRate, r.LabourCost,
            CostMetrics.PercentOfSales(r.LabourCost, r.SalesTotal),
            r.ChecklistItems.Count(c => c.IsCompleted), r.ChecklistItems.Count,
            r.Notes, r.SubmittedAtUtc, r.ReviewedBy?.DisplayName, r.ReviewedAtUtc, r.ManagerComment,
            r.ChecklistItems.OrderBy(c => c.Phase).ThenBy(c => c.Id)
                .Select(c => new ChecklistItemDto(c.Id, c.Phase, c.Description, c.IsCompleted)).ToList());
    }
}
