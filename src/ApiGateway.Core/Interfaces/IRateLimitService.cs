using ApiGateway.Core.Entities;

namespace ApiGateway.Core.Interfaces;

/// <summary>
/// Checks per-second rate limits and monthly quotas for an API user.
/// Implementations may use Redis (production) or an in-memory store (testing).
/// </summary>
public interface IRateLimitService
{
    /// <summary>
    /// Checks current limits and, when allowed, atomically increments both the
    /// per-second sliding-window counter and the monthly quota counter.
    /// </summary>
    Task<RateLimitResult> CheckAndIncrementAsync(ApiUser user, CancellationToken ct = default);

    /// <summary>
    /// Returns raw monthly usage count without modifying any counters.
    /// Used by the billing job.
    /// </summary>
    Task<long> GetMonthlyUsageAsync(Guid customerId, int year, int month, CancellationToken ct = default);
}
