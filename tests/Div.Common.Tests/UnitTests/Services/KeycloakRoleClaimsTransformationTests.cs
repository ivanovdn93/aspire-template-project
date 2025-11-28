using System.Security.Claims;
using Div.Common.Services.Auth;
using FluentAssertions;

namespace Div.Common.Tests.UnitTests.Services;

public class KeycloakRoleClaimsTransformationTests
{
    private readonly KeycloakRoleClaimsTransformation _transformation = new();

    [Fact]
    public async Task TransformAsync_WithRealmAccessRoles_ShouldAppendRoleClaims()
    {
        // Arrange
        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim("realm_access", "{\"roles\":[\"admin\",\"manager\"]}"));
        var principal = new ClaimsPrincipal(identity);

        // Act
        var result = await _transformation.TransformAsync(principal);

        // Assert
        result.Should().BeSameAs(principal);
        identity.Claims
            .Where(c => c.Type == ClaimTypes.Role)
            .Select(c => c.Value)
            .Should()
            .BeEquivalentTo(new[] { "admin", "manager" });
    }

    [Fact]
    public async Task TransformAsync_WithMalformedRealmAccess_ShouldNotAddRoles()
    {
        // Arrange
        var identity = new ClaimsIdentity();
        identity.AddClaim(new Claim("realm_access", "{not-json"));
        var principal = new ClaimsPrincipal(identity);

        // Act
        var result = await _transformation.TransformAsync(principal);

        // Assert
        result.Should().BeSameAs(principal);
        identity.Claims.Should().OnlyContain(c => c.Type != ClaimTypes.Role);
    }

    [Fact]
    public async Task TransformAsync_WithoutRealmAccess_ShouldReturnPrincipalUnchanged()
    {
        // Arrange
        var identity = new ClaimsIdentity();
        var principal = new ClaimsPrincipal(identity);

        // Act
        var result = await _transformation.TransformAsync(principal);

        // Assert
        result.Should().BeSameAs(principal);
        identity.Claims.Should().BeEmpty();
    }

    [Fact]
    public async Task TransformAsync_WithNullPrincipal_ShouldThrow()
    {
        // Act
        var act = () => _transformation.TransformAsync(null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
