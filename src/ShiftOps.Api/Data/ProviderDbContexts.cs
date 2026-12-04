using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ShiftOps.Api.Data;

/// <summary>SQL Server flavour of the context. Migrations live in Data/Migrations/SqlServer.</summary>
public class SqlServerShiftOpsDbContext : ShiftOpsDbContext
{
    public SqlServerShiftOpsDbContext(DbContextOptions<SqlServerShiftOpsDbContext> options) : base(options)
    {
    }
}

/// <summary>SQLite flavour of the context. Migrations live in Data/Migrations/Sqlite.</summary>
public class SqliteShiftOpsDbContext : ShiftOpsDbContext
{
    public SqliteShiftOpsDbContext(DbContextOptions<SqliteShiftOpsDbContext> options) : base(options)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        // SQLite has no real decimal type, and EF Core refuses to SUM/ORDER BY decimals there.
        // Storing them as REAL (double) lets dashboard aggregates run in the database.
        // Precision loss is irrelevant at restaurant-money scale; SQL Server keeps true decimals.
        configurationBuilder.Properties<decimal>().HaveConversion<double>();
        configurationBuilder.Properties<decimal?>().HaveConversion<double?>();
    }
}

// Design-time factories are only used by the `dotnet ef` CLI when adding migrations.
// The connection strings here are never used to talk to a real database.
public class SqlServerDesignTimeFactory : IDesignTimeDbContextFactory<SqlServerShiftOpsDbContext>
{
    public SqlServerShiftOpsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlServerShiftOpsDbContext>()
            .UseSqlServer("Server=localhost;Database=ShiftOps_Design;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
}

public class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<SqliteShiftOpsDbContext>
{
    public SqliteShiftOpsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqliteShiftOpsDbContext>()
            .UseSqlite("Data Source=design.db")
            .Options);
}
