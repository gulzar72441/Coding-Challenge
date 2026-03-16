using System.ComponentModel.DataAnnotations;

namespace ApiGateway.Core.Entities;

/// <summary>
/// Represents an individual API user (developer / service account) belonging to a Customer.
/// </summary>
public class ApiUser
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(320)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Hashed API key (SHA-256) used for authentication.
    /// </summary>
    [Required, MaxLength(64)]
    public string ApiKeyHash { get; set; } = string.Empty;

    /// <summary>
    /// The prefix visible to the end user (e.g. "sk_live_abc12345").
    /// </summary>
    [Required, MaxLength(20)]
    public string ApiKeyPrefix { get; set; } = string.Empty;

    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ICollection<ApiUsageLog> UsageLogs { get; set; } = new List<ApiUsageLog>();
}
