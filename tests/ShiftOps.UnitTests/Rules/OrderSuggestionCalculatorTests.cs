using ShiftOps.Api.Domain.Rules;

namespace ShiftOps.UnitTests.Rules;

public class OrderSuggestionCalculatorTests
{
    [Theory]
    [InlineData(600, 307, 120, 360)] // short 293 patties -> 3 cases of 120
    [InlineData(10, 3, 6, 12)]       // short 7 -> 2 cases of 6
    [InlineData(10, 4, 6, 6)]        // short exactly one case
    [InlineData(15, 5, 1, 10)]       // case size 1 -> exact shortfall
    public void Below_par_rounds_the_shortfall_up_to_whole_cases(decimal par, decimal current, decimal caseSize, decimal expected)
    {
        OrderSuggestionCalculator.SuggestQuantity(par, current, caseSize).Should().Be(expected);
    }

    [Theory]
    [InlineData(40, 40)]
    [InlineData(40, 55)]
    public void At_or_above_par_suggests_nothing(decimal par, decimal current)
    {
        OrderSuggestionCalculator.SuggestQuantity(par, current, caseSize: 6).Should().Be(0);
    }

    [Fact]
    public void Stock_already_on_order_is_subtracted_to_avoid_double_ordering()
    {
        // par 100, have 40, 48 already on the truck -> only 12 short -> 1 case of 24
        OrderSuggestionCalculator.SuggestQuantity(100, 40, 24, onOrder: 48).Should().Be(24);
    }

    [Fact]
    public void Stock_on_order_covering_the_shortfall_suggests_nothing()
    {
        OrderSuggestionCalculator.SuggestQuantity(100, 40, 24, onOrder: 72).Should().Be(0);
    }

    [Fact]
    public void Negative_current_count_is_treated_as_zero_on_hand()
    {
        OrderSuggestionCalculator.SuggestQuantity(12, -5, 6).Should().Be(12);
    }

    [Fact]
    public void Invalid_case_size_falls_back_to_single_units()
    {
        OrderSuggestionCalculator.SuggestQuantity(10, 3, 0).Should().Be(7);
    }

    [Fact]
    public void Negative_par_level_is_rejected()
    {
        var act = () => OrderSuggestionCalculator.SuggestQuantity(-1, 0, 1);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
