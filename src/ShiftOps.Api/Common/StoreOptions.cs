namespace ShiftOps.Api.Common;

/// <summary>Store-level settings, bound from the "Store" configuration section.</summary>
public class StoreOptions
{
    public const string SectionName = "Store";

    public string Name { get; set; } = "ShiftOps Demo Store";
    public string City { get; set; } = "Mississauga, ON";

    /// <summary>IANA time zone. "Today" for a restaurant is the local date, not the UTC date.</summary>
    public string TimeZone { get; set; } = "America/Toronto";

    /// <summary>Blended average crew wage used to turn labour hours into labour cost.</summary>
    public decimal DefaultHourlyRate { get; set; } = 17.60m;

    /// <summary>Cash drawers within this many dollars of expected are considered balanced.</summary>
    public decimal CashVarianceTolerance { get; set; } = 5.00m;
}
