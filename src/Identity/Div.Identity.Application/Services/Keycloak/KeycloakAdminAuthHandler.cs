using System.Net.Http;
using System.Net.Http.Headers;

namespace Div.Identity.Application.Services.Keycloak;

public sealed class KeycloakAdminAuthHandler(IKeycloakTokenProvider tokenProvider) : DelegatingHandler
{
    private readonly IKeycloakTokenProvider _tokenProvider = tokenProvider ?? throw new ArgumentNullException(nameof(tokenProvider));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await _tokenProvider.GetAccessTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, cancellationToken);
    }
}
