using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ShiftOps.Api.Data;
using ShiftOps.Api.DTOs;

namespace ShiftOps.IntegrationTests;

/// <summary>
/// Boots the REAL API in memory (same Program.cs, middleware, auth and database code)
/// and gives tests an HttpClient that talks to it without opening a network port.
///
/// Database:
///  - default: a private in-memory SQLite database per factory (works on any laptop)
///  - if TEST_SQLSERVER_CONNECTION is set (CI does this): a throwaway SQL Server database,
///    so the exact same tests also prove the SQL Server migrations and queries work.
/// </summary>
public class ShiftOpsApiFactory : WebApplicationFactory<Program>
{
    public const string TestJwtKey = "integration-tests-signing-key-that-is-long-enough-1234567890";

    private readonly string _dbName = $"ShiftOpsTests_{Guid.NewGuid():N}";
    private readonly string? _sqlServerBase = Environment.GetEnvironmentVariable("TEST_SQLSERVER_CONNECTION");
    private SqliteConnection? _keepAlive;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public bool UsesSqlServer => !string.IsNullOrWhiteSpace(_sqlServerBase);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // UseSetting values are visible while Program.cs is still building its services.
        builder.UseSetting("Jwt:Key", TestJwtKey);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedOnStartup", "true");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");

        if (UsesSqlServer)
        {
            builder.UseSetting("Database:Provider", "SqlServer");
            builder.UseSetting("ConnectionStrings:SqlServer", $"{_sqlServerBase};Database={_dbName}");
        }
        else
        {
            // A named shared-cache in-memory DB lives as long as one connection stays open.
            var cs = $"Data Source={_dbName};Mode=Memory;Cache=Shared";
            _keepAlive = new SqliteConnection(cs);
            _keepAlive.Open();
            builder.UseSetting("Database:Provider", "Sqlite");
            builder.UseSetting("ConnectionStrings:Sqlite", cs);
        }
    }

    /// <summary>An HttpClient already logged in as the given demo user.</summary>
    public async Task<HttpClient> ClientForAsync(string username, string password)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    public Task<HttpClient> ManagerAsync() => ClientForAsync(DataSeeder.ManagerUsername, DataSeeder.ManagerPassword);
    public Task<HttpClient> SupervisorAsync() => ClientForAsync(DataSeeder.SupervisorUsername, DataSeeder.SupervisorPassword);
    public Task<HttpClient> CrewAsync() => ClientForAsync(DataSeeder.CrewUsername, DataSeeder.CrewPassword);

    public override async ValueTask DisposeAsync()
    {
        if (UsesSqlServer)
        {
            // Drop the throwaway database so CI doesn't accumulate them.
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ShiftOpsDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        _keepAlive?.Dispose();
        GC.SuppressFinalize(this);
    }
}

public static class HttpExtensions
{
    public static async Task<T> ReadAsAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ShiftOpsApiFactory.Json))!;

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PostAsJsonAsync(url, body, ShiftOpsApiFactory.Json);

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient client, string url, T body) =>
        client.PutAsJsonAsync(url, body, ShiftOpsApiFactory.Json);
}
