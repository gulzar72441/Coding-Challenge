using ApiGateway.Core.Entities;

namespace ApiGateway.Core.Interfaces;

/// <summary>
/// Computes and persists the monthly usage summary for all customers.
/// Called by the Hangfire background job.
/// </summary>
public interface IBillingJobService
{
    /// <summary>
    /// Aggregates ApiUsageLogs for the given month and upserts a MonthlyUsageSummary
    /// per customer.  Idempotent — safe to run multiple times for the same period.
    /// </summary>
    Task RunAsync(int year, int month, CancellationToken ct = default);

    /// <summary>
    /// Returns the pre-computed summaries for a customer.
    /// </summary>
    Task<IReadOnlyList<MonthlyUsageSummary>> GetSummariesAsync(Guid customerId, CancellationToken ct = default);
}
