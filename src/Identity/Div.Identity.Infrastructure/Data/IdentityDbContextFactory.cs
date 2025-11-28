using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Div.Identity.Infrastructure.Data;

public sealed class ApplicationContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<IdentityDbContext>();

        var connectionString =
            Environment.GetEnvironmentVariable("IDENTITY_DB_CONNECTION") ??
            Environment.GetEnvironmentVariable("ConnectionStrings__IdentityDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string for IdentityDbContext not provided. Set IDENTITY_DB_CONNECTION or ConnectionStrings__IdentityDb.");
        }

        optionsBuilder.UseNpgsql(connectionString);

        return new IdentityDbContext(optionsBuilder.Options);
    }
}
