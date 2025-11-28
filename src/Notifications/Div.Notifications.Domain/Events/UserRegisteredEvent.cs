namespace Div.Notifications.Domain.Events;

public sealed record UserRegisteredEvent
{
    public string UserId { get; init; } = string.Empty;
    public string Username { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? TelegramId { get; init; }
    public string Role { get; init; } = string.Empty;
}