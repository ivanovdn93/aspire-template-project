namespace Div.Notifications.Application.Models;

/// <summary>
/// Represents a response containing information about the Telegram account linking URL.
/// </summary>
public sealed record TelegramLinkResponse(
    string DeepLink,
    string Token,
    DateTime ExpiresAt);