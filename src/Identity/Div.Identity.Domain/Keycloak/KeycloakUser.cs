namespace Div.Identity.Domain.Keycloak;

public sealed class KeycloakUser
{
    public string? Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public bool Enabled { get; set; }
    public bool EmailVerified { get; set; }
    public IEnumerable<KeycloakRole> RealmRoles { get; init; } = Array.Empty<KeycloakRole>();
}
