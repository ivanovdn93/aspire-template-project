using Confluent.Kafka;
using Div.Common.HealthChecks;
using Div.Common.Settings;
using FluentAssertions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Common.Tests.UnitTests.HealthChecks;

public class KafkaHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_WithAvailableBrokers_ShouldReturnHealthy()
    {
        // Arrange
        var metadataProvider = Substitute.For<IKafkaMetadataProvider>();
        metadataProvider.GetMetadata(Arg.Any<AdminClientConfig>(), Arg.Any<int>())
            .Returns(new KafkaClusterMetadata(new[] { "broker1:9092", "broker2:9092" }, 5));

        var healthCheck = CreateHealthCheck(metadataProvider);

        // Act
        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Should().ContainKey("broker_count").WhoseValue.Should().Be(2);
        result.Description.Should().Contain("healthy");
    }

    [Fact]
    public async Task CheckHealthAsync_WhenMetadataHasNoBrokers_ShouldReturnUnhealthy()
    {
        // Arrange
        var metadataProvider = Substitute.For<IKafkaMetadataProvider>();
        metadataProvider.GetMetadata(Arg.Any<AdminClientConfig>(), Arg.Any<int>())
            .Returns(new KafkaClusterMetadata(Array.Empty<string>(), 0));

        var healthCheck = CreateHealthCheck(metadataProvider);

        // Act
        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("no brokers");
    }

    [Fact]
    public async Task CheckHealthAsync_WhenKafkaThrowsKafkaException_ShouldReturnUnhealthy()
    {
        // Arrange
        var metadataProvider = Substitute.For<IKafkaMetadataProvider>();
        metadataProvider.GetMetadata(Arg.Any<AdminClientConfig>(), Arg.Any<int>())
            .Returns(_ => throw new KafkaException(new Error(ErrorCode.Unknown, "boom")));

        var healthCheck = CreateHealthCheck(metadataProvider);

        // Act
        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Exception.Should().BeOfType<KafkaException>();
    }

    [Fact]
    public async Task CheckHealthAsync_WhenOperationCancelled_ShouldReturnTimeoutDescription()
    {
        // Arrange
        var metadataProvider = Substitute.For<IKafkaMetadataProvider>();
        metadataProvider.GetMetadata(Arg.Any<AdminClientConfig>(), Arg.Any<int>())
            .Returns(_ => throw new OperationCanceledException());

        var healthCheck = CreateHealthCheck(metadataProvider);

        // Act
        var result = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("timed out");
    }

    private static KafkaHealthCheck CreateHealthCheck(IKafkaMetadataProvider metadataProvider)
    {
        var kafkaSettings = new KafkaSettings
        {
            BootstrapServers = "localhost:9092",
            Topics = new KafkaTopics
            {
                UserRegistered = "user.registered",
                SendVerificationCode = "user.verification",
                UserResetPasswordStarted = "user.reset",
                AppointmentCreated = "appt.created",
                AppointmentCancelled = "appt.cancelled"
            },
            Consumer = new KafkaConsumerSettings
            {
                GroupId = "test-group"
            }
        };

        var diagnostics = new DiagnosticSettings
        {
            ServiceName = "tests",
            ServiceVersion = "1.0.0",
            HealthChecks = new HealthCheckSettings
            {
                KafkaHealthCheckTimeoutMs = 2000
            }
        };

        var logger = Substitute.For<ILogger<KafkaHealthCheck>>();

        return new KafkaHealthCheck(
            logger,
            Options.Create(kafkaSettings),
            Options.Create(diagnostics),
            metadataProvider);
    }
}

