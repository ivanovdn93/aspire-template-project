namespace Div.Identity.Domain.Entities;

public partial class UserEntity
{
    public string Id { get; private set; } = null!;

    public string? Email { get; private set; }

    public string? EmailConstraint { get; private set; }

    public bool EmailVerified { get; set; }

    public bool Enabled { get; private set; }

    public string? FederationLink { get; private set; }

    public string? FirstName { get; private set; }

    public string? LastName { get; private set; }

    public string? RealmId { get; private set; }

    public string? Username { get; private set; }

    public long? CreatedTimestamp { get; private set; }

    public string? ServiceAccountClientLink { get; private set; }

    public int NotBefore { get; private set; }
}
