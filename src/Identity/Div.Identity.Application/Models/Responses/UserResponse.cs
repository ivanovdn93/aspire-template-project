namespace Div.Identity.Application.Models.Responses;

public sealed record UserResponse(
    string Id,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string Role);