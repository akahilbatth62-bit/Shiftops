using System.Net;
using System.Text.Json;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;

namespace ShiftOps.IntegrationTests;

public class SupplyOrderWorkflowTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    [Fact]
    public async Task Suggest_edit_submit_receive_updates_stock_end_to_end()
    {
        var manager = await factory.ManagerAsync();
        var supervisor = await factory.SupervisorAsync();

        // 1. Manager generates a suggested order from par levels.
        var suggestResponse = await manager.PostAsync("/api/orders/suggest", null);
        suggestResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        suggestResponse.Headers.Location.Should().NotBeNull();
        var draft = await suggestResponse.ReadAsAsync<SupplyOrderDto>();
        draft.Status.Should().Be(OrderStatus.Draft);
        draft.Lines.Should().NotBeEmpty();
        draft.Lines.Should().OnlyContain(l => l.Quantity % l.CaseSize == 0, "suggestions are whole cases");

        // 2. A second suggestion while a draft exists is a conflict.
        (await manager.PostAsync("/api/orders/suggest", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 3. Manager edits: bump the first line by one case.
        var line = draft.Lines[0];
        var newQty = line.Quantity + line.CaseSize;
        var edited = await (await manager.PutJsonAsync($"/api/orders/{draft.Id}",
            new UpdateSupplyOrderRequest(draft.Lines.Select(l => new UpdateOrderLineRequest(l.InventoryItemId,
                l.InventoryItemId == line.InventoryItemId ? newQty : l.Quantity)).ToList(), "Edited")))
            .ReadAsAsync<SupplyOrderDto>();
        edited.Lines.Single(l => l.InventoryItemId == line.InventoryItemId).Quantity.Should().Be(newQty);

        // 4. Submit, then editing is a conflict.
        (await manager.PostAsync($"/api/orders/{draft.Id}/submit", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await manager.PutJsonAsync($"/api/orders/{draft.Id}", new UpdateSupplyOrderRequest([], null)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 5. Supervisor receives the truck; stock goes up by the received amount.
        var before = await (await supervisor.GetAsync($"/api/inventory/items/{line.InventoryItemId}")).ReadAsAsync<InventoryItemDto>();
        var receive = await supervisor.PostJsonAsync($"/api/orders/{draft.Id}/receive", new ReceiveSupplyOrderRequest(null));
        receive.StatusCode.Should().Be(HttpStatusCode.OK);
        var after = await (await supervisor.GetAsync($"/api/inventory/items/{line.InventoryItemId}")).ReadAsAsync<InventoryItemDto>();
        after.CurrentCount.Should().Be(before.CurrentCount + newQty);

        // 6. History shows it as received.
        var received = await (await manager.GetAsync("/api/orders?status=Received")).ReadAsAsync<List<SupplyOrderDto>>();
        received.Should().Contain(o => o.Id == draft.Id);
    }

    [Fact]
    public async Task Unknown_order_is_404_problem_details()
    {
        var manager = await factory.ManagerAsync();
        var response = await manager.GetAsync("/api/orders/999999");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }
}

public class ShiftReportWorkflowTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    // Dates before the 30 days of seed data, so they never clash with seeded reports.
    private static DateOnly OldDate(int daysBack) => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-60 - daysBack);

    private static CreateShiftReportRequest Report(DateOnly date, decimal counted) =>
        new(date, ShiftType.Mid, 2500m, 600m, 300m, 0m, counted, 30m, null,
            [new(ChecklistPhase.Closing, "Count drawer", true)], "Busy lunch");

    [Fact]
    public async Task Supervisor_submits_and_server_calculates_over_short_then_manager_reviews()
    {
        var supervisor = await factory.SupervisorAsync();
        var manager = await factory.ManagerAsync();

        var response = await supervisor.PostJsonAsync("/api/shift-reports", Report(OldDate(1), counted: 880m));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var report = await response.ReadAsAsync<ShiftReportDto>();
        report.ExpectedCash.Should().Be(900m);
        report.OverShort.Should().Be(-20m);
        report.CashStatus.Should().Be(CashStatus.Short);
        report.LabourCost.Should().Be(528m); // 30h x $17.60
        report.LabourPercent.Should().Be(21.1m);

        // Supervisors can't sign off their own reports.
        (await supervisor.PostJsonAsync($"/api/shift-reports/{report.Id}/review", new ReviewShiftReportRequest("ok")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var reviewed = await (await manager.PostJsonAsync($"/api/shift-reports/{report.Id}/review",
            new ReviewShiftReportRequest("Recount the drawer tomorrow."))).ReadAsAsync<ShiftReportDto>();
        reviewed.Status.Should().Be(ShiftReportStatus.Reviewed);
        reviewed.ReviewedBy.Should().Be("Maria Santos");

        (await manager.PostJsonAsync($"/api/shift-reports/{report.Id}/review", new ReviewShiftReportRequest(null)))
            .StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Duplicate_shift_report_is_409_conflict()
    {
        var supervisor = await factory.SupervisorAsync();
        (await supervisor.PostJsonAsync("/api/shift-reports", Report(OldDate(2), 900m))).StatusCode.Should().Be(HttpStatusCode.Created);
        (await supervisor.PostJsonAsync("/api/shift-reports", Report(OldDate(2), 900m))).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Cash_sales_above_total_sales_is_400_with_field_errors()
    {
        var supervisor = await factory.SupervisorAsync();
        var bad = Report(OldDate(3), 900m) with { CashSales = 9999m };

        var response = await supervisor.PostJsonAsync("/api/shift-reports", bad);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").GetProperty("CashSales")[0].GetString()
            .Should().Be("Cash sales cannot exceed total sales.");
    }

    [Fact]
    public async Task Future_dated_report_is_422()
    {
        var supervisor = await factory.SupervisorAsync();
        var response = await supervisor.PostJsonAsync("/api/shift-reports", Report(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3), 900m));
        response.StatusCode.Should().Be((HttpStatusCode)422);
    }

    [Fact]
    public async Task Cash_preview_calculates_without_saving()
    {
        var supervisor = await factory.SupervisorAsync();
        var result = await (await supervisor.PostJsonAsync("/api/shift-reports/cash-preview",
            new CashPreviewRequest(300, 500, 20, 790))).ReadAsAsync<CashReconciliationResult>();
        result.ExpectedCash.Should().Be(780);
        result.OverShort.Should().Be(10);
        result.Status.Should().Be(CashStatus.Over);
    }
}

public class InventoryAndWasteTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    [Fact]
    public async Task Manager_creates_item_201_with_location_and_duplicate_is_409()
    {
        var manager = await factory.ManagerAsync();
        var request = new CreateInventoryItemRequest("Hash Browns", ItemCategory.Produce, "bag", 20, 4, 6.25m, 6);

        var created = await manager.PostJsonAsync("/api/inventory/items", request);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location!.ToString().Should().Contain("/api/inventory/items/");
        (await created.ReadAsAsync<InventoryItemDto>()).IsLowStock.Should().BeTrue();

        (await manager.PostJsonAsync("/api/inventory/items", request)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Supervisor_count_updates_stock_and_low_stock_alerts()
    {
        var manager = await factory.ManagerAsync();
        var supervisor = await factory.SupervisorAsync();
        var item = await (await manager.PostJsonAsync("/api/inventory/items",
            new CreateInventoryItemRequest("Onion Rings", ItemCategory.Produce, "bag", 10, 12, 8m, 4))).ReadAsAsync<InventoryItemDto>();

        var count = await supervisor.PostJsonAsync("/api/inventory/counts",
            new CreateInventoryCountRequest(null, ShiftType.Close, [new(item.Id, 3)], null));
        count.StatusCode.Should().Be(HttpStatusCode.Created);
        (await count.ReadAsAsync<InventoryCountDto>()).Lines.Single().Variance.Should().Be(-9);

        var low = await (await supervisor.GetAsync("/api/inventory/low-stock")).ReadAsAsync<List<LowStockItemDto>>();
        low.Should().Contain(l => l.Id == item.Id && l.Shortfall == 7);
    }

    [Fact]
    public async Task Crew_cannot_record_inventory_counts()
    {
        var crew = await factory.CrewAsync();
        var response = await crew.PostJsonAsync("/api/inventory/counts",
            new CreateInventoryCountRequest(null, ShiftType.Close, [new(1, 3)], null));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Waste_with_zero_quantity_is_400()
    {
        var crew = await factory.CrewAsync();
        var response = await crew.PostJsonAsync("/api/waste",
            new CreateWasteEntryRequest(1, 0, WasteReason.Expired, ShiftType.Open, null, null));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Quantity");
    }

    [Fact]
    public async Task Unknown_enum_value_in_json_is_400()
    {
        var crew = await factory.CrewAsync();
        var response = await crew.PostAsync("/api/waste", new StringContent(
            """{"inventoryItemId":1,"quantity":1,"reason":"Stolen","shift":"Open"}""", System.Text.Encoding.UTF8, "application/json"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Waste_summary_reflects_seeded_history()
    {
        var manager = await factory.ManagerAsync();
        var summary = await (await manager.GetAsync("/api/waste/summary")).ReadAsAsync<WasteSummaryDto>();

        summary.Daily.Should().HaveCount(7);
        summary.TotalCost.Should().BeGreaterThan(0);
        summary.TotalCost.Should().Be(summary.Daily.Sum(d => d.TotalCost));
        summary.TopItems.Should().NotBeEmpty();
        summary.TopItems.Should().BeInDescendingOrder(t => t.TotalCost);
    }
}

public class DashboardTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    [Theory]
    [InlineData(7)]
    [InlineData(30)]
    public async Task Dashboard_returns_kpis_and_daily_series(int days)
    {
        var supervisor = await factory.SupervisorAsync();
        var dash = await (await supervisor.GetAsync($"/api/dashboard?days={days}")).ReadAsAsync<DashboardDto>();

        dash.Daily.Should().HaveCount(days);
        dash.Today.Sales.Should().BeGreaterThan(0, "seed data includes today's opening shift");
        dash.Period.LabourPercent.Should().BeInRange(10, 40);
        dash.LowStock.Should().NotBeEmpty();
        dash.RecentShiftReports.Should().HaveCount(5);
    }

    [Fact]
    public async Task Unsupported_period_is_422()
    {
        var manager = await factory.ManagerAsync();
        (await manager.GetAsync("/api/dashboard?days=12")).StatusCode.Should().Be((HttpStatusCode)422);
    }
}
