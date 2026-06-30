using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Yandex.Taxi.Bookz.Common.Auth;
using Yandex.Taxi.Bookz.Common.Infrastructure;
using Yandex.Taxi.Bookz.Identity.Domain.Entities;

namespace Yandex.Taxi.Bookz.Identity.API.Services;

/// <summary>
/// Issues symmetric-key (HS256) JWT access tokens that the Books API validates.
/// </summary>
public sealed class TokenService(JwtSettings settings, IDateTimeProvider dateTimeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    public (string Token, DateTimeOffset ExpiresAt) CreateToken(UserEntity user)
    {
        var now = dateTimeProvider.UtcNow;
        var expires = now.AddMinutes(settings.ExpiresInMinutes);

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SecretKey));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = user.Id.ToString(),
                ["email"] = user.Email,
                ["name"] = user.DisplayName,
                ["role"] = user.Role
            }
        };

        var token = _handler.CreateToken(descriptor);
        return (token, expires);
    }
}
