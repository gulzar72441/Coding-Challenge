using ApiGateway.Core.Entities;

namespace ApiGateway.Core.Interfaces;

/// <summary>
/// Persists API call audit logs and queries usage data.
/// </summary>
public interface IUsageTrackingService
{
    /// <summary>
    /// Writes a single usage log entry asynchronously (fire-and-update pattern).
    /// </summary>
    Task LogAsync(ApiUsageLog log, CancellationToken ct = default);

    /// <summary>
    /// Returns paged usage logs for a given customer.
    /// </summary>
    Task<IReadOnlyList<ApiUsageLog>> GetLogsAsync(Guid customerId, int page, int pageSize, CancellationToken ct = default);
}
