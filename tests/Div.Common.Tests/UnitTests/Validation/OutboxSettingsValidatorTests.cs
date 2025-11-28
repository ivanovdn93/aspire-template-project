using Div.Common.Settings;
using Div.Common.Settings.Validation;
using FluentAssertions;

namespace Div.Common.Tests.UnitTests.Validation;

public class OutboxSettingsValidatorTests
{
    [Fact]
    public void Validate_ShouldFail_WhenAutoCleanupTooAggressive()
    {
        var validator = new OutboxSettingsValidator();
        var settings = new OutboxSettings
        {
            EnableAutoCleanup = true,
            MaxMessageAgeHours = 12
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("MaxMessageAgeHours"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenPollingTooFastWithLargeBatch()
    {
        var validator = new OutboxSettingsValidator();
        var settings = new OutboxSettings
        {
            PollingIntervalMs = 500,
            BatchSize = 200
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("performance issues"));
    }

    [Fact]
    public void Validate_ShouldFail_WhenPollingIntervalBelowSafetyThreshold()
    {
        var validator = new OutboxSettingsValidator();
        var settings = new OutboxSettings
        {
            PollingIntervalMs = 100,
            BatchSize = 10
        };

        var result = validator.Validate(null, settings);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("500ms"));
    }

    [Fact]
    public void Validate_ShouldSucceed_WithBalancedConfiguration()
    {
        var validator = new OutboxSettingsValidator();
        var settings = new OutboxSettings
        {
            PollingIntervalMs = 2000,
            BatchSize = 25,
            EnableAutoCleanup = false,
            MaxMessageAgeHours = 48
        };

        var result = validator.Validate(null, settings);
        result.Succeeded.Should().BeTrue();
    }
}
