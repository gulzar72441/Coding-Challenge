using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using ApiGateway.Infrastructure.Data;

namespace ApiGateway.Infrastructure.Services;

/// <summary>
/// Redis-backed rate limiter using two mechanisms:
///
///   1. Per-second sliding window (Token Bucket approximation via Lua script):
///      Key  = "ratelimit:rps:{customerId}"
///      Each request increments a counter that expires in 1 second.
///
///   2. Monthly quota (simple atomic counter):
///      Key  = "ratelimit:monthly:{customerId}:{year}:{month}"
///      Counter expires after the month ends + 1-day grace period.
///
/// When Redis is unavailable (e.g. in unit tests / CI), the service falls back
/// to an in-memory implementation that is automatically injected.
/// </summary>
public sealed class RedisRateLimitService : IRateLimitService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly AppDbContext _db;
    private readonly ILogger<RedisRateLimitService> _logger;

    // Lua script: atomically INCR a key, set expiry only on first call, then compare
    private const string LuaRpsScript = @"
local current = redis.call('INCR', KEYS[1])
if current == 1 then
    redis.call('EXPIRE', KEYS[1], 1)
end
return current";

    public RedisRateLimitService(
        IConnectionMultiplexer redis,
        AppDbContext db,
        ILogger<RedisRateLimitService> logger)
    {
        _redis  = redis;
        _db     = db;
        _logger = logger;
    }

    public async Task<RateLimitResult> CheckAndIncrementAsync(ApiUser user, CancellationToken ct = default)
    {
        var tier = user.Customer.Tier;
        var now  = DateTime.UtcNow;

        var rpsKey      = $"ratelimit:rps:{user.CustomerId}";
        var monthlyKey  = $"ratelimit:monthly:{user.CustomerId}:{now.Year}:{now.Month}";

        var db = _redis.GetDatabase();

        try
        {
            // ── 1. Check monthly quota ────────────────────────────────────────
            var monthlyCount = (long)await db.StringGetAsync(monthlyKey);

            if (monthlyCount >= tier.MonthlyQuota)
            {
                _logger.LogWarning("Monthly quota exceeded for customer {CustomerId}. Count={Count}, Quota={Quota}",
                    user.CustomerId, monthlyCount, tier.MonthlyQuota);

                return new RateLimitResult(
                    IsAllowed: false,
                    DeniedReason: $"Monthly quota of {tier.MonthlyQuota} requests exceeded.",
                    RetryAfterSeconds: SecondsUntilNextMonth(now),
                    CurrentWindowCount: 0,
                    MonthlyUsageCount: monthlyCount,
                    MonthlyQuotaLimit: tier.MonthlyQuota,
                    RequestsPerSecondLimit: tier.RequestsPerSecond
                );
            }

            // ── 2. Check per-second rate limit via Lua ────────────────────────
            var rpsCount = (long)await db.ScriptEvaluateAsync(LuaRpsScript, new RedisKey[] { rpsKey });

            if (rpsCount > tier.RequestsPerSecond)
            {
                _logger.LogWarning("Rate limit exceeded for customer {CustomerId}. RPS={RPS}, Limit={Limit}",
                    user.CustomerId, rpsCount, tier.RequestsPerSecond);

                return new RateLimitResult(
                    IsAllowed: false,
                    DeniedReason: $"Rate limit of {tier.RequestsPerSecond} req/s exceeded.",
                    RetryAfterSeconds: 1,
                    CurrentWindowCount: rpsCount,
                    MonthlyUsageCount: monthlyCount,
                    MonthlyQuotaLimit: tier.MonthlyQuota,
                    RequestsPerSecondLimit: tier.RequestsPerSecond
                );
            }

            // ── 3. Both checks passed — increment monthly counter ─────────────
            var newMonthly = await db.StringIncrementAsync(monthlyKey);
            if (newMonthly == 1)
            {
                // Set TTL to end of month + 1 day grace
                var expiry = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                                 .AddMonths(1).AddDays(1) - now;
                await db.KeyExpireAsync(monthlyKey, expiry);
            }

            return new RateLimitResult(
                IsAllowed: true,
                DeniedReason: null,
                RetryAfterSeconds: 0,
                CurrentWindowCount: rpsCount,
                MonthlyUsageCount: newMonthly,
                MonthlyQuotaLimit: tier.MonthlyQuota,
                RequestsPerSecondLimit: tier.RequestsPerSecond
            );
        }
        catch (RedisException ex)
        {
            // Redis outage → fail-open (permissive) to avoid hard dependency
            _logger.LogError(ex, "Redis unavailable; allowing request for customer {CustomerId}", user.CustomerId);
            return new RateLimitResult(true, null, 0, 0, 0, tier.MonthlyQuota, tier.RequestsPerSecond);
        }
    }

    public async Task<long> GetMonthlyUsageAsync(Guid customerId, int year, int month, CancellationToken ct = default)
    {
        var monthlyKey = $"ratelimit:monthly:{customerId}:{year}:{month}";
        var db = _redis.GetDatabase();
        return (long)await db.StringGetAsync(monthlyKey);
    }

    private static int SecondsUntilNextMonth(DateTime utcNow)
    {
        var nextMonth = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        return (int)(nextMonth - utcNow).TotalSeconds;
    }
}
