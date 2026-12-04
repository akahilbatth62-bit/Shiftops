namespace ShiftOps.Api.Domain;

public class WasteEntry
{
    public int Id { get; set; }
    public int InventoryItemId { get; set; }
    public InventoryItem? InventoryItem { get; set; }
    public decimal Quantity { get; set; }
    public WasteReason Reason { get; set; }
    public ShiftType Shift { get; set; }
    public DateOnly BusinessDate { get; set; }

    // Snapshot of the unit cost when the waste happened. If the supplier raises
    // prices next month, last month's waste report must not change.
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }

    public int LoggedByUserId { get; set; }
    public User? LoggedBy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? Notes { get; set; }
}
