using System.Net.Http.Json;

namespace Yandex.Taxi.Bookz.Web.Services;

/// <summary>Talks to the Identity API to register and log in users, returning a JWT on success.</summary>
public sealed class IdentityApiClient(HttpClient http)
{
    public async Task<(AuthResponseDto? Auth, string? ErrorCode)> RegisterAsync(
        string email, string password, string displayName, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync("/api/auth/register",
            new { email, password, displayName }, cancellationToken);
        return await ReadAuthAsync(response, cancellationToken);
    }

    public async Task<(AuthResponseDto? Auth, string? ErrorCode)> LoginAsync(
        string email, string password, CancellationToken cancellationToken = default)
    {
        var response = await http.PostAsJsonAsync("/api/auth/login",
            new { email, password }, cancellationToken);
        return await ReadAuthAsync(response, cancellationToken);
    }

    private static async Task<(AuthResponseDto?, string?)> ReadAuthAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<WebApiResponse<AuthResponseDto>>(cancellationToken);
            if (response.IsSuccessStatusCode && body is { Success: true, Data: not null })
            {
                return (body.Data, null);
            }

            return (null, body?.Error?.ErrorCode ?? "auth.error");
        }
        catch
        {
            return (null, "auth.error");
        }
    }
}
