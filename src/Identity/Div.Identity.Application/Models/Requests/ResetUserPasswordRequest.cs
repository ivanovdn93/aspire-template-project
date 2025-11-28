namespace Div.Identity.Application.Models.Requests;

public sealed record ResetUserPasswordRequest(
    string ResetPasswordToken,
    string NewPassword);