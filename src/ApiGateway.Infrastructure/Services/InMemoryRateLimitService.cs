using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace ApiGateway.Infrastructure.Services;

/// <summary>
/// Pure in-memory rate limiter for testing and local development (no Redis required).
/// Uses ConcurrentDictionary to simulate per-second sliding windows and monthly counters.
/// </summary>
public sealed class InMemoryRateLimitService : IRateLimitService
{
    private readonly ILogger<InMemoryRateLimitService> _logger;

    // Key = "customerId" → list of UTC timestamps of recent requests
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, System.Collections.Concurrent.ConcurrentQueue<DateTime>> _rpsWindows = new();
    // Key = "customerId:year:month" → count
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> _monthlyCounters = new();

    public InMemoryRateLimitService(ILogger<InMemoryRateLimitService> logger)
    {
        _logger = logger;
    }

    public Task<RateLimitResult> CheckAndIncrementAsync(ApiUser user, CancellationToken ct = default)
    {
        var tier = user.Customer.Tier;
        var now  = DateTime.UtcNow;
        var customerId = user.CustomerId.ToString();

        // ── Monthly quota check ───────────────────────────────────────────────
        var monthlyKey = $"{customerId}:{now.Year}:{now.Month}";
        var monthlyCount = _monthlyCounters.GetOrAdd(monthlyKey, 0L);

        if (monthlyCount >= tier.MonthlyQuota)
        {
            _logger.LogWarning("[InMemory] Monthly quota exceeded. Customer={C} Count={N}", customerId, monthlyCount);
            return Task.FromResult(new RateLimitResult(
                false,
                $"Monthly quota of {tier.MonthlyQuota} requests exceeded.",
                SecondsUntilNextMonth(now),
                0, monthlyCount, tier.MonthlyQuota, tier.RequestsPerSecond));
        }

        // ── Per-second sliding window ─────────────────────────────────────────
        var queue = _rpsWindows.GetOrAdd(customerId, _ => new System.Collections.Concurrent.ConcurrentQueue<DateTime>());

        // Purge entries older than 1 second
        var cutoff = now.AddSeconds(-1);
        while (queue.TryPeek(out var oldest) && oldest < cutoff)
            queue.TryDequeue(out _);

        long windowCount = queue.Count;

        if (windowCount >= tier.RequestsPerSecond)
        {
            _logger.LogWarning("[InMemory] RPS limit exceeded. Customer={C} Count={N}", customerId, windowCount);
            return Task.FromResult(new RateLimitResult(
                false,
                $"Rate limit of {tier.RequestsPerSecond} req/s exceeded.",
                1, windowCount, monthlyCount, tier.MonthlyQuota, tier.RequestsPerSecond));
        }

        // ── Allowed — record the request ──────────────────────────────────────
        queue.Enqueue(now);
        var newMonthly = _monthlyCounters.AddOrUpdate(monthlyKey, 1L, (_, v) => v + 1);

        return Task.FromResult(new RateLimitResult(
            true, null, 0, windowCount + 1, newMonthly, tier.MonthlyQuota, tier.RequestsPerSecond));
    }

    public Task<long> GetMonthlyUsageAsync(Guid customerId, int year, int month, CancellationToken ct = default)
    {
        var key = $"{customerId}:{year}:{month}";
        _monthlyCounters.TryGetValue(key, out var count);
        return Task.FromResult(count);
    }

    private static int SecondsUntilNextMonth(DateTime utcNow)
    {
        var nextMonth = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        return (int)(nextMonth - utcNow).TotalSeconds;
    }

    /// <summary>Resets all counters (useful between tests).</summary>
    public void Reset()
    {
        _rpsWindows.Clear();
        _monthlyCounters.Clear();
    }
}
