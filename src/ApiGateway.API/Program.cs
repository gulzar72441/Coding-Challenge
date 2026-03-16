using ApiGateway.API.Middleware;
using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using ApiGateway.Infrastructure.Services;
using Hangfire;
using Hangfire.SQLite;
using Microsoft.EntityFrameworkCore;
using Serilog;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// ────────────────────────────────────────────────────────────────────────────
// Serilog
// ────────────────────────────────────────────────────────────────────────────
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/gateway-.log", rollingInterval: RollingInterval.Day, shared: true)
    .CreateLogger();

builder.Host.UseSerilog();

// ────────────────────────────────────────────────────────────────────────────
// EF Core — SQLite (swap connection string in appsettings for PostgreSQL/SQL Server)
// ────────────────────────────────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")
                  ?? "Data Source=gateway.db"));

// ────────────────────────────────────────────────────────────────────────────
// Redis — optional; falls back to InMemory when not configured
// ────────────────────────────────────────────────────────────────────────────
var redisConn = builder.Configuration.GetConnectionString("Redis");
var useRedis  = !string.IsNullOrWhiteSpace(redisConn);

if (useRedis)
{
    builder.Services.AddSingleton<IConnectionMultiplexer>(
        ConnectionMultiplexer.Connect(redisConn!));
    builder.Services.AddScoped<IRateLimitService, RedisRateLimitService>();
}
else
{
    builder.Services.AddSingleton<InMemoryRateLimitService>();
    builder.Services.AddSingleton<IRateLimitService>(sp => sp.GetRequiredService<InMemoryRateLimitService>());
}

// ────────────────────────────────────────────────────────────────────────────
// Domain services
// ────────────────────────────────────────────────────────────────────────────
builder.Services.AddScoped<IApiKeyService,       ApiKeyService>();
builder.Services.AddScoped<IUsageTrackingService, UsageTrackingService>();
builder.Services.AddScoped<IBillingJobService,    BillingJobService>();

// ────────────────────────────────────────────────────────────────────────────
// Hangfire — background job scheduler (SQLite store for simplicity)
// ────────────────────────────────────────────────────────────────────────────
if (builder.Environment.EnvironmentName != "Testing")
{
    builder.Services.AddHangfire(config =>
        config.UseSQLiteStorage(
            builder.Configuration.GetConnectionString("HangfireConnection")
            ?? "Data Source=hangfire.db"));

    builder.Services.AddHangfireServer(opt =>
    {
        opt.WorkerCount = 2;
        opt.Queues      = new[] { "billing", "default" };
    });
}

// ────────────────────────────────────────────────────────────────────────────
// ASP.NET Core services
// ────────────────────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "API Monetization Gateway", Version = "v1" });
    c.AddSecurityDefinition("ApiKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "API key passed via X-Api-Key header",
        Name        = "X-Api-Key",
        In          = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type        = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference { Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme, Id = "ApiKey" }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

var app = builder.Build();

// ────────────────────────────────────────────────────────────────────────────
// Database migration + seeding on startup
// ────────────────────────────────────────────────────────────────────────────
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational())
    {
        db.Database.Migrate();
    }
}

// ────────────────────────────────────────────────────────────────────────────
// HTTP pipeline
// ────────────────────────────────────────────────────────────────────────────
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "API Monetization Gateway v1");
    c.RoutePrefix = "swagger";
});

app.MapHealthChecks("/health");

// ── Gateway middleware (auth + rate-limiting) ──────────────────────────────
app.UseMiddleware<GatewayMiddleware>();

app.MapControllers();

// ── Hangfire dashboard + recurring billing job ─────────────────────────────
if (app.Environment.EnvironmentName != "Testing")
{
    app.UseHangfireDashboard("/hangfire");

    // Schedule the billing job to run on the 1st of every month at 02:00 UTC
    RecurringJob.AddOrUpdate<IBillingJobService>(
        "monthly-billing",
        job => job.RunAsync(DateTime.UtcNow.Year, DateTime.UtcNow.Month, CancellationToken.None),
        Cron.Monthly(1, 2));
}

app.Run();

// Needed for integration test WebApplicationFactory
public partial class Program { }
