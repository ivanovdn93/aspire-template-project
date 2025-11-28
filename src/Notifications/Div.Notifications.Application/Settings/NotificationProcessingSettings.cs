using System.ComponentModel.DataAnnotations;

namespace Div.Notifications.Application.Settings;

/// <summary>
/// Tune notification processing loop without hardcoding timings and retry limits.
/// </summary>
public sealed record NotificationProcessingSettings
{
    /// <summary>
    /// Max notifications to pick per polling iteration.
    /// </summary>
    [Range(1, 500)]
    public int BatchSize { get; init; } = 50;

    /// <summary>
    /// Maximum send attempts before giving up.
    /// </summary>
    [Range(1, 20)]
    public int MaxRetryAttempts { get; init; } = 5;

    /// <summary>
    /// Delay (seconds) when there is nothing to process.
    /// </summary>
    [Range(1, 300)]
    public int IdleDelaySeconds { get; init; } = 30;

    /// <summary>
    /// Delay (seconds) applied when the loop hits unexpected errors.
    /// </summary>
    [Range(1, 300)]
    public int ErrorDelaySeconds { get; init; } = 10;
}
