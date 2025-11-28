using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;
using System.Text.Json;

namespace Div.Common.Services.Auth;

/// <summary>
/// Transforms Keycloak JWT claims by extracting roles from realm_access claim
/// and adding them as standard ASP.NET Core role claims.
/// </summary>
public sealed class KeycloakRoleClaimsTransformation : IClaimsTransformation
{
    private const string RealmAccessClaim = "realm_access";

    private const string RolesProperty = "roles";

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.Identity is not ClaimsIdentity identity)
        {
            return Task.FromResult(principal);
        }

        var claims = new List<Claim>();

        var realmAccess = principal.FindFirst(RealmAccessClaim)?.Value;
        if (!string.IsNullOrEmpty(realmAccess))
        {
            try
            {
                using (var doc = JsonDocument.Parse(realmAccess))
                {
                    if (doc.RootElement.TryGetProperty(RolesProperty, out var roles))
                    {
                        claims.AddRange(from role in roles.EnumerateArray() 
                            select role.GetString() into roleValue where !string.IsNullOrEmpty(roleValue) 
                                select new Claim(ClaimTypes.Role, roleValue));
                    }
                }
            }
            catch (JsonException)
            {
                // Malformed JSON in realm_access claim - skip role extraction
                // Authentication should still work, just without roles
            }
        }

        if (claims.Count > 0)
        {
            identity.AddClaims(claims);
        }

        return Task.FromResult(principal);
    }
}
