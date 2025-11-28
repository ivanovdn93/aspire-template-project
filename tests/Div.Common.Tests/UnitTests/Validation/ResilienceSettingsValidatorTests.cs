using Div.Common.Settings;
using Div.Common.Settings.Validation;
using FluentAssertions;

namespace Div.Common.Tests.UnitTests.Validation;

public class ResilienceSettingsValidatorTests
{
    [Fact]
    public void Validate_ShouldFail_WhenBackoffExceedsOperationTimeout()
    {
        var validator = new ResilienceSettingsValidator();
        var settings = new ResilienceSettings
        {
            MaxRetries = 10,
            BaseRetryDelayMs = 10000,
            OperationTimeoutMs = 5000
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("exceeds OperationTimeoutMs"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenCircuitBreakerDurationTooShort()
    {
        var validator = new ResilienceSettingsValidator();
        var settings = new ResilienceSettings
        {
            BaseRetryDelayMs = 2000,
            CircuitBreakerDurationSeconds = 1
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("CircuitBreakerDurationSeconds"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTotalRetryTimeTooHigh()
    {
        var validator = new ResilienceSettingsValidator();
        var settings = new ResilienceSettings
        {
            MaxRetries = 6,
            BaseRetryDelayMs = 5000,
            OutboxPollingIntervalMs = 2000
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("Total retry time"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenCircuitBreakerThresholdTooLow()
    {
        var validator = new ResilienceSettingsValidator();
        var settings = new ResilienceSettings
        {
            CircuitBreakerThreshold = 0.1
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("CircuitBreakerThreshold"));
    }

    [Fact]
    public void Validate_ShouldSucceed_WhenSettingsBalanced()
    {
        var validator = new ResilienceSettingsValidator();
        var settings = new ResilienceSettings
        {
            MaxRetries = 3,
            BaseRetryDelayMs = 1000,
            OperationTimeoutMs = 30000,
            CircuitBreakerDurationSeconds = 10,
            CircuitBreakerThreshold = 0.5,
            OutboxPollingIntervalMs = 10000
        };

        var result = validator.Validate(null, settings);

        result.Succeeded.Should().BeTrue();
    }
}

