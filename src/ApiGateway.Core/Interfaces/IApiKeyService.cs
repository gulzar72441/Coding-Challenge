using ApiGateway.Core.Entities;

namespace ApiGateway.Core.Interfaces;

/// <summary>
/// Resolves and validates API keys, returning the associated ApiUser (with Customer + Tier).
/// </summary>
public interface IApiKeyService
{
    /// <summary>
    /// Looks up an API user by their raw API key.
    /// Returns null if the key is invalid or the user/customer is inactive.
    /// </summary>
    Task<ApiUser?> ValidateAsync(string rawApiKey, CancellationToken ct = default);

    /// <summary>
    /// Generates a new API key for the specified user and stores a hash of it.
    /// Returns the plain-text key (only shown once).
    /// </summary>
    Task<string> GenerateAndStoreAsync(Guid apiUserId, CancellationToken ct = default);
}
