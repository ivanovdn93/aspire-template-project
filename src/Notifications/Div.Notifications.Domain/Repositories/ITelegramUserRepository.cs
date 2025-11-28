namespace Div.Notifications.Domain.Repositories;

public interface ITelegramUserRepository
{
    Task<long?> GetTelegramChatIdAsync(Guid userId, CancellationToken cancellationToken = default);
}