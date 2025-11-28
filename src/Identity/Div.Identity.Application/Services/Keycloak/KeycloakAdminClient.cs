using System.Net.Http;
using System.Net.Http.Json;

namespace Div.Identity.Application.Services.Keycloak;

public sealed class KeycloakAdminClient(HttpClient httpClient) : IKeycloakAdminClient
{
    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));

    public Task<HttpResponseMessage> GetAsync(string requestUri, CancellationToken cancellationToken = default)
        => _httpClient.GetAsync(requestUri, cancellationToken);

    public Task<HttpResponseMessage> PostAsync(string requestUri, HttpContent content, CancellationToken cancellationToken = default)
        => _httpClient.PostAsync(requestUri, content, cancellationToken);

    public Task<HttpResponseMessage> PostAsJsonAsync<T>(string requestUri, T value, CancellationToken cancellationToken = default)
        => _httpClient.PostAsJsonAsync(requestUri, value, cancellationToken: cancellationToken);

    public Task<HttpResponseMessage> PutAsync(string requestUri, HttpContent content, CancellationToken cancellationToken = default)
        => _httpClient.PutAsync(requestUri, content, cancellationToken);

    public Task<HttpResponseMessage> DeleteAsync(string requestUri, CancellationToken cancellationToken = default)
        => _httpClient.DeleteAsync(requestUri, cancellationToken);
}
