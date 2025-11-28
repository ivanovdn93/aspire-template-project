using Div.Common.Settings;
using Div.Common.Settings.Validation;
using FluentAssertions;

namespace Div.Common.Tests.UnitTests.Validation;

public class KafkaSettingsValidatorTests
{
    [Fact]
    public void ProducerValidator_ShouldFail_WhenIdempotenceAndMaxInFlightInvalid()
    {
        // Arrange
        var validator = new KafkaProducerSettingsValidator();
        var options = new KafkaProducerSettings
        {
            EnableIdempotence = true,
            MaxInFlight = 6
        };

        // Act
        var result = validator.Validate(string.Empty, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("MaxInFlight"));
    }

    [Fact]
    public void ProducerValidator_ShouldFail_WhenRequestTimeoutNotLessThanMessageTimeout()
    {
        var validator = new KafkaProducerSettingsValidator();
        var options = new KafkaProducerSettings
        {
            MessageTimeoutMs = 1000,
            RequestTimeoutMs = 2000
        };

        var result = validator.Validate(string.Empty, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("RequestTimeoutMs"));
    }

    [Fact]
    public void ProducerValidator_ShouldFail_WhenBatchingConfigurationInvalid()
    {
        var validator = new KafkaProducerSettingsValidator();
        var options = new KafkaProducerSettings
        {
            BatchSize = 0,
            LingerMs = 10
        };

        var result = validator.Validate(string.Empty, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("LingerMs"));
    }

    [Fact]
    public void ProducerValidator_ShouldSucceed_WithValidConfiguration()
    {
        var validator = new KafkaProducerSettingsValidator();
        var options = new KafkaProducerSettings
        {
            EnableIdempotence = true,
            MaxInFlight = 5,
            RequestTimeoutMs = 2000,
            MessageTimeoutMs = 5000,
            BatchSize = 16384,
            LingerMs = 5
        };

        var result = validator.Validate(string.Empty, options);

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void ConsumerValidator_ShouldFail_WhenSessionTimeoutTooHigh()
    {
        var validator = new KafkaConsumerSettingsValidator();
        var options = new KafkaConsumerSettings
        {
            SessionTimeoutMs = 60000,
            MaxPollIntervalMs = 1000
        };

        var result = validator.Validate(string.Empty, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("SessionTimeoutMs"));
    }

    [Fact]
    public void ConsumerValidator_ShouldFail_WhenAutoCommitIntervalCustomizedButDisabled()
    {
        var validator = new KafkaConsumerSettingsValidator();
        var options = new KafkaConsumerSettings
        {
            EnableAutoCommit = false,
            AutoCommitIntervalMs = 10000
        };

        var result = validator.Validate(string.Empty, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("AutoCommitIntervalMs"));
    }

    [Fact]
    public void ConsumerValidator_ShouldFail_WhenFetchWaitTooHigh()
    {
        var validator = new KafkaConsumerSettingsValidator();
        var options = new KafkaConsumerSettings
        {
            SessionTimeoutMs = 6000,
            FetchWaitMaxMs = 4000
        };

        var result = validator.Validate(string.Empty, options);

        result.Failed.Should().BeTrue();
        result.Failures.Should().Contain(f => f.Contains("FetchWaitMaxMs"));
    }

    [Fact]
    public void ConsumerValidator_ShouldSucceed_WithValidConfiguration()
    {
        var validator = new KafkaConsumerSettingsValidator();
        var options = new KafkaConsumerSettings
        {
            SessionTimeoutMs = 30000,
            MaxPollIntervalMs = 60000,
            EnableAutoCommit = true,
            AutoCommitIntervalMs = 5000,
            FetchWaitMaxMs = 1000
        };

        var result = validator.Validate(string.Empty, options);

        result.Succeeded.Should().BeTrue();
    }
}
