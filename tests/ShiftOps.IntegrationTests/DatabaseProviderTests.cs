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

public class TimestampSerializationTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    /// <summary>Without an explicit "Z", browsers parse timestamps as local time and show the wrong hour.</summary>
    [Fact]
    public async Task Timestamps_read_from_the_database_are_serialized_as_utc()
    {
        var manager = await factory.ManagerAsync();
        var json = await (await manager.GetAsync("/api/waste")).Content.ReadAsStringAsync();

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var createdAt = doc.RootElement[0].GetProperty("createdAtUtc").GetString();
        createdAt.Should().EndWith("Z");
    }
}
