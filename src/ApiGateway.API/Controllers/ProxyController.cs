using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ApiGateway.API.Controllers;

/// <summary>
/// Simulates downstream API endpoints that are protected by the gateway.
/// These routes require a valid X-Api-Key header enforced by GatewayMiddleware.
/// </summary>
[ApiController]
[Route("api/proxy")]
[Produces("application/json")]
public sealed class ProxyController : ControllerBase
{
    // GET /api/proxy/weather
    [HttpGet("weather")]
    public IActionResult GetWeather()
    {
        var user = HttpContext.Items["ApiUser"] as ApiUser;
        return Ok(new
        {
            endpoint    = "/api/proxy/weather",
            customerId  = user?.CustomerId,
            data        = new { temperature = 22, condition = "Sunny", city = "Lahore", unit = "Celsius" },
            generatedAt = DateTime.UtcNow
        });
    }

    // GET /api/proxy/exchange-rates
    [HttpGet("exchange-rates")]
    public IActionResult GetExchangeRates()
    {
        var user = HttpContext.Items["ApiUser"] as ApiUser;
        return Ok(new
        {
            endpoint   = "/api/proxy/exchange-rates",
            customerId = user?.CustomerId,
            rates      = new { USD = 1.0, EUR = 0.92, GBP = 0.79, PKR = 278.5 },
            basedOn    = "USD",
            updatedAt  = DateTime.UtcNow
        });
    }

    // GET /api/proxy/news
    [HttpGet("news")]
    public IActionResult GetNews()
    {
        var user = HttpContext.Items["ApiUser"] as ApiUser;
        return Ok(new
        {
            endpoint   = "/api/proxy/news",
            customerId = user?.CustomerId,
            articles   = new[]
            {
                new { title = "ASP.NET 9 Released", source = "Microsoft Blog", publishedAt = DateTime.UtcNow.AddHours(-2) },
                new { title = "AI Surpasses Human Coders", source = "TechCrunch",  publishedAt = DateTime.UtcNow.AddHours(-4) },
            }
        });
    }

    // POST /api/proxy/translate
    [HttpPost("translate")]
    public IActionResult Translate([FromBody] TranslateRequest req)
    {
        var user = HttpContext.Items["ApiUser"] as ApiUser;
        return Ok(new
        {
            endpoint      = "/api/proxy/translate",
            customerId    = user?.CustomerId,
            originalText  = req.Text,
            targetLanguage = req.TargetLanguage,
            translatedText = $"[Translated to {req.TargetLanguage}]: {req.Text}"
        });
    }
}

public sealed record TranslateRequest(string Text, string TargetLanguage);
