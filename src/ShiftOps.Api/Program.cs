using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using PasswordHasherOfUser = Microsoft.AspNetCore.Identity.PasswordHasher<ShiftOps.Api.Domain.User>;
using IPasswordHasherOfUser = Microsoft.AspNetCore.Identity.IPasswordHasher<ShiftOps.Api.Domain.User>;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ShiftOps.Api.Auth;
using ShiftOps.Api.Common;
using ShiftOps.Api.Data;
using ShiftOps.Api.Domain;
using ShiftOps.Api.Middleware;
using ShiftOps.Api.Services;

// Program.cs is the equivalent of an Express app's index.js: register services
// (dependency injection), then build the HTTP pipeline (middleware), then run.

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Hosting platforms like Render tell the app which port to listen on via the PORT variable.
// Locally it isn't set, so launchSettings.json / ASPNETCORE_URLS decide as usual.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// ---------- Configuration ----------
builder.Services.Configure<StoreOptions>(config.GetSection(StoreOptions.SectionName));
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.SectionName));

// ---------- Database (SQL Server or SQLite, chosen by Database:Provider) ----------
builder.Services.AddShiftOpsDatabase(config);

// ---------- Application services ----------
// "Scoped" = one instance per HTTP request, the same lifetime as the DbContext they use.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BusinessClock>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddSingleton<IPasswordHasherOfUser, PasswordHasherOfUser>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IWasteService, WasteService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IShiftReportService, ShiftReportService>();
builder.Services.AddScoped<IChecklistService, ChecklistService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();

// Finds every AbstractValidator<T> in this assembly and registers it as IValidator<T>.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddControllers(o => o.Filters.Add<ValidationFilter>())
    // Send enums as "Manager" / "Expired" instead of 2 / 0 so the API is self-describing.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// ---------- Errors: RFC 7807 ProblemDetails everywhere ----------
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// ---------- Authentication (who are you?) & authorization (what may you do?) ----------
var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Key))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Jwt:Key is not configured. Set the Jwt__Key environment variable (32+ characters).");

    // Development convenience: a random key per run, so a fresh clone works without setup.
    // Tokens become invalid when the API restarts; run setup.ps1 to store a permanent dev key in user-secrets.
    jwt.Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    config[$"{JwtOptions.SectionName}:Key"] = jwt.Key;
    Console.WriteLine("warn: Jwt:Key not set - using a temporary development key.");
}
if (Encoding.UTF8.GetByteCount(jwt.Key) < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes for HMAC-SHA256.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep claim names exactly as written in the token ("sub", "role")
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            RoleClaimType = "role",
            NameClaimType = "unique_name",
        };
    });

builder.Services.AddAuthorization(o =>
{
    // Secure by default: any endpoint WITHOUT an [Authorize]/[AllowAnonymous] attribute
    // still requires a logged-in user. Forgetting an attribute can't open a hole.
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

builder.Services.AddHealthChecks();

// ---------- Swagger / OpenAPI ----------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ShiftOps API",
        Version = "v1",
        Description = "Restaurant operations: inventory, waste, supply ordering, shift reports and KPIs. " +
                      "Use POST /api/auth/login, then click Authorize and paste the token.",
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the token from /api/auth/login (without the 'Bearer ' prefix).",
    });
    c.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = [],
    });
    var xml = Path.Combine(AppContext.BaseDirectory, "ShiftOps.Api.xml");
    if (File.Exists(xml)) c.IncludeXmlComments(xml);
});

var app = builder.Build();

// ---------- HTTP pipeline (order matters, like Express middleware) ----------
app.UseExceptionHandler();   // must be first so it catches errors from everything after it
app.UseStatusCodePages();    // empty 401/403/404 responses get a ProblemDetails body too

// Single-service deployment (Render): the Docker image puts the built React app in wwwroot,
// so this one server hosts both the UI and the API on the same origin (no CORS needed).
// Locally wwwroot doesn't exist and Vite serves the UI instead.
var hasSpa = app.Environment.WebRootFileProvider.GetFileInfo("index.html").Exists;
if (hasSpa)
{
    app.UseDefaultFiles();   // "/" -> "/index.html"
    app.UseStaticFiles();    // runs before authentication, so the UI's JS/CSS are public (the data is not)
}

if (config.GetValue("Swagger:Enabled", true))
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.DocumentTitle = "ShiftOps API");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
if (hasSpa)
{
    // React Router owns paths like /orders or /shift-reports: refreshing them must return index.html.
    app.MapFallbackToFile("index.html").AllowAnonymous();
    // ...but a mistyped API URL should be a real 404, not the HTML page.
    app.Map("/api/{**rest}", () => Results.NotFound()).AllowAnonymous().ExcludeFromDescription();
}
else
{
    app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();
}

// `dotnet run -- --reseed` wipes the database, re-creates it and loads fresh demo data, then exits.
if (args.Contains("--reseed"))
{
    await DbInitializer.InitializeAsync(app.Services, reset: true);
    Console.WriteLine("Database reset and seeded with demo data.");
    return;
}

await DbInitializer.InitializeAsync(app.Services);
app.Run();

/// <summary>Exposed so integration tests can boot the app with WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
