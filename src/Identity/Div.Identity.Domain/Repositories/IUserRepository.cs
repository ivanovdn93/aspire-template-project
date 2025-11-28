using Div.Identity.Domain.Entities;

namespace Div.Identity.Domain.Repositories;

public interface IUserRepository
{
    Task<UserEntity?> GetUserByEmail(string email);
}
