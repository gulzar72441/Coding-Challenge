using System.Diagnostics;
using ApiGateway.Core.Entities;
using ApiGateway.Core.Interfaces;

namespace ApiGateway.API.Middleware;

/// <summary>
/// Pipeline middleware that:
///   1. Extracts the API key from the "X-Api-Key" request header.
///   2. Validates it via IApiKeyService.
///   3. Checks rate / quota limits via IRateLimitService.
///   4. On success, stores the resolved ApiUser in HttpContext.Items and logs usage.
///   5. On failure, returns 401 or 429 with descriptive JSON bodies and Retry-After header.
/// </summary>
public sealed class GatewayMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GatewayMiddleware> _logger;

    // Paths that bypass authentication (health / swagger / auth endpoints)
    private static readonly HashSet<string> _publicPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/health",
        "/swagger",
        "/swagger/index.html",
        "/api/auth/token",
        "/api/tiers",
        "/api/customers",
        "/api/customers/register"
    };

    public GatewayMiddleware(RequestDelegate next, ILogger<GatewayMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IApiKeyService apiKeyService,
        IRateLimitService rateLimitService,
        IUsageTrackingService usageTracker)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        // Skip middleware for public routes
        if (IsPublicPath(path))
        {
            await _next(context);
            return;
        }

        // -- 1. Extract API key -------------------------------------------------
        if (!context.Request.Headers.TryGetValue("X-Api-Key", out var apiKeyValues)
            || string.IsNullOrWhiteSpace(apiKeyValues))
        {
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized,
                "MISSING_API_KEY", "The X-Api-Key header is required.");
            return;
        }

        var rawKey = apiKeyValues.ToString();

        // -- 2. Validate key ----------------------------------------------------
        var user = await apiKeyService.ValidateAsync(rawKey);
        if (user is null)
        {
            _logger.LogWarning("Invalid or inactive API key attempt from {IP}", context.Connection.RemoteIpAddress);
            await WriteErrorAsync(context, StatusCodes.Status401Unauthorized,
                "INVALID_API_KEY", "The API key is invalid or inactive.");
            return;
        }

        // -- 3. Rate / quota check ----------------------------------------------
        var sw = Stopwatch.StartNew();
        var limitResult = await rateLimitService.CheckAndIncrementAsync(user);

        if (!limitResult.IsAllowed)
        {
            context.Response.Headers["Retry-After"] = limitResult.RetryAfterSeconds.ToString();
            context.Response.Headers["X-RateLimit-Limit"]     = limitResult.RequestsPerSecondLimit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = "0";
            context.Response.Headers["X-Quota-Limit"]         = limitResult.MonthlyQuotaLimit.ToString();
            context.Response.Headers["X-Quota-Remaining"]     = "0";

            await WriteErrorAsync(context, StatusCodes.Status429TooManyRequests,
                "RATE_LIMIT_EXCEEDED", limitResult.DeniedReason ?? "Too many requests.");
            return;
        }

        // -- 4. Expose user to downstream controllers ---------------------------
        context.Items["ApiUser"] = user;

        // Add informational headers
        context.Response.Headers["X-RateLimit-Limit"]     = limitResult.RequestsPerSecondLimit.ToString();
        context.Response.Headers["X-RateLimit-Remaining"] = Math.Max(0, limitResult.RequestsPerSecondLimit - limitResult.CurrentWindowCount).ToString();
        context.Response.Headers["X-Quota-Limit"]         = limitResult.MonthlyQuotaLimit.ToString();
        context.Response.Headers["X-Quota-Remaining"]     = Math.Max(0, limitResult.MonthlyQuotaLimit - limitResult.MonthlyUsageCount).ToString();

        // -- 5. Call next middleware/controller ---------------------------------
        await _next(context);

        sw.Stop();

        // -- 6. Log successful usage asynchronously -----------------------------
        var log = new ApiUsageLog
        {
            CustomerId     = user.CustomerId,
            ApiUserId      = user.Id,
            Endpoint       = path,
            HttpMethod     = context.Request.Method,
            StatusCode     = context.Response.StatusCode,
            Timestamp      = DateTime.UtcNow,
            ResponseTimeMs = sw.ElapsedMilliseconds,
            IpAddress      = context.Connection.RemoteIpAddress?.ToString()
        };

        // Resolve singleton scope factory before request finishes
        var scopeFactory = context.RequestServices.GetRequiredService<IServiceScopeFactory>();

        _ = Task.Run(async () =>
        {
            try 
            {
                using var scope = scopeFactory.CreateScope();
                var scopedTracker = scope.ServiceProvider.GetRequiredService<IUsageTrackingService>();
                await scopedTracker.LogAsync(log); 
            }
            catch (Exception ex) 
            { 
                _logger.LogError(ex, "Failed to persist usage log for request {Id}", log.Id); 
            }
        });
    }

    private static bool IsPublicPath(string path)
    {
        foreach (var pub in _publicPaths)
            if (path.StartsWith(pub, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static async Task WriteErrorAsync(HttpContext ctx, int statusCode, string code, string message)
    {
        ctx.Response.StatusCode  = statusCode;
        ctx.Response.ContentType = "application/json";
        var body = System.Text.Json.JsonSerializer.Serialize(new
        {
            error   = code,
            message,
            timestamp = DateTime.UtcNow
        });
        await ctx.Response.WriteAsync(body);
    }
}
