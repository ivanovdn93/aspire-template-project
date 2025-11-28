namespace Div.Notifications.Domain.Events;

public sealed record UserResetPasswordStartedEvent(
    string Email,
    string ResetPasswordLink);