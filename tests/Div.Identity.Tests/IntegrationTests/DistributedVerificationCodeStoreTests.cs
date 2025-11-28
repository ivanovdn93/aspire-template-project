using Div.Identity.Application.Models.Cache;
using Div.Identity.Application.Models.Requests;
using Div.Identity.Application.Services.Verification;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Div.Identity.Tests.IntegrationTests;

public class DistributedVerificationCodeStoreTests
{
    private readonly IDistributedCache _cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly DistributedVerificationCodeStore _store;

    public DistributedVerificationCodeStoreTests()
    {
        _store = new DistributedVerificationCodeStore(_cache);
    }

    [Fact]
    public async Task SetAsync_ShouldPersistAndReturnRegistrationData()
    {
        var registration = new PendingRegistration
        {
            Request = new RegisterVerificationModelRequest("user@example.com"),
            VerificationCode = "123456",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            AttemptCount = 0
        };

        await _store.SetAsync("verification:user", registration, TimeSpan.FromMinutes(5));
        var result = await _store.GetAsync("verification:user");

        result.Should().NotBeNull();
        result!.VerificationCode.Should().Be("123456");
        result.Request.Email.Should().Be("user@example.com");
        result.AttemptCount.Should().Be(0);
    }

    [Fact]
    public async Task RemoveAsync_ShouldDeleteStoredEntry()
    {
        var registration = new PendingRegistration
        {
            Request = new RegisterVerificationModelRequest("user@example.com"),
            VerificationCode = "654321",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            AttemptCount = 2
        };

        await _store.SetAsync("verification:remove", registration, TimeSpan.FromMinutes(1));
        await _store.RemoveAsync("verification:remove");

        var result = await _store.GetAsync("verification:remove");

        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAsync_WithZeroTtl_ShouldStillStoreValue()
    {
        var registration = new PendingRegistration
        {
            Request = new RegisterVerificationModelRequest("user@example.com"),
            VerificationCode = "999000",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddMinutes(1),
            AttemptCount = 1
        };

        await _store.SetAsync("verification:zero-ttl", registration, TimeSpan.Zero);

        var result = await _store.GetAsync("verification:zero-ttl");
        result.Should().NotBeNull();
    }
}
