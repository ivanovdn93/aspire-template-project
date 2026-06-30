using Microsoft.EntityFrameworkCore;
using Yandex.Taxi.Bookz.Identity.Domain.Entities;
using Yandex.Taxi.Bookz.Identity.Domain.Interfaces;

namespace Yandex.Taxi.Bookz.Identity.Infrastructure.Data;

public sealed class UserRepository(IdentityDbContext context) : IUserRepository
{
    public async Task<UserEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await context.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
    }

    public async Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        return await context.Users.AnyAsync(u => u.Email == email, cancellationToken);
    }

    public async Task AddAsync(UserEntity user, CancellationToken cancellationToken = default)
    {
        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken);
    }
}
