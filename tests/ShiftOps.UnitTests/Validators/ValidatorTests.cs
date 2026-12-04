using FluentValidation.TestHelper;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Validators;

namespace ShiftOps.UnitTests.Validators;

public class ValidatorTests
{
    private static CreateShiftReportRequest Report(decimal sales = 3000, decimal cash = 700, decimal hours = 40, decimal? rate = null) =>
        new(null, ShiftType.Close, sales, cash, 300, 0, 1000, hours, rate, null, null);

    [Fact]
    public void Shift_report_cash_sales_cannot_exceed_total_sales()
    {
        var result = new CreateShiftReportRequestValidator().TestValidate(Report(sales: 500, cash: 600));
        result.ShouldHaveValidationErrorFor(r => r.CashSales).WithErrorMessage("Cash sales cannot exceed total sales.");
    }

    [Fact]
    public void Shift_report_rejects_negative_labour_and_silly_rates()
    {
        var v = new CreateShiftReportRequestValidator();
        v.TestValidate(Report(hours: -1)).ShouldHaveValidationErrorFor(r => r.LabourHours);
        v.TestValidate(Report(rate: 0)).ShouldHaveValidationErrorFor(r => r.HourlyRate);
        v.TestValidate(Report()).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Waste_quantity_must_be_positive(decimal qty)
    {
        var result = new CreateWasteEntryRequestValidator()
            .TestValidate(new CreateWasteEntryRequest(1, qty, WasteReason.Dropped, ShiftType.Open, null, null));
        result.ShouldHaveValidationErrorFor(r => r.Quantity);
    }

    [Fact]
    public void Waste_reason_must_be_a_known_value()
    {
        var result = new CreateWasteEntryRequestValidator()
            .TestValidate(new CreateWasteEntryRequest(1, 1, (WasteReason)99, ShiftType.Open, null, null));
        result.ShouldHaveValidationErrorFor(r => r.Reason);
    }

    [Fact]
    public void Inventory_count_cannot_list_the_same_item_twice()
    {
        var result = new CreateInventoryCountRequestValidator().TestValidate(
            new CreateInventoryCountRequest(null, ShiftType.Close, [new(1, 5), new(1, 6)], null));
        result.ShouldHaveValidationErrorFor(r => r.Lines).WithErrorMessage("Each item can only appear once in a count.");
    }

    [Fact]
    public void New_items_need_a_name_and_a_positive_case_size()
    {
        var result = new CreateInventoryItemRequestValidator().TestValidate(
            new CreateInventoryItemRequest("", ItemCategory.Buns, "dozen", 10, 0, 2.4m, CaseSize: 0));
        result.ShouldHaveValidationErrorFor(r => r.Name);
        result.ShouldHaveValidationErrorFor(r => r.CaseSize);
    }
}
