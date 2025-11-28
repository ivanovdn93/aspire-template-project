
namespace Div.Notifications.Domain.Events
{
    public sealed record UserSendEmailVerificationCodeEvent(
        string Email,
        string Code
    );
}
