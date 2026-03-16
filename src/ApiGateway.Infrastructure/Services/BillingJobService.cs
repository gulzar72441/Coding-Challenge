using System.Text.Json;
using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApiGateway.Infrastructure.Services;

/// <summary>
/// Background billing job: aggregates ApiUsageLogs for a given month → upserts MonthlyUsageSummary.
/// Designed to be idempotent — re-running for the same period overwrites previous results.
/// </summary>
public sealed class BillingJobService : IBillingJobService
{
    private readonly AppDbContext _db;
    private readonly ILogger<BillingJobService> _logger;

    public BillingJobService(AppDbContext db, ILogger<BillingJobService> logger)
    {
        _db     = db;
        _logger = logger;
    }

    public async Task RunAsync(int year, int month, CancellationToken ct = default)
    {
        _logger.LogInformation("Billing job started for {Year}-{Month}", year, month);

        var from = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        var to   = from.AddMonths(1);

        // Retrieve all customers with their tiers
        var customers = await _db.Customers
            .Include(c => c.Tier)
            .Where(c => c.IsActive)
            .ToListAsync(ct);

        foreach (var customer in customers)
        {
            // Group log entries by endpoint
            var logs = await _db.ApiUsageLogs
                .Where(l => l.CustomerId == customer.Id
                         && l.Timestamp  >= from
                         && l.Timestamp  <  to)
                .ToListAsync(ct);

            var total = logs.Count;
            var endpointBreakdown = logs
                .GroupBy(l => l.Endpoint)
                .ToDictionary(g => g.Key, g => g.Count());

            var billedAmount = total > 0 ? customer.Tier.MonthlyPriceUsd : 0m;

            // Upsert
            var existing = await _db.MonthlyUsageSummaries
                .FirstOrDefaultAsync(s => s.CustomerId == customer.Id
                                       && s.Year  == year
                                       && s.Month == month, ct);

            if (existing is null)
            {
                _db.MonthlyUsageSummaries.Add(new MonthlyUsageSummary
                {
                    CustomerId            = customer.Id,
                    Year                  = year,
                    Month                 = month,
                    TotalRequests         = total,
                    BilledAmountUsd       = billedAmount,
                    EndpointBreakdownJson = JsonSerializer.Serialize(endpointBreakdown),
                    ComputedAt            = DateTime.UtcNow
                });
            }
            else
            {
                existing.TotalRequests         = total;
                existing.BilledAmountUsd       = billedAmount;
                existing.EndpointBreakdownJson  = JsonSerializer.Serialize(endpointBreakdown);
                existing.ComputedAt            = DateTime.UtcNow;
            }

            _logger.LogInformation("  Customer {Id}: {Total} requests, ${Amount}",
                customer.Id, total, billedAmount);
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Billing job completed for {Year}-{Month}", year, month);
    }

    public async Task<IReadOnlyList<MonthlyUsageSummary>> GetSummariesAsync(Guid customerId, CancellationToken ct = default)
    {
        return await _db.MonthlyUsageSummaries
            .Where(s => s.CustomerId == customerId)
            .OrderByDescending(s => s.Year)
            .ThenByDescending(s => s.Month)
            .ToListAsync(ct);
    }
}
