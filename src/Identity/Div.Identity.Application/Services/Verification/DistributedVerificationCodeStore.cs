using System.Text.Json;
using Div.Identity.Application.Models.Cache;
using Microsoft.Extensions.Caching.Distributed;

namespace Div.Identity.Application.Services.Verification;

public sealed class DistributedVerificationCodeStore(IDistributedCache cache) : IVerificationCodeStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly IDistributedCache _cache = cache ?? throw new ArgumentNullException(nameof(cache));

    public async Task<PendingRegistration?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var bytes = await _cache.GetAsync(key, cancellationToken);
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        return JsonSerializer.Deserialize<PendingRegistration>(bytes, SerializerOptions);
    }

    public async Task SetAsync(string key, PendingRegistration registration, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        var absoluteExpiration = ttl > TimeSpan.Zero ? ttl : TimeSpan.FromMinutes(1);
        var payload = JsonSerializer.SerializeToUtf8Bytes(registration, SerializerOptions);
        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = absoluteExpiration
        };

        await _cache.SetAsync(key, payload, options, cancellationToken);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        => _cache.RemoveAsync(key, cancellationToken);
}
