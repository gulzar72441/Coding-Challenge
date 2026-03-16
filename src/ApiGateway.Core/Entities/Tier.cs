using System.ComponentModel.DataAnnotations;

namespace ApiGateway.Core.Entities;

/// <summary>
/// Defines the limits and pricing for a subscription tier (Free / Pro).
/// Configuration is stored in the database, making tiers fully dynamic.
/// </summary>
public class Tier
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// e.g. "Free" or "Pro"
    /// </summary>
    [Required, MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Maximum requests allowed per month (monthly quota).
    /// </summary>
    public int MonthlyQuota { get; set; }

    /// <summary>
    /// Maximum requests per second (rate limit).
    /// </summary>
    public int RequestsPerSecond { get; set; }

    /// <summary>
    /// Monthly price in USD.
    /// </summary>
    public decimal MonthlyPriceUsd { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ICollection<Customer> Customers { get; set; } = new List<Customer>();
}
