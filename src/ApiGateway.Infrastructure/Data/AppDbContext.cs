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
        // ── Tier ──────────────────────────────────────────────────────────────
        modelBuilder.Entity<Tier>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => t.Name).IsUnique();
            e.Property(t => t.MonthlyPriceUsd).HasColumnType("decimal(18,2)");
        });

        // ── Customer ──────────────────────────────────────────────────────────
        modelBuilder.Entity<Customer>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Email).IsUnique();
            e.HasOne(c => c.Tier)
             .WithMany(t => t.Customers)
             .HasForeignKey(c => c.TierId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── ApiUser ───────────────────────────────────────────────────────────
        modelBuilder.Entity<ApiUser>(e =>
        {
            e.HasKey(u => u.Id);
            e.HasIndex(u => u.ApiKeyHash).IsUnique();
            e.HasOne(u => u.Customer)
             .WithMany(c => c.ApiUsers)
             .HasForeignKey(u => u.CustomerId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── ApiUsageLog ───────────────────────────────────────────────────────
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

        // ── MonthlyUsageSummary ───────────────────────────────────────────────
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

        // ── Seed Tiers ────────────────────────────────────────────────────────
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
                UpdatedAt         = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            }
        );
    }
}
