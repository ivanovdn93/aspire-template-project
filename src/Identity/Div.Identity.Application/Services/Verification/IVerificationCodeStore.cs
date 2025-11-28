using Div.Identity.Application.Models.Cache;

namespace Div.Identity.Application.Services.Verification;

public interface IVerificationCodeStore
{
    Task<PendingRegistration?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task SetAsync(string key, PendingRegistration registration, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
