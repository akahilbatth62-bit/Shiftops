using ShiftOps.Api.Domain.Rules;

namespace ShiftOps.UnitTests.Rules;

public class CostMetricsTests
{
    [Theory]
    [InlineData(12, 0.85, 10.20)]
    [InlineData(1.5, 3.80, 5.70)]
    [InlineData(3, 0.335, 1.01)] // 1.005 rounds away from zero to 1.01
    public void Waste_cost_is_quantity_times_unit_cost_rounded_to_cents(decimal qty, decimal unitCost, decimal expected)
    {
        CostMetrics.WasteCost(qty, unitCost).Should().Be(expected);
    }

    [Fact]
    public void Labour_cost_is_hours_times_rate()
    {
        CostMetrics.LabourCost(42.5m, 17.60m).Should().Be(748.00m);
    }

    [Theory]
    [InlineData(748, 3200, 23.4)]
    [InlineData(50, 4000, 1.3)]
    [InlineData(0, 1000, 0)]
    public void Percent_of_sales_is_rounded_to_one_decimal(decimal cost, decimal sales, decimal expected)
    {
        CostMetrics.PercentOfSales(cost, sales).Should().Be(expected);
    }

    [Fact]
    public void Percent_of_sales_is_zero_when_there_were_no_sales_instead_of_dividing_by_zero()
    {
        CostMetrics.PercentOfSales(500, 0).Should().Be(0);
    }
}
