using System.ComponentModel.DataAnnotations;

namespace Div.Notifications.Infrastructure.Settings;

public sealed record SmtpSettings
{
    [Required]
    public string Server { get; init; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; init; }

    [Required]
    public string Username { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;

    [Required, EmailAddress]
    public string FromAddress { get; init; } = string.Empty;
}
