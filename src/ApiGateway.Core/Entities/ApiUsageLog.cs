using System.ComponentModel.DataAnnotations;

namespace ApiGateway.Core.Entities;

/// <summary>
/// Immutable log entry created for every successful proxied API call.
/// </summary>
public class ApiUsageLog
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public Guid ApiUserId { get; set; }
    public ApiUser ApiUser { get; set; } = null!;

    /// <summary>
    /// The downstream endpoint that was called (e.g. "/api/weather/forecast").
    /// </summary>
    [Required, MaxLength(500)]
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>
    /// HTTP method (GET, POST, etc.)
    /// </summary>
    [Required, MaxLength(10)]
    public string HttpMethod { get; set; } = string.Empty;

    /// <summary>
    /// HTTP status code returned to the caller.
    /// </summary>
    public int StatusCode { get; set; }

    /// <summary>
    /// UTC timestamp of the request.
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Response time in milliseconds.
    /// </summary>
    public long ResponseTimeMs { get; set; }

    /// <summary>
    /// Caller's IP address for audit purposes.
    /// </summary>
    [MaxLength(45)]
    public string? IpAddress { get; set; }
}
