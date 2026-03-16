using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApiGateway.Infrastructure.Services;

public sealed class UsageTrackingService : IUsageTrackingService
{
    private readonly AppDbContext _db;
    private readonly ILogger<UsageTrackingService> _logger;

    public UsageTrackingService(AppDbContext db, ILogger<UsageTrackingService> logger)
    {
        _db     = db;
        _logger = logger;
    }

    public async Task LogAsync(ApiUsageLog log, CancellationToken ct = default)
    {
        _db.ApiUsageLogs.Add(log);
        await _db.SaveChangesAsync(ct);
        _logger.LogDebug("Logged request {Id} for customer {CustomerId} at {Ts}",
            log.Id, log.CustomerId, log.Timestamp);
    }

    public async Task<IReadOnlyList<ApiUsageLog>> GetLogsAsync(
        Guid customerId, int page, int pageSize, CancellationToken ct = default)
    {
        return await _db.ApiUsageLogs
            .Where(l => l.CustomerId == customerId)
            .OrderByDescending(l => l.Timestamp)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
    }
}
