using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class OrderServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly OrderService _sut;

    public OrderServiceTests() => _sut = new OrderService(_t.Db, _t.CurrentUser, _t.Clock);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Suggested_order_includes_only_items_below_par_rounded_to_cases()
    {
        var patties = _t.AddItem("Patties", par: 600, current: 307, unitCost: 0.85m, caseSize: 120);
        _t.AddItem("Buns", par: 40, current: 45, caseSize: 6);       // above par
        var inactive = _t.AddItem("Retired", par: 10, current: 0, active: false);

        var order = await _sut.GenerateSuggestedOrderAsync();

        order.Status.Should().Be(OrderStatus.Draft);
        order.Lines.Should().ContainSingle();
        var line = order.Lines.Single();
        line.InventoryItemId.Should().Be(patties.Id);
        line.SuggestedQuantity.Should().Be(360);
        line.Quantity.Should().Be(360);
        line.LineTotal.Should().Be(306.00m);
        order.Total.Should().Be(306.00m);
        order.Lines.Should().NotContain(l => l.InventoryItemId == inactive.Id);
    }

    [Fact]
    public async Task Suggestion_subtracts_quantities_already_on_a_submitted_order()
    {
        var cups = _t.AddItem("Cups", par: 30, current: 10, caseSize: 10);
        _t.Db.SupplyOrders.Add(new SupplyOrder
        {
            Status = OrderStatus.Submitted, CreatedByUserId = _t.Manager.Id, CreatedAtUtc = DateTime.UtcNow,
            Lines = { new SupplyOrderLine { InventoryItemId = cups.Id, Quantity = 10, UnitCost = 1 } },
        });
        await _t.Db.SaveChangesAsync();

        var order = await _sut.GenerateSuggestedOrderAsync();

        order.Lines.Single().Quantity.Should().Be(10, "30 par - 10 on hand - 10 on the truck = 10");
    }

    [Fact]
    public async Task Only_one_draft_order_can_exist_at_a_time()
    {
        _t.AddItem("Patties", 100, 0);
        await _sut.GenerateSuggestedOrderAsync();

        var act = () => _sut.GenerateSuggestedOrderAsync();

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*already exists*");
    }

    [Fact]
    public async Task Nothing_to_order_when_everything_is_at_par()
    {
        _t.AddItem("Patties", 100, 100);
        var act = () => _sut.GenerateSuggestedOrderAsync();
        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Manager_can_edit_a_draft_change_remove_and_add_lines()
    {
        var patties = _t.AddItem("Patties", 100, 0);
        var buns = _t.AddItem("Buns", 40, 0);
        var sauce = _t.AddItem("Sauce", 5, 10, unitCost: 19.75m); // above par, manager adds it anyway
        var draft = await _sut.GenerateSuggestedOrderAsync();

        var updated = await _sut.UpdateDraftAsync(draft.Id, new UpdateSupplyOrderRequest(
        [
            new(patties.Id, 150),  // change quantity
            new(buns.Id, 0),       // zero = remove
            new(sauce.Id, 2),      // new line
        ], "Long weekend"));

        updated.Lines.Should().HaveCount(2);
        updated.Lines.Single(l => l.InventoryItemId == patties.Id).Should().Match<SupplyOrderLineDto>(l => l.Quantity == 150 && l.SuggestedQuantity == 100);
        updated.Lines.Single(l => l.InventoryItemId == sauce.Id).Should().Match<SupplyOrderLineDto>(l => l.SuggestedQuantity == 0 && l.LineTotal == 39.50m);
        updated.Notes.Should().Be("Long weekend");
    }

    [Fact]
    public async Task Submitting_locks_the_order_against_further_edits()
    {
        var item = _t.AddItem("Patties", 100, 0);
        var draft = await _sut.GenerateSuggestedOrderAsync();

        var submitted = await _sut.SubmitAsync(draft.Id);
        submitted.Status.Should().Be(OrderStatus.Submitted);
        submitted.SubmittedAtUtc.Should().Be(TestDb.FixedNow.UtcDateTime);

        var edit = () => _sut.UpdateDraftAsync(draft.Id, new UpdateSupplyOrderRequest([new(item.Id, 5)], null));
        await edit.Should().ThrowAsync<ConflictException>();
        var resubmit = () => _sut.SubmitAsync(draft.Id);
        await resubmit.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Receiving_adds_the_full_ordered_quantity_to_stock_by_default()
    {
        var item = _t.AddItem("Patties", par: 100, current: 20, caseSize: 10);
        var draft = await _sut.GenerateSuggestedOrderAsync();
        await _sut.SubmitAsync(draft.Id);

        var received = await _sut.ReceiveAsync(draft.Id, new ReceiveSupplyOrderRequest(null));

        received.Status.Should().Be(OrderStatus.Received);
        received.Lines.Single().ReceivedQuantity.Should().Be(80);
        _t.Reload(item).CurrentCount.Should().Be(100);
    }

    [Fact]
    public async Task A_short_shipment_only_adds_what_actually_arrived()
    {
        var item = _t.AddItem("Patties", par: 100, current: 20, caseSize: 10);
        var draft = await _sut.GenerateSuggestedOrderAsync();
        await _sut.SubmitAsync(draft.Id);

        await _sut.ReceiveAsync(draft.Id, new ReceiveSupplyOrderRequest([new(item.Id, 50)]));

        _t.Reload(item).CurrentCount.Should().Be(70);
    }

    [Fact]
    public async Task A_draft_cannot_be_received_before_it_is_submitted()
    {
        _t.AddItem("Patties", 100, 0);
        var draft = await _sut.GenerateSuggestedOrderAsync();

        var act = () => _sut.ReceiveAsync(draft.Id, new ReceiveSupplyOrderRequest(null));

        await act.Should().ThrowAsync<ConflictException>().WithMessage("*only Submitted orders can be received*");
    }

    [Fact]
    public async Task Receiving_an_item_that_is_not_on_the_order_is_rejected()
    {
        _t.AddItem("Patties", 100, 0);
        var other = _t.AddItem("Other", 1, 5);
        var draft = await _sut.GenerateSuggestedOrderAsync();
        await _sut.SubmitAsync(draft.Id);

        var act = () => _sut.ReceiveAsync(draft.Id, new ReceiveSupplyOrderRequest([new(other.Id, 1)]));

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Only_drafts_can_be_deleted()
    {
        _t.AddItem("Patties", 100, 0);
        var draft = await _sut.GenerateSuggestedOrderAsync();
        await _sut.SubmitAsync(draft.Id);

        var act = () => _sut.DeleteDraftAsync(draft.Id);

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Getting_a_missing_order_throws_not_found()
    {
        var act = () => _sut.GetAsync(404);
        await act.Should().ThrowAsync<NotFoundException>();
    }
}
