using Div.Notifications.Domain.Repositories;
using Div.Notifications.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Div.Notifications.Infrastructure.Repositories;

public sealed class TelegramUserRepository(NotificationDbContext context) : ITelegramUserRepository
{
    public async Task<long?> GetTelegramChatIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var telegramUser = await context.TelegramUsers
            .FirstOrDefaultAsync(tu => tu.UserId == userId, cancellationToken);

        return telegramUser?.TelegramChatId;
    }
}