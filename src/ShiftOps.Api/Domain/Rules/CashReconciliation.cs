namespace ShiftOps.Api.Domain.Rules;

public enum CashStatus
{
    Balanced,
    Over,
    Short
}

public record CashReconciliationResult(decimal ExpectedCash, decimal OverShort, CashStatus Status);

/// <summary>
/// End-of-shift drawer check.
///   expected = opening float + cash sales - payouts (cash paid out of the drawer, e.g. for supplies)
///   over/short = counted - expected   (positive = over, negative = short)
/// Small differences inside the tolerance are treated as "balanced" because coins get miscounted.
/// </summary>
public static class CashReconciliation
{
    public static CashReconciliationResult Calculate(
        decimal openingFloat, decimal cashSales, decimal payouts, decimal countedCash, decimal tolerance)
    {
        var expected = Math.Round(openingFloat + cashSales - payouts, 2);
        var overShort = Math.Round(countedCash - expected, 2);

        var status = Math.Abs(overShort) <= tolerance
            ? CashStatus.Balanced
            : overShort > 0 ? CashStatus.Over : CashStatus.Short;

        return new CashReconciliationResult(expected, overShort, status);
    }
}
