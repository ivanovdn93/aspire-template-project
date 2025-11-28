using System.ComponentModel.DataAnnotations;

namespace Div.Identity.Application.Settings;

public sealed record JwtOptions
{
    [Required(ErrorMessage = "JWT SecretKey is required")]
    [MinLength(32, ErrorMessage = "SecretKey must be at least 32 characters long")]
    public string SecretKey { get; init; } = string.Empty;

    [Required(ErrorMessage = "JWT Issuer is required")]
    [MinLength(1)]
    public string Issuer { get; init; } = string.Empty;

    [Range(60, 86400, ErrorMessage = "ResetPasswordTokenExpiresInSeconds must be between 60 seconds and 24 hours")]
    public int ResetPasswordTokenExpiresInSeconds { get; init; } = 600;
}
