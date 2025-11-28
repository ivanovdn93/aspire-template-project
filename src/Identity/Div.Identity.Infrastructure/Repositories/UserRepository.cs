using Div.Identity.Domain.Entities;
using Div.Identity.Domain.Repositories;
using Div.Identity.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Div.Identity.Infrastructure.Repositories;

public sealed class UserRepository(IdentityDbContext dbContext) : IUserRepository
{
    public async Task<UserEntity?> GetUserByEmail(string email)
    {
        return await dbContext.UserEntities.FirstOrDefaultAsync(u => u.Email == email);
    }
}
