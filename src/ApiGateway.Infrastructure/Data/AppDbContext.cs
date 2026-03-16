using ApiGateway.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Tier> Tiers { get; set; } = null!;
    public DbSet<Customer> Customers { get; set; } = null!;
    public DbSet<ApiUser> ApiUsers { get; set; } = null!;
    public DbSet<ApiUsageLog> ApiUsageLogs { get; set; } = null!;
    public DbSet<MonthlyUsageSummary> MonthlyUsageSummaries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // -- Tier --------------------------------------------------------------
        modelBuilder.Entity<Tier>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => t.Name).IsUnique();
            e.Property(t => t.MonthlyPriceUsd).HasColumnType("decimal(18,2)");
        });

        // -- Customer ----------------------------------------------------------
        modelBuilder.Entity<Customer>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Email).IsUnique();
            e.HasOne(c => c.Tier)
             .WithMany(t => t.Customers)
             .HasForeignKey(c => c.TierId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // -- ApiUser -----------------------------------------------------------
        modelBuilder.Entity<ApiUser>(e =>
        {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.ApiKeyHash).IsUnique();
            e.HasOne(u => u.Customer)
             .WithMany(c => c.ApiUsers)
             .HasForeignKey(u => u.CustomerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // -- ApiUsageLog -------------------------------------------------------
        modelBuilder.Entity<ApiUsageLog>(e =>
        {
            e.HasKey(l => l.Id);
            // Composite index for billing job queries
            e.HasIndex(l => new { l.CustomerId, l.Timestamp });
            e.HasOne(l => l.Customer)
             .WithMany()
             .HasForeignKey(l => l.CustomerId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(l => l.ApiUser)
             .WithMany(u => u.UsageLogs)
             .HasForeignKey(l => l.ApiUserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // -- MonthlyUsageSummary -----------------------------------------------
        modelBuilder.Entity<MonthlyUsageSummary>(e =>
        {
            e.HasKey(s => s.Id);
            // Unique per customer + period
            e.HasIndex(s => new { s.CustomerId, s.Year, s.Month }).IsUnique();
            e.Property(s => s.BilledAmountUsd).HasColumnType("decimal(18,2)");
            e.HasOne(s => s.Customer)
             .WithMany(c => c.UsageSummaries)
             .HasForeignKey(s => s.CustomerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // -- Seed Tiers --------------------------------------------------------
        var freeTierId = new Guid("00000000-0000-0000-0000-000000000001");
        var proTierId  = new Guid("00000000-0000-0000-0000-000000000002");

        modelBuilder.Entity<Tier>().HasData(
            new Tier
            {
                Id                = freeTierId,
                Name              = "Free",
                MonthlyQuota      = 100,
                RequestsPerSecond = 2,
                MonthlyPriceUsd   = 0m,
                IsActive          = true,
                CreatedAt         = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt         = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Tier
            {
                Id                = proTierId,
                Name              = "Pro",
                MonthlyQuota      = 100_000,
                RequestsPerSecond = 10,
                MonthlyPriceUsd   = 50m,
                IsActive          = true,
                CreatedAt         = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            }
        );

        // -- Seed Mock Data (Customer, ApiUser, Usage Logs, Summaries) --------
        var customerId = new Guid("4b5c719e-4b68-450a-9d33-4ab6de061f00");
        var apiUserId  = new Guid("cb7b7496-cfbf-41f2-aba4-6be44d0ab02a");

        modelBuilder.Entity<Customer>().HasData(
            new Customer
            {
                Id        = customerId,
                Name      = "Acme Corp (Mock)",
                Email     = "admin@acme.example.com",
                TierId    = proTierId,
                IsActive  = true,
                CreatedAt = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );

        modelBuilder.Entity<ApiUser>().HasData(
            new ApiUser
            {
                Id           = apiUserId,
                Name         = "Acme Primary Key",
                Email        = "developer@acme.example.com",
                // SHA256 of "sk_test_123"
                ApiKeyHash   = "7ba88f380e2bd2b3a94f74a0f3cdb2b502fdf251f829ad44cd009de9f632ed96",
                ApiKeyPrefix = "sk_test_",
                CustomerId   = customerId,
                IsActive     = true,
                CreatedAt    = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );

        modelBuilder.Entity<ApiUsageLog>().HasData(
            new ApiUsageLog
            {
                Id             = new Guid("11111111-1111-1111-1111-111111111111"),
                CustomerId     = customerId,
                ApiUserId      = apiUserId,
                Endpoint       = "/api/proxy/weather",
                HttpMethod     = "GET",
                StatusCode     = 200,
                Timestamp      = new DateTime(2024, 2, 1, 12, 0, 0, DateTimeKind.Utc),
                ResponseTimeMs = 45,
                IpAddress      = "127.0.0.1"
            },
            new ApiUsageLog
            {
                Id             = new Guid("22222222-2222-2222-2222-222222222222"),
                CustomerId     = customerId,
                ApiUserId      = apiUserId,
                Endpoint       = "/api/proxy/news",
                HttpMethod     = "GET",
                StatusCode     = 200,
                Timestamp      = new DateTime(2024, 2, 2, 15, 30, 0, DateTimeKind.Utc),
                ResponseTimeMs = 120,
                IpAddress      = "127.0.0.2"
            }
        );

        modelBuilder.Entity<MonthlyUsageSummary>().HasData(
            new MonthlyUsageSummary
            {
                Id                    = new Guid("33333333-3333-3333-3333-333333333333"),
                CustomerId            = customerId,
                Year                  = 2024,
                Month                 = 2,
                TotalRequests         = 2,
                BilledAmountUsd       = 50.00m, // Pro tier price
                EndpointBreakdownJson = "{\"\\/api\\/proxy\\/weather\": 1, \"\\/api\\/proxy\\/news\": 1}",
                ComputedAt            = new DateTime(2024, 3, 1, 2, 0, 0, DateTimeKind.Utc)
            }
        );
    }
}
