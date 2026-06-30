using Yandex.Taxi.Bookz.Identity.Domain.Entities;

namespace Yandex.Taxi.Bookz.Identity.Domain.Interfaces;

public interface IUserRepository
{
    Task<UserEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);

    Task AddAsync(UserEntity user, CancellationToken cancellationToken = default);
}
