using System.Net.Http.Json;
using Div.Common.Infrastructure;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Keycloak;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Identity.Application.Services.Keycloak;

public sealed class KeycloakTokenProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<KeycloakSettings> options,
    ILogger<KeycloakTokenProvider> logger,
    IDateTimeProvider dateTimeProvider)
    : IKeycloakTokenProvider, IDisposable
{
    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    private readonly KeycloakSettings _settings = options.Value ?? throw new ArgumentNullException(nameof(options));
    private readonly ILogger<KeycloakTokenProvider> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IDateTimeProvider _dateTimeProvider = dateTimeProvider ?? throw new ArgumentNullException(nameof(dateTimeProvider));
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (IsTokenValid())
        {
            return _accessToken!;
        }

        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            if (IsTokenValid())
            {
                return _accessToken!;
            }

            var client = _httpClientFactory.CreateClient("KeycloakToken");

            using var tokenRequest = new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("client_id", _settings.ClientId ?? string.Empty),
                new KeyValuePair<string, string>("client_secret", _settings.ClientSecret ?? string.Empty),
                new KeyValuePair<string, string>("grant_type", "client_credentials")
            ]);

            using var response = await client.PostAsync(_settings.TokenUrl, tokenRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Keycloak token request failed with status {Status}: {Body}", response.StatusCode, body);
                response.EnsureSuccessStatusCode();
            }

            var payload = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken: cancellationToken);
            if (payload == null || string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                throw new InvalidOperationException("Failed to deserialize Keycloak access token.");
            }

            _accessToken = payload.AccessToken;
            var expiresIn = payload.ExpiresIn <= 0 ? 60 : payload.ExpiresIn;
            _expiresAt = _dateTimeProvider.UtcNowOffset.AddSeconds(expiresIn - 30);

            return _accessToken;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private bool IsTokenValid()
        => !string.IsNullOrEmpty(_accessToken) && _expiresAt > _dateTimeProvider.UtcNowOffset;

    public void Dispose()
    {
        _semaphore.Dispose();
        GC.SuppressFinalize(this);
    }
}
