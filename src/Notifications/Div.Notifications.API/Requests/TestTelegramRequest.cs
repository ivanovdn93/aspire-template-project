namespace Div.Notifications.API.Requests;

public sealed record TestTelegramRequest(
    string Message,
    string TelegramId);