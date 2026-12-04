namespace ShiftOps.Api.Data;

public enum DatabaseProvider
{
    SqlServer,
    Sqlite
}

/// <summary>Bound from the "Database" section of configuration (appsettings / env vars).</summary>
public class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>"SqlServer" (default, production) or "Sqlite" (zero-install local dev).</summary>
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.SqlServer;

    /// <summary>Apply pending EF Core migrations when the API starts.</summary>
    public bool MigrateOnStartup { get; set; } = true;

    /// <summary>Insert demo data (users, items, 30 days of history) if the database is empty.</summary>
    public bool SeedOnStartup { get; set; } = true;

    /// <summary>
    /// Delete and re-create the database on every start. Used for the free Render demo:
    /// its disk is wiped on restart anyway, and re-seeding keeps the 30 days of demo data ending "today".
    /// Never turn this on for a real store.
    /// </summary>
    public bool ResetOnStartup { get; set; }
}
