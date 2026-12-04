namespace ShiftOps.Api.Domain;

/// <summary>
/// The end-of-shift report a supervisor fills in: sales, cash drawer, labour and checklist.
/// </summary>
public class ShiftReport
{
    public int Id { get; set; }
    public DateOnly BusinessDate { get; set; }
    public ShiftType Shift { get; set; }
    public ShiftReportStatus Status { get; set; } = ShiftReportStatus.Submitted;

    public int SupervisorUserId { get; set; }
    public User? Supervisor { get; set; }

    // --- Sales ---
    public decimal SalesTotal { get; set; }
    public decimal CashSales { get; set; }

    // --- Cash reconciliation (see CashReconciliation.cs for the formula) ---
    public decimal OpeningFloat { get; set; }
    public decimal Payouts { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal CountedCash { get; set; }
    public decimal OverShort { get; set; }

    // --- Labour ---
    public decimal LabourHours { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal LabourCost { get; set; }

    public string? Notes { get; set; }
    public DateTime SubmittedAtUtc { get; set; }

    public int? ReviewedByUserId { get; set; }
    public User? ReviewedBy { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ManagerComment { get; set; }

    public List<ShiftReportChecklistItem> ChecklistItems { get; set; } = new();
}

public class ShiftReportChecklistItem
{
    public int Id { get; set; }
    public int ShiftReportId { get; set; }
    public ChecklistPhase Phase { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
}
