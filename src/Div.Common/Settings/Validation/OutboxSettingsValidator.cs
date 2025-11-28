using Microsoft.Extensions.Options;

namespace Div.Common.Settings.Validation;

/// <summary>
/// Validates OutboxSettings configuration with business logic constraints.
/// </summary>
public class OutboxSettingsValidator : IValidateOptions<OutboxSettings>
{
    public ValidateOptionsResult Validate(string? name, OutboxSettings options)
    {
        var failures = new List<string>();

        if (options.MessageLockTimeoutSeconds < 5)
        {
            failures.Add("MessageLockTimeoutSeconds should be at least 5 seconds.");
        }

        if (options.MessageLockTimeoutSeconds < options.PollingIntervalMs / 1000.0)
        {
            failures.Add("MessageLockTimeoutSeconds should be greater than polling interval to avoid relocking the same messages.");
        }

        // Validate cleanup configuration
        if (options.EnableAutoCleanup && options.MaxMessageAgeHours < 24)
        {
            failures.Add("MaxMessageAgeHours should be at least 24 hours when EnableAutoCleanup is enabled to avoid premature deletion");
        }

        // Validate performance constraints
        if (options.PollingIntervalMs < 1000 && options.BatchSize > 100)
        {
            failures.Add("High-frequency polling (< 1s) with large batch sizes (> 100) may cause performance issues. Consider increasing PollingIntervalMs or decreasing BatchSize.");
        }

        // Warn about aggressive polling
        if (options.PollingIntervalMs < 500)
        {
            failures.Add("PollingIntervalMs < 500ms may cause excessive database load. Use with caution in production environments.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
