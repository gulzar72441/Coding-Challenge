using System.Security.Cryptography;
using System.Text;
using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApiGateway.Infrastructure.Services;

/// <summary>
/// Manages API key generation (random 32-byte key → base64 + prefix) and validation.
/// Only a SHA-256 hash is persisted; the raw key is shown once, then discarded.
/// </summary>
public sealed class ApiKeyService : IApiKeyService
{
    private readonly AppDbContext _db;
    private readonly ILogger<ApiKeyService> _logger;

    public ApiKeyService(AppDbContext db, ILogger<ApiKeyService> logger)
    {
        _db     = db;
        _logger = logger;
    }

    public async Task<ApiUser?> ValidateAsync(string rawApiKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawApiKey))
            return null;

        var hash = ComputeHash(rawApiKey);

        var user = await _db.ApiUsers
            .Include(u => u.Customer)
                .ThenInclude(c => c.Tier)
            .FirstOrDefaultAsync(u => u.ApiKeyHash == hash && u.IsActive && u.Customer.IsActive, ct);

        return user;
    }

    public async Task<string> GenerateAndStoreAsync(Guid apiUserId, CancellationToken ct = default)
    {
        var user = await _db.ApiUsers.FindAsync(new object[] { apiUserId }, ct)
                   ?? throw new KeyNotFoundException($"ApiUser {apiUserId} not found.");

        // Generate cryptographically random key: "sk_" + prefix (8 chars) + "_" + 43-char base64 body
        var rawBytes = RandomNumberGenerator.GetBytes(32);
        var body     = Convert.ToBase64String(rawBytes).Replace("+", "a").Replace("/", "b").Replace("=", "");
        var prefix   = body[..8];
        var rawKey   = $"sk_{prefix}_{body}";

        user.ApiKeyHash   = ComputeHash(rawKey);
        user.ApiKeyPrefix = $"sk_{prefix}";

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("New API key issued for user {UserId}", apiUserId);

        return rawKey; // returned ONCE to the caller
    }

    private static string ComputeHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
