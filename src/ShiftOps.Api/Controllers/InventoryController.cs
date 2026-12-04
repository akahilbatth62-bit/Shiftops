using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

[ApiController]
[Route("api/inventory")]
[Authorize(Roles = Roles.AllStaff)]
public class InventoryController(IInventoryService inventory) : ControllerBase
{
    /// <summary>List items. Everyone can read (crew need the list to log waste).</summary>
    [HttpGet("items")]
    public async Task<ActionResult<List<InventoryItemDto>>> GetItems(
        [FromQuery] ItemCategory? category, [FromQuery] bool lowStockOnly = false, [FromQuery] bool includeInactive = false,
        CancellationToken ct = default) =>
        Ok(await inventory.GetItemsAsync(category, lowStockOnly, includeInactive, ct));

    [HttpGet("items/{id:int}")]
    public async Task<ActionResult<InventoryItemDto>> GetItem(int id, CancellationToken ct) =>
        Ok(await inventory.GetItemAsync(id, ct));

    /// <summary>Create an item (Manager).</summary>
    [HttpPost("items")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<InventoryItemDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<InventoryItemDto>> CreateItem(CreateInventoryItemRequest request, CancellationToken ct)
    {
        var item = await inventory.CreateItemAsync(request, ct);
        // 201 + Location header pointing at the new resource is the REST convention.
        return CreatedAtAction(nameof(GetItem), new { id = item.Id }, item);
    }

    [HttpPut("items/{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<ActionResult<InventoryItemDto>> UpdateItem(int id, UpdateInventoryItemRequest request, CancellationToken ct) =>
        Ok(await inventory.UpdateItemAsync(id, request, ct));

    /// <summary>Deactivate (soft delete) an item.</summary>
    [HttpDelete("items/{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<IActionResult> DeleteItem(int id, CancellationToken ct)
    {
        await inventory.DeactivateItemAsync(id, ct);
        return NoContent();
    }

    /// <summary>Items below par, most urgent first.</summary>
    [HttpGet("low-stock")]
    [Authorize(Roles = Roles.SupervisorOrAbove)]
    public async Task<ActionResult<List<LowStockItemDto>>> LowStock(CancellationToken ct) =>
        Ok(await inventory.GetLowStockAsync(ct));

    /// <summary>Record a physical stock count; resets each counted item's current count.</summary>
    [HttpPost("counts")]
    [Authorize(Roles = Roles.SupervisorOrAbove)]
    [ProducesResponseType<InventoryCountDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<InventoryCountDto>> RecordCount(CreateInventoryCountRequest request, CancellationToken ct)
    {
        var count = await inventory.RecordCountAsync(request, ct);
        return CreatedAtAction(nameof(GetCount), new { id = count.Id }, count);
    }

    [HttpGet("counts")]
    [Authorize(Roles = Roles.SupervisorOrAbove)]
    public async Task<ActionResult<List<InventoryCountDto>>> GetCounts([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        Ok(await inventory.GetCountsAsync(from, to, ct));

    [HttpGet("counts/{id:int}")]
    [Authorize(Roles = Roles.SupervisorOrAbove)]
    public async Task<ActionResult<InventoryCountDto>> GetCount(int id, CancellationToken ct) =>
        Ok(await inventory.GetCountAsync(id, ct));
}
