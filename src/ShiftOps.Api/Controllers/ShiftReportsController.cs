using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Domain.Rules;
using ShiftOps.Api.DTOs;
using ShiftOps.Api.Services;

namespace ShiftOps.Api.Controllers;

[ApiController]
[Route("api/shift-reports")]
[Authorize(Roles = Roles.SupervisorOrAbove)]
public class ShiftReportsController(IShiftReportService reports) : ControllerBase
{
    /// <summary>Submit an end-of-shift report. Expected cash, over/short and labour cost are calculated by the server.</summary>
    [HttpPost]
    [ProducesResponseType<ShiftReportDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ShiftReportDto>> Submit(CreateShiftReportRequest request, CancellationToken ct)
    {
        var report = await reports.SubmitAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = report.Id }, report);
    }

    [HttpGet]
    public async Task<ActionResult<List<ShiftReportDto>>> List(
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] ShiftReportStatus? status, CancellationToken ct) =>
        Ok(await reports.ListAsync(from, to, status, ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ShiftReportDto>> Get(int id, CancellationToken ct) =>
        Ok(await reports.GetAsync(id, ct));

    /// <summary>Manager sign-off on a submitted report.</summary>
    [HttpPost("{id:int}/review")]
    [Authorize(Roles = Roles.Manager)]
    public async Task<ActionResult<ShiftReportDto>> Review(int id, ReviewShiftReportRequest request, CancellationToken ct) =>
        Ok(await reports.ReviewAsync(id, request, ct));

    /// <summary>Calculate expected cash and over/short without saving (live form preview).</summary>
    [HttpPost("cash-preview")]
    public ActionResult<CashReconciliationResult> CashPreview(CashPreviewRequest request) =>
        Ok(reports.PreviewCash(request));
}
