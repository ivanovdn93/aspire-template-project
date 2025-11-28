using Div.Common.Infrastructure;
using Div.Identity.Application.Settings;
using Div.Identity.Infrastructure.Security;
using Div.Identity.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Div.TestSupport;
using Xunit;

namespace Div.Identity.Tests.IntegrationTests;

public class JwtProviderTests
{
    private const string Secret = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task GenerateResetPasswordToken_ShouldBeVerifiedAndContainEmail()
    {
        var dateTimeProvider = new TestDateTimeProvider(DateTimeOffset.UtcNow);

        var jwtProvider = new JwtProvider(
            Options.Create(new JwtOptions
            {
                SecretKey = Secret,
                Issuer = "identity-service",
                ResetPasswordTokenExpiresInSeconds = 600
            }),
            dateTimeProvider);

        var user = UserEntityFactory.WithEmail("user@example.com");

        var token = jwtProvider.GenerateResetPasswordToken(user);
        var result = await jwtProvider.VerifyResetPasswordTokenAndGetClaims(token);

        result.IsVerified.Should().BeTrue();
        result.Claims.Should().ContainSingle(c => c.Type == "email" && c.Value == "user@example.com");
    }

    [Fact]
    public async Task VerifyResetPasswordTokenAndGetClaims_ShouldReturnInvalid_WhenTokenExpired()
    {
        var dateTimeProvider = new TestDateTimeProvider(DateTimeOffset.UtcNow.AddMinutes(-10));

        var jwtProvider = new JwtProvider(
            Options.Create(new JwtOptions
            {
                SecretKey = Secret,
                Issuer = "identity-service",
                ResetPasswordTokenExpiresInSeconds = 60
            }),
            dateTimeProvider);

        var user = UserEntityFactory.WithEmail("expired@example.com");

        var token = jwtProvider.GenerateResetPasswordToken(user);
        var result = await jwtProvider.VerifyResetPasswordTokenAndGetClaims(token);

        result.IsVerified.Should().BeFalse();
    }
}
