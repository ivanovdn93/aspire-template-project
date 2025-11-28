using Microsoft.Extensions.Caching.Distributed;

namespace Div.Identity.Application.Services.Throttling;

public sealed class DistributedThrottleStore(IDistributedCache cache) : IThrottleStore
{
    private readonly IDistributedCache _cache = cache ?? throw new ArgumentNullException(nameof(cache));

    public async Task<bool> IsBlockedAsync(string key, CancellationToken cancellationToken = default)
    {
        var existing = await _cache.GetAsync(key, cancellationToken);
        return existing != null;
    }

    public Task BlockAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = ttl > TimeSpan.Zero ? ttl : TimeSpan.FromMinutes(1)
        };

        return _cache.SetAsync(key, Array.Empty<byte>(), options, cancellationToken);
    }
}
