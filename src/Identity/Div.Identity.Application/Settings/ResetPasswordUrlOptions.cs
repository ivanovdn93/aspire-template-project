using System.ComponentModel.DataAnnotations;

namespace Div.Identity.Application.Settings;

public sealed record ResetPasswordUrlOptions
{
    [Required]
    [Url]
    public string Url { get; init; } = string.Empty;
}
