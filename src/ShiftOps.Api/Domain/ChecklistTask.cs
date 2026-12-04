namespace ShiftOps.Api.Domain;

/// <summary>
/// A template task ("Calibrate fryer thermometers") that appears on opening/closing checklists.
/// Shift reports copy these into ShiftReportChecklistItem so history is preserved if a task is edited later.
/// </summary>
public class ChecklistTask
{
    public int Id { get; set; }
    public ChecklistPhase Phase { get; set; }
    public string Description { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
