using FluentValidation;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Validators;

// FluentValidation rules run automatically before a controller action executes
// (see ValidationFilter). Invalid input never reaches the services, and the client
// gets a 400 with a field-by-field error list.

public class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public class CreateInventoryItemRequestValidator : AbstractValidator<CreateInventoryItemRequest>
{
    public CreateInventoryItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(32);
        RuleFor(x => x.ParLevel).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CurrentCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0).LessThan(10_000);
        RuleFor(x => x.CaseSize).GreaterThan(0);
    }
}

public class UpdateInventoryItemRequestValidator : AbstractValidator<UpdateInventoryItemRequest>
{
    public UpdateInventoryItemRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Unit).NotEmpty().MaximumLength(32);
        RuleFor(x => x.ParLevel).GreaterThanOrEqualTo(0);
        RuleFor(x => x.UnitCost).GreaterThanOrEqualTo(0).LessThan(10_000);
        RuleFor(x => x.CaseSize).GreaterThan(0);
    }
}

public class CreateInventoryCountRequestValidator : AbstractValidator<CreateInventoryCountRequest>
{
    public CreateInventoryCountRequestValidator()
    {
        RuleFor(x => x.Shift).IsInEnum();
        RuleFor(x => x.Lines).NotEmpty().WithMessage("A count must include at least one item.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.InventoryItemId).GreaterThan(0);
            line.RuleFor(l => l.CountedQuantity).GreaterThanOrEqualTo(0);
        });
        RuleFor(x => x.Lines)
            .Must(lines => lines.Select(l => l.InventoryItemId).Distinct().Count() == lines.Count)
            .When(x => x.Lines is { Count: > 0 })
            .WithMessage("Each item can only appear once in a count.");
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class CreateWasteEntryRequestValidator : AbstractValidator<CreateWasteEntryRequest>
{
    public CreateWasteEntryRequestValidator()
    {
        RuleFor(x => x.InventoryItemId).GreaterThan(0);
        RuleFor(x => x.Quantity).GreaterThan(0).LessThanOrEqualTo(10_000);
        RuleFor(x => x.Reason).IsInEnum();
        RuleFor(x => x.Shift).IsInEnum();
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class UpdateSupplyOrderRequestValidator : AbstractValidator<UpdateSupplyOrderRequest>
{
    public UpdateSupplyOrderRequestValidator()
    {
        RuleFor(x => x.Lines).NotNull();
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.InventoryItemId).GreaterThan(0);
            line.RuleFor(l => l.Quantity).GreaterThanOrEqualTo(0).LessThanOrEqualTo(100_000);
        });
        RuleFor(x => x.Lines)
            .Must(lines => lines.Select(l => l.InventoryItemId).Distinct().Count() == lines.Count)
            .When(x => x.Lines is not null)
            .WithMessage("Each item can only appear once in an order.");
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public class ReceiveSupplyOrderRequestValidator : AbstractValidator<ReceiveSupplyOrderRequest>
{
    public ReceiveSupplyOrderRequestValidator()
    {
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.InventoryItemId).GreaterThan(0);
            line.RuleFor(l => l.ReceivedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

public class CreateShiftReportRequestValidator : AbstractValidator<CreateShiftReportRequest>
{
    public CreateShiftReportRequestValidator()
    {
        RuleFor(x => x.Shift).IsInEnum();
        RuleFor(x => x.SalesTotal).GreaterThanOrEqualTo(0).LessThan(1_000_000);
        RuleFor(x => x.CashSales).GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(x => x.SalesTotal).WithMessage("Cash sales cannot exceed total sales.");
        RuleFor(x => x.OpeningFloat).GreaterThanOrEqualTo(0).LessThan(10_000);
        RuleFor(x => x.Payouts).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CountedCash).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LabourHours).GreaterThanOrEqualTo(0).LessThanOrEqualTo(500);
        RuleFor(x => x.HourlyRate).GreaterThan(0).LessThan(200).When(x => x.HourlyRate.HasValue);
        RuleForEach(x => x.Checklist).ChildRules(item =>
        {
            item.RuleFor(i => i.Phase).IsInEnum();
            item.RuleFor(i => i.Description).NotEmpty().MaximumLength(200);
        });
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public class ReviewShiftReportRequestValidator : AbstractValidator<ReviewShiftReportRequest>
{
    public ReviewShiftReportRequestValidator()
    {
        RuleFor(x => x.ManagerComment).MaximumLength(1000);
    }
}

public class CreateChecklistTaskRequestValidator : AbstractValidator<ShiftOps.Api.Services.CreateChecklistTaskRequest>
{
    public CreateChecklistTaskRequestValidator()
    {
        RuleFor(x => x.Phase).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200);
        RuleFor(x => x.SortOrder).InclusiveBetween(0, 1000);
    }
}
