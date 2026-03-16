using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.API.Controllers;

/// <summary>
/// Exposes API usage logs and monthly billing summaries.
/// Requires X-Api-Key for protected endpoints.
/// </summary>
[ApiController]
[Route("api/usage")]
[Produces("application/json")]
public sealed class UsageController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IUsageTrackingService _tracker;
    private readonly IBillingJobService _billing;

    public UsageController(AppDbContext db, IUsageTrackingService tracker, IBillingJobService billing)
    {
        _db      = db;
        _tracker = tracker;
        _billing = billing;
    }

    // GET /api/usage/logs/{customerId}?page=1&pageSize=20
    [HttpGet("logs/{customerId:guid}")]
    public async Task<IActionResult> GetLogs(Guid customerId, int page = 1, int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100) return BadRequest();

        var customerExists = await _db.Customers.AnyAsync(c => c.Id == customerId);
        if (!customerExists) return NotFound(new { error = "Customer not found" });

        var logs = await _tracker.GetLogsAsync(customerId, page, pageSize);
        return Ok(new { page, pageSize, count = logs.Count, data = logs });
    }

    // GET /api/usage/summaries/{customerId}
    [HttpGet("summaries/{customerId:guid}")]
    public async Task<IActionResult> GetSummaries(Guid customerId)
    {
        var customerExists = await _db.Customers.AnyAsync(c => c.Id == customerId);
        if (!customerExists) return NotFound(new { error = "Customer not found" });

        var summaries = await _billing.GetSummariesAsync(customerId);
        return Ok(new { count = summaries.Count, data = summaries });
    }

    // POST /api/usage/billing-job — manually trigger the billing job
    [HttpPost("billing-job")]
    public async Task<IActionResult> TriggerBillingJob([FromBody] BillingJobRequest req)
    {
        if (req.Year < 2020 || req.Month is < 1 or > 12)
            return BadRequest(new { error = "Invalid year or month." });

        await _billing.RunAsync(req.Year, req.Month);
        return Ok(new { message = $"Billing job completed for {req.Year}-{req.Month:D2}" });
    }
}

public sealed record BillingJobRequest(int Year, int Month);
