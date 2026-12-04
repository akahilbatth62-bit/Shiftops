using System.Net;
using System.Net.Http.Json;
using ShiftOps.Api.Domain;
using ShiftOps.Api.DTOs;

namespace ShiftOps.IntegrationTests;

public class AuthAndPermissionTests(ShiftOpsApiFactory factory) : IClassFixture<ShiftOpsApiFactory>
{
    [Fact]
    public async Task Health_check_is_public()
    {
        var response = await factory.CreateClient().GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Swagger_document_is_served()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/v1/swagger.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("/api/shift-reports");
    }

    [Fact]
    public async Task Login_with_demo_manager_returns_token_and_role()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("manager", "Manager123!"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadAsAsync<LoginResponse>();
        body.Token.Should().NotBeNullOrWhiteSpace();
        body.User.Role.Should().Be("Manager");
    }

    [Fact]
    public async Task Wrong_password_is_401_problem_details()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("manager", "nope"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync()).Should().Contain("Invalid username or password");
    }

    [Fact]
    public async Task Empty_login_body_fails_validation_with_400()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("", ""));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Username");
    }

    [Fact]
    public async Task Requests_without_a_token_are_401()
    {
        var response = await factory.CreateClient().GetAsync("/api/inventory/items");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_tampered_token_is_rejected()
    {
        var client = await factory.CrewAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token[..^4] + "AAAA");

        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_the_logged_in_user()
    {
        var client = await factory.SupervisorAsync();
        var me = await (await client.GetAsync("/api/auth/me")).ReadAsAsync<UserDto>();
        me.Username.Should().Be("supervisor");
        me.Role.Should().Be("Supervisor");
    }

    [Theory]
    [InlineData("GET", "/api/dashboard")]
    [InlineData("GET", "/api/shift-reports")]
    [InlineData("GET", "/api/orders")]
    [InlineData("POST", "/api/orders/suggest")]
    [InlineData("GET", "/api/waste/summary")]
    [InlineData("GET", "/api/users")]
    [InlineData("GET", "/api/inventory/low-stock")]
    public async Task Crew_cannot_reach_manager_or_supervisor_endpoints(string method, string url)
    {
        var client = await factory.CrewAsync();
        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Crew_can_view_tasks_and_items_and_log_waste()
    {
        var client = await factory.CrewAsync();

        var tasks = await (await client.GetAsync("/api/checklist-tasks")).ReadAsAsync<List<ChecklistTaskDto>>();
        tasks.Should().NotBeEmpty();

        var items = await (await client.GetAsync("/api/inventory/items")).ReadAsAsync<List<InventoryItemDto>>();
        var fries = items.First(i => i.Name == "Frozen French Fries");

        var response = await client.PostJsonAsync("/api/waste",
            new CreateWasteEntryRequest(fries.Id, 1, WasteReason.Dropped, ShiftType.Mid, null, "Bag split"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.ReadAsAsync<WasteEntryDto>()).TotalCost.Should().Be(fries.UnitCost);
    }

    [Theory]
    [InlineData("POST", "/api/orders/suggest")]
    [InlineData("POST", "/api/shift-reports/1/review")]
    [InlineData("DELETE", "/api/inventory/items/1")]
    [InlineData("GET", "/api/users")]
    public async Task Supervisor_cannot_do_manager_only_actions(string method, string url)
    {
        var client = await factory.SupervisorAsync();
        var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };
        (await client.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Manager_can_list_users()
    {
        var client = await factory.ManagerAsync();
        var users = await (await client.GetAsync("/api/users")).ReadAsAsync<List<UserDto>>();
        users.Select(u => u.Role).Distinct().Should().BeEquivalentTo(["Manager", "Supervisor", "Crew"]);
    }
}
