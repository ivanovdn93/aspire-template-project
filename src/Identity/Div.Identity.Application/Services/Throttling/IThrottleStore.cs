namespace Div.Identity.Application.Services.Throttling;

public interface IThrottleStore
{
    Task<bool> IsBlockedAsync(string key, CancellationToken cancellationToken = default);

    Task BlockAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default);
}
