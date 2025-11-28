namespace Div.Notifications.Domain.Entities;

public class TelegramUserEntity(Guid userId, long telegramChatId, DateTime linkedAt)
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; } = userId;
    public long TelegramChatId { get; init; } = telegramChatId;
    public DateTime LinkedAt { get; init; } = linkedAt;
}