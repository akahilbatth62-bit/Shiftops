namespace ShiftOps.Api.Domain.Rules;

/// <summary>
/// The core ordering rule a supervisor does in their head every truck day:
/// "How far below par are we? Round that up to whole cases."
/// Pure static logic (no database) so it is trivial to unit test.
/// </summary>
public static class OrderSuggestionCalculator
{
    /// <param name="parLevel">Target stock after delivery.</param>
    /// <param name="currentCount">Stock on hand right now.</param>
    /// <param name="caseSize">Units per case from the supplier.</param>
    /// <param name="onOrder">Already ordered but not yet delivered — counting it stops double-ordering.</param>
    public static decimal SuggestQuantity(decimal parLevel, decimal currentCount, decimal caseSize, decimal onOrder = 0)
    {
        if (parLevel < 0) throw new ArgumentOutOfRangeException(nameof(parLevel), "Par level cannot be negative.");
        if (caseSize <= 0) caseSize = 1; // treat bad data as "order in single units" rather than crash the order screen

        // A negative count (more sold than recorded) still means we need a full par's worth.
        var onHand = Math.Max(0, currentCount) + Math.Max(0, onOrder);
        var shortfall = parLevel - onHand;
        if (shortfall <= 0) return 0;

        // Suppliers only ship whole cases: 7 needed with case size 6 => order 12, not 7.
        var cases = Math.Ceiling(shortfall / caseSize);
        return cases * caseSize;
    }
}
