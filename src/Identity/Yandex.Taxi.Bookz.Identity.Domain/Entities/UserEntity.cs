namespace Yandex.Taxi.Bookz.Identity.Domain.Entities;

/// <summary>
/// A registered user of the library. Passwords are stored only as a hash.
/// </summary>
public sealed class UserEntity
{
    public Guid Id { get; init; }

    public required string Email { get; set; }

    public required string PasswordHash { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>Role name ("user" or "admin").</summary>
    public string Role { get; set; } = "user";

    public DateTimeOffset CreatedAt { get; init; }
}
