namespace ShiftOps.Api.Auth;

/// <summary>
/// Role names used in [Authorize(Roles = ...)]. Comma-separated means "any of these".
/// Constants avoid typos like "manager" vs "Manager" silently locking people out.
/// </summary>
public static class Roles
{
    public const string Manager = nameof(Domain.UserRole.Manager);
    public const string Supervisor = nameof(Domain.UserRole.Supervisor);
    public const string Crew = nameof(Domain.UserRole.Crew);

    public const string SupervisorOrAbove = Manager + "," + Supervisor;
    public const string AllStaff = Manager + "," + Supervisor + "," + Crew;
}
