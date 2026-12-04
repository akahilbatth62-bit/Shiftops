namespace ShiftOps.Api.Domain;

/// <summary>A physical stock count taken by a supervisor at the end of a shift.</summary>
public class InventoryCount
{
    public int Id { get; set; }
    public DateOnly BusinessDate { get; set; }
    public ShiftType Shift { get; set; }
    public int CountedByUserId { get; set; }
    public User? CountedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? Notes { get; set; }
    public List<InventoryCountLine> Lines { get; set; } = new();
}

public class InventoryCountLine
{
    public int Id { get; set; }
    public int InventoryCountId { get; set; }
    public int InventoryItemId { get; set; }
    public InventoryItem? InventoryItem { get; set; }

    /// <summary>What the system thought we had before the count.</summary>
    public decimal SystemQuantity { get; set; }

    /// <summary>What was physically counted.</summary>
    public decimal CountedQuantity { get; set; }

    /// <summary>Counted minus system. Negative = unexplained loss (theft, unlogged waste, miscounts).</summary>
    public decimal Variance { get; set; }
}
