using System.ComponentModel.DataAnnotations;

namespace Div.Identity.Domain.Keycloak;

public sealed class VerificationSettings
{
    [Range(1, 100, ErrorMessage = "RegistrationMaxAttemptCount must be between 1 and 100.")]
    public int RegistrationMaxAttemptCount { get; set; } = 5;

    [Range(1, 1440, ErrorMessage = "ExpiresLifetimeMinute must be between 1 and 1440 (24 hours).")]
    public int ExpiresLifetimeMinute { get; set; } = 15;

    [Required(ErrorMessage = "VerifyCodeHeaderString is required.")]
    [MinLength(1)]
    public string VerifyCodeHeaderString { get; set; } = "verification_code_";
}
