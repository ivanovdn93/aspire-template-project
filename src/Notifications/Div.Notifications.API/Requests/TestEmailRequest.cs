namespace Div.Notifications.API.Requests;

public sealed record TestEmailRequest(
    string Message,
    string RecipientEmail);