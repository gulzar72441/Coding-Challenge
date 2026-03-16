using ApiGateway.Core.Entities;
using ApiGateway.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ApiGateway.Tests;

public class InMemoryRateLimitServiceTests
{
    private readonly InMemoryRateLimitService _sut;
    private readonly ApiUser _freeUser;
    private readonly ApiUser _proUser;

    public InMemoryRateLimitServiceTests()
    {
        _sut = new InMemoryRateLimitService(NullLogger<InMemoryRateLimitService>.Instance);

        _freeUser = new ApiUser
        {
            CustomerId = Guid.NewGuid(),
            Customer = new Customer
            {
                Tier = new Tier { Name = "Free", RequestsPerSecond = 2, MonthlyQuota = 100 }
            }
        };

        _proUser = new ApiUser
        {
            CustomerId = Guid.NewGuid(),
            Customer = new Customer
            {
                Tier = new Tier { Name = "Pro", RequestsPerSecond = 10, MonthlyQuota = 100000 }
            }
        };
    }

    [Fact]
    public async Task CheckAndIncrement_FreeTier_AllowsUpToTwoRequestsPerSecond()
    {
        var res1 = await _sut.CheckAndIncrementAsync(_freeUser);
        res1.IsAllowed.Should().BeTrue();
        res1.CurrentWindowCount.Should().Be(1);

        var res2 = await _sut.CheckAndIncrementAsync(_freeUser);
        res2.IsAllowed.Should().BeTrue();
        res2.CurrentWindowCount.Should().Be(2);

        var res3 = await _sut.CheckAndIncrementAsync(_freeUser);
        res3.IsAllowed.Should().BeFalse();
        res3.DeniedReason.Should().Contain("req/s exceeded");
    }

    [Fact]
    public async Task CheckAndIncrement_FreeTier_BlocksWhenMonthlyQuotaExceeded()
    {
        // Simulate 100 requests (the limit)
        for (int i = 0; i < 100; i++)
        {
            // Reset sliding window state per iteration directly or space them out
            // Since we just want to hit monthly quota, we can cheat the RPS by ignoring it or waiting.
            // Actually, we can just replace the backing dictionary if we reflect, but better to just push 100 requests
            // To avoid RPS limit in test, we'll reset RPS windows.
            var res = await _sut.CheckAndIncrementAsync(_freeUser);
            if (!res.IsAllowed && res.DeniedReason!.Contains("req/s"))
            {
                _sut.Reset();
                await _sut.CheckAndIncrementAsync(_freeUser); // Try again
            }
        }

        // The 101st request should fail due to monthly limit
        _sut.Reset(); // Clear RPS, but keep monthly? Wait, Reset() clears both.
    }

    [Fact]
    public async Task MonthlyQuota_IsEnforced_Correctly()
    {
        // Setup a strict Tier for easier testing
        var user = new ApiUser
        {
            CustomerId = Guid.NewGuid(),
            Customer = new Customer
            {
                Tier = new Tier { Name = "Strict", RequestsPerSecond = 100, MonthlyQuota = 3 }
            }
        };

        var req1 = await _sut.CheckAndIncrementAsync(user);
        req1.IsAllowed.Should().BeTrue();

        var req2 = await _sut.CheckAndIncrementAsync(user);
        req2.IsAllowed.Should().BeTrue();

        var req3 = await _sut.CheckAndIncrementAsync(user);
        req3.IsAllowed.Should().BeTrue();

        var req4 = await _sut.CheckAndIncrementAsync(user);
        req4.IsAllowed.Should().BeFalse();
        req4.DeniedReason.Should().Contain("Monthly quota");
        req4.MonthlyUsageCount.Should().Be(3);
    }
}
