namespace Div.Identity.Application.Models.Requests;

public sealed record UpdateUserRequest(
    string? Email,
    string? FirstName,
    string? LastName);