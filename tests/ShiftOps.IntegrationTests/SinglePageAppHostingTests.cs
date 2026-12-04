using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;

namespace ShiftOps.IntegrationTests;

/// <summary>
/// Boots the API the way the Render image does: a built React app in wwwroot and
/// Database:ResetOnStartup=true. (The default factory has no wwwroot, like local dev.)
/// </summary>
public class SpaHostingFactory : ShiftOpsApiFactory
{
    public string WebRoot { get; } = Directory.CreateTempSubdirectory("shiftops-wwwroot-").FullName;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        File.WriteAllText(Path.Combine(WebRoot, "index.html"), "<!doctype html><div id=\"root\">ShiftOps SPA</div>");
        File.WriteAllText(Path.Combine(WebRoot, "app.js"), "console.log('app');");
        builder.UseSetting(WebHostDefaults.WebRootKey, WebRoot);
        builder.UseSetting("Database:ResetOnStartup", "true");
        if (!UsesSqlServer)
        {
            // Like Render: a real SQLite FILE. (A shared in-memory database can't be deleted
            // while a connection holds it open, so it can't exercise the reset.)
            builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={Path.Combine(WebRoot, "shiftops.db")};Pooling=False");
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        try { Directory.Delete(WebRoot, recursive: true); } catch (IOException) { /* temp dir; best effort */ }
    }
}

public class SinglePageAppHostingTests(SpaHostingFactory factory) : IClassFixture<SpaHostingFactory>
{
    [Theory]
    [InlineData("/")]
    [InlineData("/shift-reports")]   // React Router deep link: a browser refresh must still load the app
    [InlineData("/orders/42")]
    public async Task Ui_routes_return_index_html_without_logging_in(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        (await response.Content.ReadAsStringAsync()).Should().Contain("ShiftOps SPA");
    }

    [Fact]
    public async Task Static_assets_are_served()
    {
        var response = await factory.CreateClient().GetAsync("/app.js");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("console.log");
    }

    [Fact]
    public async Task Unknown_api_routes_are_404_not_the_html_page()
    {
        var response = await factory.CreateClient().GetAsync("/api/does-not-exist");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("ShiftOps SPA");
    }

    [Fact]
    public async Task Api_data_still_requires_a_token()
    {
        (await factory.CreateClient().GetAsync("/api/inventory/items")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var crew = await factory.CrewAsync();
        (await crew.GetAsync("/api/inventory/items")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_on_startup_wipes_old_data_and_reseeds_the_demo()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ShiftOpsDbContext>();
        db.ChecklistTasks.Add(new ChecklistTask { Phase = ChecklistPhase.Opening, Description = "Left over from a previous run" });
        await db.SaveChangesAsync();

        await DbInitializer.InitializeAsync(factory.Services); // what happens on the next boot

        (await db.ChecklistTasks.AnyAsync(t => t.Description == "Left over from a previous run")).Should().BeFalse();
        (await db.Users.CountAsync()).Should().Be(5);
        (await db.ShiftReports.CountAsync()).Should().BeGreaterThan(50);
    }
}
