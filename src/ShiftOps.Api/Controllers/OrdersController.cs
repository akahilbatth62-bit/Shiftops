using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize(Roles = Roles.SupervisorOrAbove)]
public class OrdersController(IOrderService orders) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<SupplyOrderDto>>> List([FromQuery] OrderStatus? status, CancellationToken ct) =>
        Ok(await orders.ListAsync(status, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplyOrderDto>> Get(int id, CancellationToken ct) =>
        Ok(await orders.GetAsync(id, ct));

    /// <summary>Create a Draft order from (par - stock on hand - stock on order), rounded up to cases.</summary>
    [HttpPost("suggest")]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<SupplyOrderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SupplyOrderDto>> Suggest(CancellationToken ct)
    {
        var order = await orders.GenerateSuggestedOrderAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    /// <summary>Edit quantities on a Draft order.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<ActionResult<SupplyOrderDto>> Update(int id, UpdateSupplyOrderRequest request, CancellationToken ct) =>
        Ok(await orders.UpdateDraftAsync(id, request, ct));

    [HttpPost("{id:int}/submit")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<ActionResult<SupplyOrderDto>> Submit(int id, CancellationToken ct) =>
        Ok(await orders.SubmitAsync(id, ct));

    /// <summary>Receive a delivery: adds received quantities to stock. Supervisors usually check the truck in.</summary>
    [HttpPost("{id:int}/receive")]
    public async Task<ActionResult<SupplyOrderDto>> Receive(int id, ReceiveSupplyOrderRequest? request, CancellationToken ct) =>
        Ok(await orders.ReceiveAsync(id, request ?? new ReceiveSupplyOrderRequest(null), ct));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await orders.DeleteDraftAsync(id, ct);
        return NoContent();
    }
}
