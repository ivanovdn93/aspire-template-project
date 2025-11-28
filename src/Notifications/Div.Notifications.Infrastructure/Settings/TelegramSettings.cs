using System.ComponentModel.DataAnnotations;

namespace Div.Notifications.Infrastructure.Settings;

public sealed record TelegramSettings
{
    [Required]
    public string BotToken { get; init; } = string.Empty;

    [Required]
    public string BotUsername { get; init; } = string.Empty;

    [Required]
    [Url]
    public string ApiUrl { get; init; } = string.Empty;
}
