using Microsoft.EntityFrameworkCore;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;

namespace ShiftOps.Api.Services;

public record CreateChecklistTaskRequest(ChecklistPhase Phase, string Description, int SortOrder);

public interface IChecklistService
{
    Task<List<ChecklistTaskDto>> GetTasksAsync(ChecklistPhase? phase, CancellationToken ct = default);
    Task<ChecklistTaskDto> CreateAsync(CreateChecklistTaskRequest request, CancellationToken ct = default);
    Task DeactivateAsync(int id, CancellationToken ct = default);
}

/// <summary>Opening/closing task templates — the "tasks" crew members see on their screen.</summary>
public class ChecklistService(ShiftOpsDbContext db) : IChecklistService
{
    public async Task<List<ChecklistTaskDto>> GetTasksAsync(ChecklistPhase? phase, CancellationToken ct = default)
    {
        var query = db.ChecklistTasks.AsNoTracking().Where(t => t.IsActive);
        if (phase.HasValue) query = query.Where(t => t.Phase == phase.Value);
        return await query.OrderBy(t => t.Phase).ThenBy(t => t.SortOrder)
            .Select(t => new ChecklistTaskDto(t.Id, t.Phase, t.Description, t.SortOrder))
            .ToListAsync(ct);
    }

    public async Task<ChecklistTaskDto> CreateAsync(CreateChecklistTaskRequest request, CancellationToken ct = default)
    {
        var task = new ChecklistTask { Phase = request.Phase, Description = request.Description.Trim(), SortOrder = request.SortOrder };
        db.ChecklistTasks.Add(task);
        await db.SaveChangesAsync(ct);
        return new ChecklistTaskDto(task.Id, task.Phase, task.Description, task.SortOrder);
    }

    public async Task DeactivateAsync(int id, CancellationToken ct = default)
    {
        var task = await db.ChecklistTasks.FindAsync([id], ct) ?? throw NotFoundException.For<ChecklistTask>(id);
        task.IsActive = false;
        await db.SaveChangesAsync(ct);
    }
}
