namespace ShiftOps.Api.Domain;

public class InventoryItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ItemCategory Category { get; set; }

    /// <summary>Counting unit, e.g. "each", "sleeve", "bag", "kg".</summary>
    public string Unit { get; set; } = string.Empty;

    /// <summary>The quantity the store wants on hand after a delivery.</summary>
    public decimal ParLevel { get; set; }

    public decimal CurrentCount { get; set; }
    public decimal UnitCost { get; set; }

    /// <summary>Suppliers ship in cases, so order suggestions are rounded up to this size.</summary>
    public decimal CaseSize { get; set; } = 1;

    public bool IsActive { get; set; } = true;

    // Computed in C#, not stored: it can never get out of sync with the numbers it depends on.
    public bool IsLowStock => CurrentCount < ParLevel;
}
