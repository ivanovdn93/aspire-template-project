using Microsoft.Extensions.Options;

namespace Div.Common.Settings.Validation;

/// <summary>
/// Validates ResilienceSettings configuration with resilience pattern best practices.
/// </summary>
public class ResilienceSettingsValidator : IValidateOptions<ResilienceSettings>
{
    public ValidateOptionsResult Validate(string? name, ResilienceSettings options)
    {
        var failures = new List<string>();

        // Validate exponential backoff doesn't exceed operation timeout
        var maxBackoffDelay = options.BaseRetryDelayMs * Math.Pow(2, options.MaxRetries - 1);
        if (maxBackoffDelay > options.OperationTimeoutMs)
        {
            failures.Add($"Maximum exponential backoff delay ({maxBackoffDelay}ms) exceeds OperationTimeoutMs ({options.OperationTimeoutMs}ms). Reduce MaxRetries or increase OperationTimeoutMs.");
        }

        // Validate circuit breaker duration is reasonable
        if (options.CircuitBreakerDurationSeconds < options.BaseRetryDelayMs / 1000)
        {
            failures.Add("CircuitBreakerDurationSeconds should be at least as long as BaseRetryDelayMs to prevent rapid open/close cycles");
        }

        // Validate total retry time doesn't exceed polling interval
        var totalRetryTime = CalculateTotalRetryTime(options.MaxRetries, options.BaseRetryDelayMs);
        if (totalRetryTime > options.OutboxPollingIntervalMs * 2)
        {
            failures.Add($"Total retry time ({totalRetryTime}ms) significantly exceeds OutboxPollingIntervalMs ({options.OutboxPollingIntervalMs}ms). This may cause message processing delays.");
        }

        // Validate circuit breaker threshold
        if (options.CircuitBreakerThreshold < 0.3)
        {
            failures.Add("CircuitBreakerThreshold < 0.3 (30%) may cause excessive circuit breaking. Consider a higher threshold for production.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }

    private static long CalculateTotalRetryTime(int maxRetries, int baseRetryDelayMs)
    {
        long total = 0;
        for (var i = 0; i < maxRetries; i++)
        {
            total += baseRetryDelayMs * (long)Math.Pow(2, i);
        }
        return total;
    }
}
