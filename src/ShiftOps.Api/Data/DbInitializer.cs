using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ShiftOps.Api.Common;
using ShiftOps.Api.Domain;

namespace ShiftOps.Api.Data;

public static class DbInitializer
{
    /// <summary>Apply migrations and seed demo data, as configured. Runs once at startup.</summary>
    public static async Task InitializeAsync(IServiceProvider services, bool reset = false, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var options = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;
        var db = sp.GetRequiredService<ShiftOpsDbContext>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        reset |= options.ResetOnStartup;
        if (reset)
        {
            logger.LogWarning("Resetting database: all data will be deleted.");
            await db.Database.EnsureDeletedAsync(ct);
        }

        if (options.MigrateOnStartup || reset)
        {
            // Migrate() creates the database if needed and applies any migrations not yet
            // recorded in the __EFMigrationsHistory table. Safe to run on every start.
            await db.Database.MigrateAsync(ct);
        }

        if (options.SeedOnStartup || reset)
        {
            var clock = sp.GetRequiredService<BusinessClock>();
            await DataSeeder.SeedAsync(db, sp.GetRequiredService<IPasswordHasher<User>>(), clock.Today, clock.UtcNow, ct);
            logger.LogInformation("Database ready ({Provider}).", db.Database.ProviderName);
        }
    }
}
