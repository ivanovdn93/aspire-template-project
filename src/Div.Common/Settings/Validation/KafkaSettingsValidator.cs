using Microsoft.Extensions.Options;

namespace Div.Common.Settings.Validation;

/// <summary>
/// Validates KafkaSettings configuration at startup with custom business rules.
/// Provides compile-time safety and detailed error messages for misconfiguration.
/// </summary>
[OptionsValidator]
public partial class KafkaSettingsValidator : IValidateOptions<KafkaSettings>
{
}

/// <summary>
/// Validates KafkaProducerSettings configuration with Kafka-specific constraints.
/// </summary>
public class KafkaProducerSettingsValidator : IValidateOptions<KafkaProducerSettings>
{
    public ValidateOptionsResult Validate(string? name, KafkaProducerSettings options)
    {
        var failures = new List<string>();

        // Validate idempotence constraints
        if (options.EnableIdempotence && options.MaxInFlight > 5)
        {
            failures.Add("MaxInFlight must be <= 5 when EnableIdempotence is true (Kafka idempotent producer requirement)");
        }

        // Validate timeout relationships
        if (options.RequestTimeoutMs >= options.MessageTimeoutMs)
        {
            failures.Add("RequestTimeoutMs must be less than MessageTimeoutMs to allow for retries");
        }

        // Validate batching configuration
        if (options.LingerMs > 0 && options.BatchSize == 0)
        {
            failures.Add("LingerMs should be 0 when BatchSize is 0 (no batching)");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

/// <summary>
/// Validates KafkaConsumerSettings configuration with consumer-specific rules.
/// </summary>
public class KafkaConsumerSettingsValidator : IValidateOptions<KafkaConsumerSettings>
{
    public ValidateOptionsResult Validate(string? name, KafkaConsumerSettings options)
    {
        var failures = new List<string>();

        // Validate session timeout relationships
        if (options.SessionTimeoutMs >= options.MaxPollIntervalMs)
        {
            failures.Add("SessionTimeoutMs must be less than MaxPollIntervalMs to prevent premature session expiration");
        }

        // Validate auto-commit consistency
        if (!options.EnableAutoCommit && options.AutoCommitIntervalMs != 5000)
        {
            failures.Add("AutoCommitIntervalMs is ignored when EnableAutoCommit is false. Consider using default value.");
        }

        // Validate fetch settings
        if (options.FetchWaitMaxMs > options.SessionTimeoutMs / 2)
        {
            failures.Add("FetchWaitMaxMs should be less than half of SessionTimeoutMs to maintain responsiveness");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
