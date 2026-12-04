using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class DashboardServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly DashboardService _sut;

    public DashboardServiceTests()
    {
        var inventory = new InventoryService(_t.Db, _t.CurrentUser, _t.Clock);
        _sut = new DashboardService(_t.Db, inventory, _t.Clock, _t.Store);
    }

    public void Dispose() => _t.Dispose();

    private void AddReport(DateOnly date, ShiftType shift, decimal sales, decimal labourCost) =>
        _t.Db.ShiftReports.Add(new ShiftReport
        {
            BusinessDate = date, Shift = shift, SalesTotal = sales, LabourCost = labourCost,
            SupervisorUserId = _t.Supervisor.Id, SubmittedAtUtc = DateTime.UtcNow,
        });

    private void AddWaste(DateOnly date, int itemId, decimal cost) =>
        _t.Db.WasteEntries.Add(new WasteEntry
        {
            BusinessDate = date, InventoryItemId = itemId, Quantity = 1, UnitCost = cost, TotalCost = cost,
            LoggedByUserId = _t.Supervisor.Id, CreatedAtUtc = DateTime.UtcNow,
        });

    [Fact]
    public async Task Today_combines_all_shifts_into_sales_labour_percent_and_waste_percent()
    {
        var item = _t.AddItem("Patty", 600, 100);
        AddReport(TestDb.Today, ShiftType.Open, sales: 3000, labourCost: 700);
        AddReport(TestDb.Today, ShiftType.Close, sales: 1000, labourCost: 300);
        AddWaste(TestDb.Today, item.Id, 60);
        AddReport(TestDb.Today.AddDays(-1), ShiftType.Open, sales: 2000, labourCost: 500);
        await _t.Db.SaveChangesAsync();

        var dash = await _sut.GetAsync(7);

        dash.Today.Sales.Should().Be(4000);
        dash.Today.LabourCost.Should().Be(1000);
        dash.Today.LabourPercent.Should().Be(25.0m);
        dash.Today.WasteCost.Should().Be(60);
        dash.Today.WastePercent.Should().Be(1.5m);
        dash.Today.ShiftReportsSubmitted.Should().Be(2);
        dash.Period.Sales.Should().Be(6000);
        dash.Period.LabourPercent.Should().Be(25.0m);
        dash.LowStock.Should().ContainSingle(l => l.Name == "Patty");
        dash.RecentShiftReports.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(30)]
    public async Task Daily_series_has_one_point_per_day_ending_today_even_with_no_data(int days)
    {
        var dash = await _sut.GetAsync(days);

        dash.Daily.Should().HaveCount(days);
        dash.Daily[^1].Date.Should().Be(TestDb.Today);
        dash.Daily[0].Date.Should().Be(TestDb.Today.AddDays(-(days - 1)));
        dash.Daily.Should().OnlyContain(d => d.Sales == 0 && d.LabourPercent == 0, "no sales means 0%, not a divide-by-zero error");
    }

    [Fact]
    public async Task Only_7_or_30_day_periods_are_allowed()
    {
        var act = () => _sut.GetAsync(10);
        await act.Should().ThrowAsync<BusinessRuleException>();
    }
}
