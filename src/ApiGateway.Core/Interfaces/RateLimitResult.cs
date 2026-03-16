namespace ApiGateway.Core.Interfaces;

/// <summary>
/// Result model returned by the rate-limiter.
/// </summary>
public sealed record RateLimitResult(
    bool IsAllowed,
    string? DeniedReason,
    int RetryAfterSeconds,
    long CurrentWindowCount,
    long MonthlyUsageCount,
    long MonthlyQuotaLimit,
    int RequestsPerSecondLimit
);
