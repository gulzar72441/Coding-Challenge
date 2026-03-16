using System.ComponentModel.DataAnnotations;

namespace ApiGateway.Core.Entities;

/// <summary>
/// Represents a billing customer (company/organisation) that owns one or more API users.
/// </summary>
public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(320)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Foreign key to the tier assigned to this customer (Free / Pro).
    /// </summary>
    public Guid TierId { get; set; }
    public Tier Tier { get; set; } = null!;

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public ICollection<ApiUser> ApiUsers { get; set; } = new List<ApiUser>();
    public ICollection<MonthlyUsageSummary> UsageSummaries { get; set; } = new List<MonthlyUsageSummary>();
}
