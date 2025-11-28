namespace Div.Identity.Application.Services.Keycloak;

public interface IKeycloakTokenProvider
{
    Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default);
}
