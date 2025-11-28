namespace Div.Notifications.Domain.Entities;

public class TelegramLinkingTokenEntity(
    Guid userId,
    string token,
    DateTime createdAt,
    DateTime expiresAt)
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; } = userId;
    public string Token { get; init; } = token;
    public DateTime CreatedAt { get; init; } = createdAt;
    public DateTime ExpiresAt { get; init; } = expiresAt;
    public bool IsUsed { get; set; }
    public DateTime? UsedAt { get; set; }
}