using Div.Identity.Application.Services.Throttling;
using FluentAssertions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Div.Identity.Tests.IntegrationTests;

public class DistributedThrottleStoreTests
{
    private readonly IDistributedCache _cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
    private readonly DistributedThrottleStore _store;

    public DistributedThrottleStoreTests()
    {
        _store = new DistributedThrottleStore(_cache);
    }

    [Fact]
    public async Task IsBlockedAsync_ShouldReturnFalse_WhenKeyNotBlocked()
    {
        var result = await _store.IsBlockedAsync("missing-key");

        result.Should().BeFalse();
    }

    [Fact]
    public async Task BlockAsync_ShouldMarkKeyAsBlocked()
    {
        var key = "rate:limit";

        await _store.BlockAsync(key, TimeSpan.FromSeconds(30));
        var blocked = await _store.IsBlockedAsync(key);

        blocked.Should().BeTrue();
    }

    [Fact]
    public async Task BlockAsync_WithNonPositiveTtl_ShouldFallbackToDefault()
    {
        var key = "rate:zero-ttl";

        await _store.BlockAsync(key, TimeSpan.Zero);
        var blocked = await _store.IsBlockedAsync(key);

        blocked.Should().BeTrue();
    }
}
