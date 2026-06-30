using System.ComponentModel.DataAnnotations;

namespace Yandex.Taxi.Bookz.Identity.API.Models;

public sealed record RegisterRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required, MinLength(6)] string Password,
    [property: Required] string DisplayName);

public sealed record LoginRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Password);

public sealed record AuthResponse(
    string Token,
    DateTimeOffset ExpiresAtUtc,
    string UserId,
    string Email,
    string DisplayName,
    string Role);
