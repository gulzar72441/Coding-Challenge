using ApiGateway.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiGateway.API.Controllers;

[ApiController]
[Route("api/tiers")]
[Produces("application/json")]
public sealed class TiersController : ControllerBase
{
    private readonly AppDbContext _db;

    public TiersController(AppDbContext db) => _db = db;

    // GET /api/tiers
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var tiers = await _db.Tiers
            .Where(t => t.IsActive)
            .Select(t => new
            {
                t.Id, t.Name, t.MonthlyQuota, t.RequestsPerSecond, t.MonthlyPriceUsd, t.CreatedAt, t.UpdatedAt
            }).ToListAsync();

        return Ok(tiers);
    }

    // GET /api/tiers/{id}
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var t = await _db.Tiers.FindAsync(id);
        if (t is null || !t.IsActive) return NotFound();
        return Ok(new { t.Id, t.Name, t.MonthlyQuota, t.RequestsPerSecond, t.MonthlyPriceUsd, t.CreatedAt, t.UpdatedAt });
    }

    // PUT /api/tiers/{id} — dynamically update tier configuration
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTierRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var tier = await _db.Tiers.FindAsync(id);
        if (tier is null) return NotFound();

        tier.MonthlyQuota      = req.MonthlyQuota;
        tier.RequestsPerSecond = req.RequestsPerSecond;
        tier.MonthlyPriceUsd   = req.MonthlyPriceUsd;
        tier.UpdatedAt         = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(new { message = "Tier updated.", tier.Id, tier.Name, tier.MonthlyQuota, tier.RequestsPerSecond, tier.MonthlyPriceUsd });
    }

    // POST /api/tiers — create a new tier
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTierRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (await _db.Tiers.AnyAsync(t => t.Name == req.Name))
            return Conflict(new { error = "TIER_EXISTS" });

        var tier = new Core.Entities.Tier
        {
            Name              = req.Name,
            MonthlyQuota      = req.MonthlyQuota,
            RequestsPerSecond = req.RequestsPerSecond,
            MonthlyPriceUsd   = req.MonthlyPriceUsd
        };
        _db.Tiers.Add(tier);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = tier.Id }, new { tier.Id, tier.Name });
    }
}

public sealed record UpdateTierRequest(
    [property: System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)] int MonthlyQuota,
    [property: System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)] int RequestsPerSecond,
    [property: System.ComponentModel.DataAnnotations.Range(0, double.MaxValue)] decimal MonthlyPriceUsd
);

public sealed record CreateTierRequest(
    [property: System.ComponentModel.DataAnnotations.Required] string Name,
    [property: System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)] int MonthlyQuota,
    [property: System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)] int RequestsPerSecond,
    [property: System.ComponentModel.DataAnnotations.Range(0, double.MaxValue)] decimal MonthlyPriceUsd
);
