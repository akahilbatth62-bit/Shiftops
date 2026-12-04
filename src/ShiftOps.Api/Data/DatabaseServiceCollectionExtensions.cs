using Microsoft.EntityFrameworkCore;

namespace ShiftOps.Api.Data;

public static class DatabaseServiceCollectionExtensions
{
    /// <summary>
    /// Registers ShiftOpsDbContext backed by whichever provider is configured.
    /// The rest of the app only ever asks for ShiftOpsDbContext, so it doesn't care which database it is.
    /// </summary>
    public static IServiceCollection AddShiftOpsDatabase(this IServiceCollection services, IConfiguration config)
    {
        var options = config.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.SectionName));

        if (options.Provider == DatabaseProvider.Sqlite)
        {
            var cs = config.GetConnectionString("Sqlite") ?? "Data Source=shiftops.db";
            services.AddDbContext<ShiftOpsDbContext, SqliteShiftOpsDbContext>(o => o.UseSqlite(cs));
        }
        else
        {
            var cs = config.GetConnectionString("SqlServer")
                ?? throw new InvalidOperationException(
                    "ConnectionStrings:SqlServer is not configured. Set it via user-secrets or the " +
                    "ConnectionStrings__SqlServer environment variable, or set Database:Provider=Sqlite.");
            // EnableRetryOnFailure: SQL Server in Docker can take a few seconds to accept connections.
            services.AddDbContext<ShiftOpsDbContext, SqlServerShiftOpsDbContext>(o =>
                o.UseSqlServer(cs, sql => sql.EnableRetryOnFailure(5)));
        }

        return services;
    }
}
