namespace ShiftOps.Api.Domain.Rules;

/// <summary>Small money helpers shared by waste, labour and dashboard calculations.</summary>
public static class CostMetrics
{
    /// <summary>Waste cost = quantity x unit cost, rounded to cents.</summary>
    public static decimal WasteCost(decimal quantity, decimal unitCost) =>
        Math.Round(quantity * unitCost, 2, MidpointRounding.AwayFromZero);

    /// <summary>Labour cost = hours x hourly rate, rounded to cents.</summary>
    public static decimal LabourCost(decimal hours, decimal hourlyRate) =>
        Math.Round(hours * hourlyRate, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// "X as a percentage of sales" (labour %, waste %). Returns 0 when there were no sales,
    /// because dividing by zero would crash the dashboard on a day the store was closed.
    /// </summary>
    public static decimal PercentOfSales(decimal cost, decimal sales) =>
        sales <= 0 ? 0 : Math.Round(cost / sales * 100m, 1, MidpointRounding.AwayFromZero);
}
