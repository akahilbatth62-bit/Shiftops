namespace ShiftOps.Api.Domain;

public class SupplyOrder
{
    public int Id { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Draft;
    public DateTime CreatedAtUtc { get; set; }
    public int CreatedByUserId { get; set; }
    public User? CreatedBy { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public int? ReceivedByUserId { get; set; }
    public string? Notes { get; set; }
    public List<SupplyOrderLine> Lines { get; set; } = new();

    public decimal Total => Lines.Sum(l => l.LineTotal);
}

public class SupplyOrderLine
{
    public int Id { get; set; }
    public int SupplyOrderId { get; set; }
    public int InventoryItemId { get; set; }
    public InventoryItem? InventoryItem { get; set; }

    /// <summary>What the system suggested (kept so we can see how often managers override it).</summary>
    public decimal SuggestedQuantity { get; set; }

    /// <summary>What the manager actually decided to order.</summary>
    public decimal Quantity { get; set; }

    /// <summary>What physically arrived; can differ from Quantity (short shipments).</summary>
    public decimal? ReceivedQuantity { get; set; }

    public decimal UnitCost { get; set; }
    public decimal LineTotal => Quantity * UnitCost;
}
