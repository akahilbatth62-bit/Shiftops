using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

[ApiController]
[Route("api/waste")]
[Authorize(Roles = Roles.SupervisorOrAbove)]
public class WasteController(IWasteService waste) : ControllerBase
{
    /// <summary>Log wasted product. Crew can do this too — the person who dropped it should log it.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.AllStaff)]
    [ProducesResponseType<WasteEntryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<WasteEntryDto>> Log(CreateWasteEntryRequest request, CancellationToken ct)
    {
        var entry = await waste.LogAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, entry);
    }

    [HttpGet]
    public async Task<ActionResult<List<WasteEntryDto>>> List(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] ShiftType? shift, CancellationToken ct) =>
        Ok(await waste.ListAsync(from, to, shift, ct));

    /// <summary>Totals by day, week and reason plus the top wasted items. Defaults to the last 7 days.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<WasteSummaryDto>> Summary(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] int top = 5, CancellationToken ct = default) =>
        Ok(await waste.GetSummaryAsync(from, to, top, ct));

    /// <summary>Remove a mistaken entry and return the quantity to stock (Manager).</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await waste.DeleteAsync(id, ct);
        return NoContent();
    }
}
