using System.ComponentModel.DataAnnotations;

namespace Div.Notifications.Infrastructure.Settings;

public class KafkaSettings
{
    [Required]
    public string BootstrapServers { get; init; } = null!;

    /// <summary>
    /// Default group id; overridden per consumer if needed.
    /// </summary>
    public string GroupId { get; init; } = string.Empty;

    public string Topic { get; init; } = string.Empty;
}
