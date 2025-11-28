namespace Div.Identity.Application.Models.Requests;

public sealed record RegisterUserRequest(
    string Username,
    string Email,
    string? TelegramId,
    string FirstName,
    string LastName,
    string Password,
    string Role,
    string VerifyCode);

public sealed record RegisterVerificationModelRequest(string Email);