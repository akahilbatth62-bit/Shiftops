using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShiftOps.Api.Data;

namespace ShiftOps.IntegrationTests;

public class DatabaseProviderTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    /// <summary>Guards the CI SQL Server job: proves the tests really ran against the provider we think.</summary>
    [Fact]
    public async Task Tests_run_against_the_configured_provider_with_all_migrations_applied()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShiftOpsDbContext>();

        db.Database.ProviderName.Should().EndWith(factory.UsesSqlServer ? "SqlServer" : "Sqlite");
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.InventoryItems.CountAsync()).Should().BeGreaterThan(20);
    }
}
