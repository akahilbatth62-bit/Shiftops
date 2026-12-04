using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class ShiftReportServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly ShiftReportService _sut;

    public ShiftReportServiceTests()
    {
        _sut = new ShiftReportService(_t.Db, _t.CurrentUser, _t.Clock, _t.Store);
        _t.CurrentUser.UserId = _t.Supervisor.Id;
    }

    public void Dispose() => _t.Dispose();

    private static CreateShiftReportRequest Req(ShiftType shift = ShiftType.Close, decimal counted = 1000m,
        decimal? rate = null, List<ChecklistItemRequest>? checklist = null, DateOnly? date = null) =>
        new(date, shift, SalesTotal: 3200m, CashSales: 712.50m, OpeningFloat: 300m, Payouts: 12.50m,
            CountedCash: counted, LabourHours: 42.5m, HourlyRate: rate, Checklist: checklist, Notes: null);

    [Fact]
    public async Task Submitting_calculates_cash_reconciliation_and_labour_on_the_server()
    {
        var report = await _sut.SubmitAsync(Req(counted: 985.00m));

        report.ExpectedCash.Should().Be(1000.00m);   // 300 + 712.50 - 12.50
        report.OverShort.Should().Be(-15.00m);
        report.CashStatus.Should().Be(CashStatus.Short);
        report.HourlyRate.Should().Be(17.60m, "store default rate is used when none is given");
        report.LabourCost.Should().Be(748.00m);
        report.LabourPercent.Should().Be(23.4m);
        report.Status.Should().Be(ShiftReportStatus.Submitted);
        report.Supervisor.Should().Be("Sup");
    }

    [Fact]
    public async Task A_custom_hourly_rate_overrides_the_store_default()
    {
        var report = await _sut.SubmitAsync(Req(rate: 20m));
        report.LabourCost.Should().Be(850.00m);
    }

    [Fact]
    public async Task Only_one_report_per_shift_per_day()
    {
        await _sut.SubmitAsync(Req(ShiftType.Close));

        var act = () => _sut.SubmitAsync(Req(ShiftType.Close));

        await act.Should().ThrowAsync<ConflictException>();
        (await _sut.SubmitAsync(Req(ShiftType.Open))).Shift.Should().Be(ShiftType.Open, "a different shift is fine");
    }

    [Fact]
    public async Task Reports_cannot_be_submitted_for_the_future()
    {
        var act = () => _sut.SubmitAsync(Req(date: TestDb.Today.AddDays(1)));
        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Without_a_checklist_the_store_template_is_copied_unticked()
    {
        _t.Db.ChecklistTasks.AddRange(
            new ChecklistTask { Phase = ChecklistPhase.Closing, Description = "Filter oil", SortOrder = 1 },
            new ChecklistTask { Phase = ChecklistPhase.Opening, Description = "Turn on grills", SortOrder = 1 },
            new ChecklistTask { Phase = ChecklistPhase.Opening, Description = "Retired task", IsActive = false });
        await _t.Db.SaveChangesAsync();

        var report = await _sut.SubmitAsync(Req());

        report.ChecklistTotal.Should().Be(2);
        report.ChecklistCompleted.Should().Be(0);
    }

    [Fact]
    public async Task Checklist_completion_is_counted()
    {
        var report = await _sut.SubmitAsync(Req(checklist:
        [
            new(ChecklistPhase.Closing, "Filter oil", true),
            new(ChecklistPhase.Closing, "Lock doors", true),
            new(ChecklistPhase.Closing, "Take out garbage", false),
        ]));

        report.ChecklistCompleted.Should().Be(2);
        report.ChecklistTotal.Should().Be(3);
    }

    [Fact]
    public async Task Manager_review_records_who_and_when_and_can_only_happen_once()
    {
        var report = await _sut.SubmitAsync(Req());
        _t.CurrentUser.UserId = _t.Manager.Id;

        var reviewed = await _sut.ReviewAsync(report.Id, new ReviewShiftReportRequest("Good shift"));

        reviewed.Status.Should().Be(ShiftReportStatus.Reviewed);
        reviewed.ReviewedBy.Should().Be("Mgr");
        reviewed.ReviewedAtUtc.Should().Be(TestDb.FixedNow.UtcDateTime);
        reviewed.ManagerComment.Should().Be("Good shift");

        var again = () => _sut.ReviewAsync(report.Id, new ReviewShiftReportRequest(null));
        await again.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public void Cash_preview_uses_the_configured_tolerance()
    {
        _sut.PreviewCash(new CashPreviewRequest(300, 700, 0, 996)).Status.Should().Be(CashStatus.Balanced);
        _sut.PreviewCash(new CashPreviewRequest(300, 700, 0, 990)).Status.Should().Be(CashStatus.Short);
    }
}
