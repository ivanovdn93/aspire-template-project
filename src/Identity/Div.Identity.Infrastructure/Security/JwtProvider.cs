using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Div.Common.Infrastructure;
using Div.Identity.Application.Abstractions.Security;
using Div.Identity.Application.Settings;
using Div.Identity.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Div.Identity.Infrastructure.Security;

public sealed class JwtProvider(
    IOptions<JwtOptions> jwtOptions,
    IDateTimeProvider dateTimeProvider) : IJwtProvider
{
    private readonly JwtOptions _options = jwtOptions.Value;

    public string GenerateResetPasswordToken(UserEntity userEntity)
    {
        ArgumentNullException.ThrowIfNull(userEntity);
        ArgumentNullException.ThrowIfNull(userEntity.Email);

        Claim[] claims = [new("email", userEntity.Email)];

        var credentials = CreateSigningCredentials();

        var accessToken = CreateJwtToken(
            claims,
            credentials,
            TimeSpan.FromSeconds(_options.ResetPasswordTokenExpiresInSeconds));

        return new JwtSecurityTokenHandler().WriteToken(accessToken);
    }

    private SigningCredentials CreateSigningCredentials()
    {
        return new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey)),
            SecurityAlgorithms.HmacSha384Signature);
    }

    private JwtSecurityToken CreateJwtToken(Claim[] claims, SigningCredentials credentials, TimeSpan duration)
    {
        return new JwtSecurityToken(
            claims: claims,
            issuer: _options.Issuer,
            signingCredentials: credentials,
            expires: dateTimeProvider.UtcNow.Add(duration));
    }

    public async Task<IJwtProvider.VerifyingResult> VerifyResetPasswordTokenAndGetClaims(string resetToken)
    {
        var tokenHandler = new JwtSecurityTokenHandler { MapInboundClaims = false };


        var result = await tokenHandler.ValidateTokenAsync(resetToken, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = _options.Issuer,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey))
        });

        var isVerified = result.IsValid;

        return isVerified
            ? new IJwtProvider.VerifyingResult(true, result.ClaimsIdentity.Claims.ToArray())
            : new IJwtProvider.VerifyingResult(false);
    }
}
