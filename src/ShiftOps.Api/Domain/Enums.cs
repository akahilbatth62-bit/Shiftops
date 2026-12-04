namespace ShiftOps.Api.Domain;

// Enums are stored as strings in the database (see ShiftOpsDbContext) so the
// data stays readable in SQL tools and re-ordering enum members can't corrupt rows.

public enum UserRole
{
    Crew = 0,
    Supervisor = 1,
    Manager = 2
}

public enum ItemCategory
{
    Buns,
    Patties,
    Produce,
    Sauces,
    Packaging,
    Beverages
}

/// <summary>The three shifts a typical quick-service store runs.</summary>
public enum ShiftType
{
    Open,
    Mid,
    Close
}

public enum WasteReason
{
    Expired,
    Dropped,
    Overcooked,
    CustomerReturn
}

public enum OrderStatus
{
    Draft,
    Submitted,
    Received
}

public enum ShiftReportStatus
{
    Submitted,
    Reviewed
}

public enum ChecklistPhase
{
    Opening,
    Closing
}
