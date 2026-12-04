using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;
using ShiftOps.UnitTests.Helpers;

namespace ShiftOps.UnitTests.Services;

public class InventoryServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private readonly InventoryService _sut;

    public InventoryServiceTests() => _sut = new InventoryService(_t.Db, _t.CurrentUser, _t.Clock);

    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task A_stock_count_resets_current_count_and_records_variance()
    {
        var patties = _t.AddItem("Patties", par: 600, current: 320, unitCost: 0.85m);
        _t.CurrentUser.UserId = _t.Supervisor.Id;

        var count = await _sut.RecordCountAsync(new CreateInventoryCountRequest(
            null, ShiftType.Close, [new(patties.Id, 300)], "Nightly count"));

        _t.Reload(patties).CurrentCount.Should().Be(300);
        var line = count.Lines.Single();
        line.SystemQuantity.Should().Be(320);
        line.Variance.Should().Be(-20, "20 patties are unaccounted for");
        line.VarianceCost.Should().Be(-17.00m);
        count.CountedBy.Should().Be("Sup");
        count.BusinessDate.Should().Be(TestDb.Today);
    }

    [Fact]
    public async Task Counting_an_unknown_item_is_not_found_and_changes_nothing()
    {
        var item = _t.AddItem("Buns", 40, 10);

        var act = () => _sut.RecordCountAsync(new CreateInventoryCountRequest(
            null, ShiftType.Close, [new(item.Id, 5), new(999, 1)], null));

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("*999*");
        _t.Reload(item).CurrentCount.Should().Be(10);
    }

    [Fact]
    public async Task Low_stock_lists_active_items_below_par_most_urgent_first()
    {
        _t.AddItem("Half full", par: 100, current: 50);
        _t.AddItem("Nearly empty", par: 10, current: 1);
        _t.AddItem("Fine", par: 10, current: 10);
        _t.AddItem("Inactive", par: 10, current: 0, active: false);

        var low = await _sut.GetLowStockAsync();

        low.Select(l => l.Name).Should().Equal("Nearly empty", "Half full");
        low[0].Shortfall.Should().Be(9);
    }

    [Fact]
    public async Task Item_names_must_be_unique_ignoring_case()
    {
        _t.AddItem("Brioche Buns", 10, 10);

        var act = () => _sut.CreateItemAsync(new CreateInventoryItemRequest("brioche buns", ItemCategory.Buns, "dozen", 10, 0, 4.8m));

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Updating_an_item_never_changes_its_stock_count()
    {
        var item = _t.AddItem("Tomatoes", 25, 12, unitCost: 3.8m);

        var updated = await _sut.UpdateItemAsync(item.Id,
            new UpdateInventoryItemRequest("Roma Tomatoes", ItemCategory.Produce, "kg", 30, 4.10m, 10, true));

        updated.CurrentCount.Should().Be(12);
        updated.ParLevel.Should().Be(30);
        updated.IsLowStock.Should().BeTrue();
        updated.Name.Should().Be("Roma Tomatoes");
    }

    [Fact]
    public async Task Deleting_an_item_is_a_soft_delete()
    {
        var item = _t.AddItem("Old sauce", 5, 5);

        await _sut.DeactivateItemAsync(item.Id);

        (await _sut.GetItemsAsync(null, false, includeInactive: false)).Should().BeEmpty();
        (await _sut.GetItemsAsync(null, false, includeInactive: true)).Should().ContainSingle(i => !i.IsActive);
    }

    [Fact]
    public async Task Items_can_be_filtered_by_category_and_low_stock()
    {
        _t.AddItem("Cola", 4, 1, category: ItemCategory.Beverages);
        _t.AddItem("Water", 4, 10, category: ItemCategory.Beverages);
        _t.AddItem("Patty", 4, 1, category: ItemCategory.Patties);

        var result = await _sut.GetItemsAsync(ItemCategory.Beverages, lowStockOnly: true, includeInactive: false);

        result.Should().ContainSingle().Which.Name.Should().Be("Cola");
    }
}
