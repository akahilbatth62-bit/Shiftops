using ShiftOps.Api.Domain.Rules;

namespace ShiftOps.UnitTests.Rules;

public class CashReconciliationTests
{
    private const decimal Tolerance = 5m;

    [Fact]
    public void Expected_cash_is_float_plus_cash_sales_minus_payouts()
    {
        var result = CashReconciliation.Calculate(openingFloat: 300, cashSales: 812.45m, payouts: 25.50m, countedCash: 1086.95m, Tolerance);

        result.ExpectedCash.Should().Be(1086.95m);
        result.OverShort.Should().Be(0);
        result.Status.Should().Be(CashStatus.Balanced);
    }

    [Fact]
    public void Counting_less_than_expected_beyond_tolerance_is_short()
    {
        var result = CashReconciliation.Calculate(300, 700, 0, 980, Tolerance);

        result.ExpectedCash.Should().Be(1000);
        result.OverShort.Should().Be(-20);
        result.Status.Should().Be(CashStatus.Short);
    }

    [Fact]
    public void Counting_more_than_expected_beyond_tolerance_is_over()
    {
        var result = CashReconciliation.Calculate(300, 700, 0, 1012.40m, Tolerance);

        result.OverShort.Should().Be(12.40m);
        result.Status.Should().Be(CashStatus.Over);
    }

    [Theory]
    [InlineData(995.00, CashStatus.Balanced)] // exactly -5.00 is still inside tolerance
    [InlineData(1005.00, CashStatus.Balanced)]
    [InlineData(994.99, CashStatus.Short)]
    [InlineData(1005.01, CashStatus.Over)]
    public void Tolerance_boundary_is_inclusive(decimal counted, CashStatus expected)
    {
        CashReconciliation.Calculate(300, 700, 0, counted, Tolerance).Status.Should().Be(expected);
    }

    [Fact]
    public void Results_are_rounded_to_cents()
    {
        var result = CashReconciliation.Calculate(300, 100.005m, 0, 400, Tolerance);
        result.ExpectedCash.Should().Be(400.00m); // banker's rounding of .005 -> .00
        result.OverShort.Should().Be(0m);
    }
}
