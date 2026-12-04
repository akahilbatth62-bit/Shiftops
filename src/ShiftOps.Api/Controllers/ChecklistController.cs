using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

[ApiController]
[Route("api/checklist-tasks")]
[Authorize(Roles = Roles.AllStaff)]
public class ChecklistController(IChecklistService checklist) : ControllerBase
{
    /// <summary>Opening/closing tasks. This is the crew's "task list".</summary>
    [HttpGet]
    public async Task<ActionResult<List<ChecklistTaskDto>>> Get([FromQuery] ChecklistPhase? phase, CancellationToken ct) =>
        Ok(await checklist.GetTasksAsync(phase, ct));

    [HttpPost]
    [Authorize(Roles = Roles.Manager)]
    [ProducesResponseType<ChecklistTaskDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ChecklistTaskDto>> Create(CreateChecklistTaskRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await checklist.CreateAsync(request, ct));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await checklist.DeactivateAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.SupervisorOrAbove)]
public class DashboardController(IDashboardService dashboard) : ControllerBase
{
    /// <summary>Today's KPIs, low stock, recent reports and a daily series for the last 7 or 30 days.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get([FromQuery] int days = 7, CancellationToken ct = default) =>
        Ok(await dashboard.GetAsync(days, ct));
}
