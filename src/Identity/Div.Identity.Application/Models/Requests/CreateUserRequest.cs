namespace Div.Identity.Application.Models.Requests;

public sealed record CreateUserRequest(
    string Username,
    string Password,
    string Email,
    string FirstName,
    string LastName,
    string Role,
    bool EmailVerified = false);