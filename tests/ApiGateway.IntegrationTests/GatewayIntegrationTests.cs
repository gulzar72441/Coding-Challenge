using System.Net;
using System.Net.Http.Json;
using ApiGateway.API.Controllers;
using ApiGateway.Infrastructure.Data;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ApiGateway.IntegrationTests;

public class GatewayIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public GatewayIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                // Remove existing AppDbContext setup
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                // Use in-memory DB for stability in tests
                var dbName = $"TestDB_{Guid.NewGuid()}";
                services.AddDbContext<AppDbContext>(opts => opts.UseInMemoryDatabase(dbName));

                // Re-add health checks with correct connection (Not needed since Program.cs adds it and it doesn't need to be recreated)

                // Build service provider
                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Database.EnsureCreated();
            });
        });

        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task WithoutApiKey_Returns401()
    {
        var response = await _client.GetAsync("/api/proxy/weather");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("MISSING_API_KEY");
    }

    [Fact]
    public async Task WithInvalidApiKey_Returns401()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/proxy/weather");
        request.Headers.Add("X-Api-Key", "sk_invalid_12345");
        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CompleteFlow_Registration_RateLimiting_And_Proxy()
    {
        // 1. Fetch Tiers
        var tiersResponse = await _client.GetFromJsonAsync<dynamic[]>("/api/tiers");
        Guid freeTierId = Guid.Parse(tiersResponse![0].GetProperty("id").GetString()!);

        // 2. Register Customer
        var req = new RegisterCustomerRequest { Name = "Integration Ltd", Email = "test@integration.com", TierId = freeTierId };
        var regResponse = await _client.PostAsJsonAsync("/api/customers/register", req);
        regResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var regContent = await regResponse.Content.ReadFromJsonAsync<dynamic>();
        string apiKey = regContent!.GetProperty("apiKey").GetString()!;
        Guid customerId = Guid.Parse(regContent.GetProperty("customerId").GetString()!);

        // 3. Make Proxied Request
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/proxy/weather");
        request.Headers.Add("X-Api-Key", apiKey);
        var proxyResponse = await _client.SendAsync(request);
        var proxyResponseString = await proxyResponse.Content.ReadAsStringAsync();

        proxyResponse.StatusCode.Should().Be(HttpStatusCode.OK, proxyResponseString);
        var proxyData = await proxyResponse.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var returnedCustomerId = proxyData.GetProperty("customerId").GetString();
        returnedCustomerId.Should().Be(customerId.ToString());

        // Check headers
        proxyResponse.Headers.Contains("X-RateLimit-Limit").Should().BeTrue();
        proxyResponse.Headers.Contains("X-Quota-Remaining").Should().BeTrue();

        // 4. Rate Limiting Check (Free tier has 2 RPS)
        // Ensure we hit the hard 429 after 2 quick requests
        var r1 = new HttpRequestMessage(HttpMethod.Get, "/api/proxy/weather"); r1.Headers.Add("X-Api-Key", apiKey);
        var r2 = new HttpRequestMessage(HttpMethod.Get, "/api/proxy/weather"); r2.Headers.Add("X-Api-Key", apiKey);

        // We already made 1, r1 is 2, r2 is 3 -> r2 should fail
        await _client.SendAsync(r1);
        var failResponse = await _client.SendAsync(r2);
        failResponse.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var failData = await failResponse.Content.ReadAsStringAsync();
        failData.Should().Contain("Rate limit");
    }
}
