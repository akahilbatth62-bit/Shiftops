using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class WasteServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly WasteService _sut;

    public WasteServiceTests() => _sut = new WasteService(_t.Db, _t.CurrentUser, _t.Clock);

    public void Dispose() => _t.Dispose();

    private static CreateWasteEntryRequest Req(int itemId, decimal qty, WasteReason reason = WasteReason.Expired, DateOnly? date = null) =>
        new(itemId, qty, reason, ShiftType.Open, date, null);

    [Fact]
    public async Task Logging_waste_calculates_cost_from_the_items_unit_cost()
    {
        var patty = _t.AddItem("Patty", par: 100, current: 50, unitCost: 0.85m);

        var entry = await _sut.LogAsync(Req(patty.Id, 12, WasteReason.Overcooked));

        entry.TotalCost.Should().Be(10.20m);
        entry.UnitCost.Should().Be(0.85m);
        entry.BusinessDate.Should().Be(TestDb.Today, "no date means today's business date");
    }

    [Fact]
    public async Task Waste_cost_is_a_snapshot_and_does_not_change_when_the_item_price_changes()
    {
        var patty = _t.AddItem("Patty", 100, 50, unitCost: 1.00m);
        var entry = await _sut.LogAsync(Req(patty.Id, 10));

        patty.UnitCost = 2.00m;
        await _t.Db.SaveChangesAsync();

        var list = await _sut.ListAsync(null, null, null);
        list.Single(e => e.Id == entry.Id).TotalCost.Should().Be(10.00m);
    }

    [Fact]
    public async Task Logging_waste_reduces_stock_but_never_below_zero()
    {
        var lettuce = _t.AddItem("Lettuce", 30, current: 3);

        await _sut.LogAsync(Req(lettuce.Id, 2));
        _t.Reload(lettuce).CurrentCount.Should().Be(1);

        await _sut.LogAsync(Req(lettuce.Id, 5));
        _t.Reload(lettuce).CurrentCount.Should().Be(0);
    }

    [Fact]
    public async Task Waste_cannot_be_logged_for_a_future_date()
    {
        var item = _t.AddItem("Buns", 10, 10);
        var act = () => _sut.LogAsync(Req(item.Id, 1, date: TestDb.Today.AddDays(1)));
        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Waste_for_an_inactive_item_is_rejected()
    {
        var item = _t.AddItem("Old item", 10, 10, active: false);
        var act = () => _sut.LogAsync(Req(item.Id, 1));
        await act.Should().ThrowAsync<BusinessRuleException>().WithMessage("*no longer an active item*");
    }

    [Fact]
    public async Task Waste_for_an_unknown_item_is_not_found()
    {
        var act = () => _sut.LogAsync(Req(9999, 1));
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Summary_totals_by_day_week_reason_and_top_items()
    {
        var patty = _t.AddItem("Patty", 100, 100, unitCost: 1m);
        var fries = _t.AddItem("Fries", 100, 100, unitCost: 7m);
        var monday = TestDb.Today;              // 2026-06-15 is a Monday
        var sunday = monday.AddDays(-1);        // previous week

        await _sut.LogAsync(Req(patty.Id, 10, WasteReason.Overcooked, monday));   // $10
        await _sut.LogAsync(Req(fries.Id, 2, WasteReason.Expired, monday));       // $14
        await _sut.LogAsync(Req(patty.Id, 5, WasteReason.Dropped, sunday));       // $5

        var summary = await _sut.GetSummaryAsync(sunday.AddDays(-1), monday);

        summary.TotalCost.Should().Be(29m);
        summary.TotalEntries.Should().Be(3);
        summary.Daily.Should().HaveCount(3, "days with no waste are filled with zero");
        summary.Daily.Single(d => d.Date == monday).TotalCost.Should().Be(24m);
        summary.Weekly.Should().HaveCount(2);
        summary.Weekly.Single(w => w.WeekStart == monday).TotalCost.Should().Be(24m);
        summary.ByReason.First().Reason.Should().Be(WasteReason.Expired, "sorted by cost, highest first");
        summary.TopItems.First().ItemName.Should().Be("Patty");
        summary.TopItems.First().TotalCost.Should().Be(15m);
        summary.TopItems.First().Quantity.Should().Be(15m);
    }

    [Fact]
    public async Task Summary_rejects_an_inverted_date_range()
    {
        var act = () => _sut.GetSummaryAsync(TestDb.Today, TestDb.Today.AddDays(-3));
        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Deleting_a_mistaken_entry_returns_the_quantity_to_stock()
    {
        var item = _t.AddItem("Buns", 40, 20);
        var entry = await _sut.LogAsync(Req(item.Id, 4));
        _t.Reload(item).CurrentCount.Should().Be(16);

        await _sut.DeleteAsync(entry.Id);

        _t.Reload(item).CurrentCount.Should().Be(20);
        _t.Db.WasteEntries.Should().BeEmpty();
    }

    [Theory]
    [InlineData("2026-06-15", "2026-06-15")] // Monday
    [InlineData("2026-06-21", "2026-06-15")] // Sunday belongs to the week that started Monday
    [InlineData("2026-06-17", "2026-06-15")]
    public void Weeks_start_on_monday(string date, string expectedStart)
    {
        WasteService.WeekStart(DateOnly.Parse(date)).Should().Be(DateOnly.Parse(expectedStart));
    }
}
