using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using ApiGateway.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.API.Controllers;

[ApiController]
[Route("api/customers")]
[Produces("application/json")]
public sealed class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IApiKeyService _apiKeyService;
    private readonly ILogger<CustomersController> _logger;

    public CustomersController(AppDbContext db, IApiKeyService apiKeyService, ILogger<CustomersController> logger)
    {
        _db           = db;
        _apiKeyService = apiKeyService;
        _logger        = logger;
    }

    // GET /api/customers
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var customers = await _db.Customers
            .Include(c => c.Tier)
            .Select(c => new
            {
                c.Id, c.Name, c.Email, c.IsActive, c.CreatedAt,
                Tier = new { c.Tier.Name, c.Tier.MonthlyQuota, c.Tier.RequestsPerSecond, c.Tier.MonthlyPriceUsd }
            }).ToListAsync();

        return Ok(customers);
    }

    // GET /api/customers/{id}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var c = await _db.Customers.Include(x => x.Tier).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        return Ok(new { c.Id, c.Name, c.Email, c.IsActive, c.CreatedAt, Tier = new { c.Tier.Name, c.Tier.MonthlyQuota, c.Tier.RequestsPerSecond, c.Tier.MonthlyPriceUsd } });
    }

    // POST /api/customers/register
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterCustomerRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var tier = await _db.Tiers.FindAsync(req.TierId);
        if (tier is null)
            return BadRequest(new { error = "INVALID_TIER", message = "Tier not found." });

        if (await _db.Customers.AnyAsync(c => c.Email == req.Email))
            return Conflict(new { error = "EMAIL_EXISTS", message = "A customer with this email already exists." });

        // Create customer
        var customer = new Customer
        {
            Name   = req.Name,
            Email  = req.Email,
            TierId = req.TierId
        };
        _db.Customers.Add(customer);

        // Create first API user
        var user = new ApiUser
        {
            Name       = req.Name,
            Email      = req.Email,
            CustomerId = customer.Id
        };
        _db.ApiUsers.Add(user);
        await _db.SaveChangesAsync();

        // Generate and persist first API key
        var rawKey = await _apiKeyService.GenerateAndStoreAsync(user.Id);

        _logger.LogInformation("New customer {Id} registered on tier {Tier}", customer.Id, tier.Name);

        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, new
        {
            customerId = customer.Id,
            apiUserId  = user.Id,
            apiKey     = rawKey,   // shown ONCE
            message    = "Store your API key securely; it will not be shown again."
        });
    }

    // PUT /api/customers/{id}/tier
    [HttpPut("{id:guid}/tier")]
    public async Task<IActionResult> ChangeTier(Guid id, [FromBody] ChangeTierRequest req)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null) return NotFound();

        var tier = await _db.Tiers.FindAsync(req.TierId);
        if (tier is null)
            return BadRequest(new { error = "INVALID_TIER" });

        customer.TierId = req.TierId;
        await _db.SaveChangesAsync();
        return Ok(new { message = $"Customer tier updated to {tier.Name}" });
    }
}

public class RegisterCustomerRequest
{
    [System.ComponentModel.DataAnnotations.Required] public string Name { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required] public string Email { get; set; } = string.Empty;
    [System.ComponentModel.DataAnnotations.Required] public Guid TierId { get; set; }
}

public class ChangeTierRequest
{
    [System.ComponentModel.DataAnnotations.Required] public Guid TierId { get; set; }
}
