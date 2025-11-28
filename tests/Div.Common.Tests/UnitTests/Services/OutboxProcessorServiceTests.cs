using Div.Common.Models;
using Div.Common.Services.Kafka;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Div.Common.Tests.UnitTests.Services;

public class OutboxProcessorServiceTests
{
    private static readonly DateTime CreatedAt = new(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ExecuteAsync_StopsGracefully_WhenCancellationRequested()
    {
        var fixture = CreateFixture();
        var polled = CreateCompletionSource();

        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => SignalEmptyBatch(polled));

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => polled.Task.IsCompleted);
    }

    [Fact]
    public async Task ExecuteAsync_ProcessesMessagesAndMarksProcessed()
    {
        var fixture = CreateFixture();
        var processed = CreateCompletionSource();

        var messages = new[]
        {
            CreateMessage("test.topic", "{\"data\":\"value1\"}", "key1"),
            CreateMessage("test.topic2", "{\"data\":\"value2\"}")
        };

        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            messages,
            Array.Empty<OutboxMessage>()
        }));

        fixture.OutboxService.MarkAsProcessedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (call.Arg<Guid>() == messages.Last().Id)
                {
                    processed.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => processed.Task.IsCompleted);

        await fixture.EventProducer.Received(1).ProduceAsync(
            messages[0].Topic,
            messages[0].Payload,
            messages[0].PartitionKey,
            Arg.Any<CancellationToken>());
        await fixture.EventProducer.Received(1).ProduceAsync(
            messages[1].Topic,
            messages[1].Payload,
            messages[1].PartitionKey,
            Arg.Any<CancellationToken>());

        await fixture.OutboxService.Received(1).MarkAsProcessedAsync(messages[0].Id, Arg.Any<CancellationToken>());
        await fixture.OutboxService.Received(1).MarkAsProcessedAsync(messages[1].Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_MarksFailed_WhenProducerThrows()
    {
        var fixture = CreateFixture();
        var failed = CreateCompletionSource();

        var successful = CreateMessage("test.topic2", "{\"data\":\"value2\"}");
        var failing = CreateMessage("test.topic", "{\"data\":\"value1\"}", "key1");

        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            new[] { failing, successful },
            Array.Empty<OutboxMessage>()
        }));

        fixture.EventProducer.ProduceAsync(failing.Topic, failing.Payload, failing.PartitionKey, Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("Kafka broker unavailable"));

        fixture.OutboxService.MarkAsFailedAsync(failing.Id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                failed.TrySetResult(true);
                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => failed.Task.IsCompleted);

        await fixture.OutboxService.Received(1).MarkAsFailedAsync(
            failing.Id,
            "Kafka broker unavailable",
            Arg.Any<CancellationToken>());

        await fixture.EventProducer.Received(1).ProduceAsync(
            successful.Topic,
            successful.Payload,
            successful.PartitionKey,
            Arg.Any<CancellationToken>());
        await fixture.OutboxService.Received(1).MarkAsProcessedAsync(successful.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_MarksFailed_WhenMarkProcessedThrows()
    {
        var fixture = CreateFixture();
        var failed = CreateCompletionSource();
        var message = CreateMessage("test.topic", "{\"data\":\"value\"}");

        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            new[] { message },
            Array.Empty<OutboxMessage>()
        }));

        fixture.OutboxService.MarkAsProcessedAsync(message.Id, Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("db down"));

        fixture.OutboxService.MarkAsFailedAsync(message.Id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                failed.TrySetResult(true);
                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => failed.Task.IsCompleted);

        await fixture.EventProducer.Received(1).ProduceAsync(
            message.Topic,
            message.Payload,
            message.PartitionKey,
            Arg.Any<CancellationToken>());
        await fixture.OutboxService.Received(1).MarkAsFailedAsync(message.Id, "db down", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_RequestsConfiguredBatchSize()
    {
        var fixture = CreateFixture(new OutboxSettings
        {
            BatchSize = 25,
            PollingIntervalMs = 10
        });
        var polled = CreateCompletionSource();

        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                polled.TrySetResult(true);
                return Task.FromResult<IEnumerable<OutboxMessage>>(Array.Empty<OutboxMessage>());
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => polled.Task.IsCompleted);

        await fixture.OutboxService.Received().GetPendingMessagesAsync(25, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_ContinuesPolling_AfterFetchingError()
    {
        var fixture = CreateFixture();
        var polledTwice = CreateCompletionSource();
        var callCount = 0;

        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new InvalidOperationException("Database connection timeout");
                }

                polledTwice.TrySetResult(true);
                return Task.FromResult<IEnumerable<OutboxMessage>>(Array.Empty<OutboxMessage>());
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => polledTwice.Task.IsCompleted);

        callCount.Should().BeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotPublish_WhenBatchEmpty()
    {
        var fixture = CreateFixture();
        var polled = CreateCompletionSource();

        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => SignalEmptyBatch(polled));

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => polled.Task.IsCompleted);

        await fixture.EventProducer.DidNotReceive().ProduceAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_CreatesAndDisposesScopes_PerPollingCycle()
    {
        var fixture = CreateFixture();
        var callCount = 0;

        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callCount++;
                return Task.FromResult<IEnumerable<OutboxMessage>>(Array.Empty<OutboxMessage>());
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => callCount >= 2);

        fixture.ScopeFactory.Received(callCount)
            .CreateScope();

        var disposeCalls = fixture.Scope.ReceivedCalls()
            .Count(call => call.GetMethodInfo().Name == nameof(IDisposable.Dispose));
        disposeCalls.Should().Be(callCount);
    }

    [Fact]
    public async Task ExecuteAsync_ProcessesFullBatch()
    {
        var fixture = CreateFixture(new OutboxSettings
        {
            BatchSize = 10,
            PollingIntervalMs = 10
        });

        var messages = Enumerable.Range(1, 10)
            .Select(i => CreateMessage($"test.topic{i}", $"{{\"id\":{i}}}", $"key{i}"))
            .ToArray();

        var processed = CreateCompletionSource();
        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            messages,
            Array.Empty<OutboxMessage>()
        }));

        var processedCount = 0;
        fixture.OutboxService.MarkAsProcessedAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                processedCount++;
                if (processedCount == messages.Length)
                {
                    processed.TrySetResult(true);
                }

                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => processed.Task.IsCompleted);

        foreach (var message in messages)
        {
            await fixture.EventProducer.Received(1).ProduceAsync(
                message.Topic,
                message.Payload,
                message.PartitionKey,
                Arg.Any<CancellationToken>());
            await fixture.OutboxService.Received(1).MarkAsProcessedAsync(message.Id, Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task ExecuteAsync_ProcessesRemainingMessages_WhenOneFails()
    {
        var fixture = CreateFixture();
        var failed = CreateCompletionSource();

        var success1 = CreateMessage("success.topic1", "{\"status\":\"ok\"}");
        var failedMessage = CreateMessage("fail.topic", "{\"status\":\"fail\"}", "key");
        var success2 = CreateMessage("success.topic2", "{\"status\":\"ok\"}");

        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            new[] { success1, failedMessage, success2 },
            Array.Empty<OutboxMessage>()
        }));

        fixture.EventProducer.ProduceAsync(failedMessage.Topic, failedMessage.Payload, failedMessage.PartitionKey, Arg.Any<CancellationToken>())
            .Throws(new Exception("Transient network error"));

        fixture.OutboxService.MarkAsFailedAsync(failedMessage.Id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                failed.TrySetResult(true);
                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => failed.Task.IsCompleted);

        await fixture.OutboxService.Received(1).MarkAsProcessedAsync(success1.Id, Arg.Any<CancellationToken>());
        await fixture.OutboxService.Received(1).MarkAsProcessedAsync(success2.Id, Arg.Any<CancellationToken>());
        await fixture.OutboxService.Received(1).MarkAsFailedAsync(failedMessage.Id, "Transient network error", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_PassesNullPartitionKey()
    {
        var fixture = CreateFixture();
        var processed = CreateCompletionSource();
        var message = CreateMessage("test.topic", "{\"data\":\"value\"}", null);

        SetupBatches(fixture, new Queue<IEnumerable<OutboxMessage>>(new[]
        {
            new[] { message },
            Array.Empty<OutboxMessage>()
        }));

        fixture.OutboxService.MarkAsProcessedAsync(message.Id, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                processed.TrySetResult(true);
                return Task.CompletedTask;
            });

        await BackgroundServiceTestHost.RunUntilAsync(fixture.CreateSut(), () => processed.Task.IsCompleted);

        await fixture.EventProducer.Received(1).ProduceAsync(
            message.Topic,
            message.Payload,
            null,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Constructor_Throws_WhenServiceProviderMissing()
    {
        var fixture = CreateFixture();
        var options = Options.Create(fixture.Settings);

        Action act = () => new OutboxProcessorService(null!, fixture.Logger, options);

        act.Should().Throw<ArgumentNullException>().WithParameterName("serviceProvider");
    }

    [Fact]
    public void Constructor_Throws_WhenLoggerMissing()
    {
        var fixture = CreateFixture();
        var options = Options.Create(fixture.Settings);

        Action act = () => new OutboxProcessorService(fixture.RootProvider, null!, options);

        act.Should().Throw<ArgumentNullException>().WithParameterName("logger");
    }

    [Fact]
    public void Constructor_Throws_WhenOptionsMissing()
    {
        var fixture = CreateFixture();

        Action act = () => new OutboxProcessorService(fixture.RootProvider, fixture.Logger, null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("options");
    }

    private static OutboxProcessorServiceFixture CreateFixture(OutboxSettings? settings = null) =>
        new(settings);

    private static TaskCompletionSource<bool> CreateCompletionSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static Task<IEnumerable<OutboxMessage>> SignalEmptyBatch(TaskCompletionSource<bool> source)
    {
        source.TrySetResult(true);
        return Task.FromResult<IEnumerable<OutboxMessage>>(Array.Empty<OutboxMessage>());
    }

    private static void SetupBatches(
        OutboxProcessorServiceFixture fixture,
        Queue<IEnumerable<OutboxMessage>> batches)
    {
        fixture.OutboxService.GetPendingMessagesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                var next = batches.Count > 0
                    ? batches.Dequeue()
                    : Array.Empty<OutboxMessage>();
                return Task.FromResult(next);
            });
    }

    private static OutboxMessage CreateMessage(string topic, string payload, string? partitionKey = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Topic = topic,
            MessageType = "TestEvent",
            Payload = payload,
            PartitionKey = partitionKey,
            CreatedAt = CreatedAt,
            IsProcessed = false,
            RetryCount = 0
        };

    private sealed class OutboxProcessorServiceFixture
    {
        public OutboxProcessorServiceFixture(OutboxSettings? settings = null)
        {
            Settings = settings ?? new OutboxSettings
            {
                PollingIntervalMs = 10,
                BatchSize = 5
            };

            ScopeProvider.GetService(typeof(IOutboxService)).Returns(OutboxService);
            ScopeProvider.GetService(typeof(IEventProducer)).Returns(EventProducer);

            Scope.ServiceProvider.Returns(ScopeProvider);
            ScopeFactory.CreateScope().Returns(Scope);

            RootProvider.GetService(typeof(IServiceScopeFactory)).Returns(ScopeFactory);
        }

        public OutboxSettings Settings { get; }
        public IOutboxService OutboxService { get; } = Substitute.For<IOutboxService>();
        public IEventProducer EventProducer { get; } = Substitute.For<IEventProducer>();
        public ILogger<OutboxProcessorService> Logger { get; } = Substitute.For<ILogger<OutboxProcessorService>>();
        public IServiceScopeFactory ScopeFactory { get; } = Substitute.For<IServiceScopeFactory>();
        public IServiceScope Scope { get; } = Substitute.For<IServiceScope>();
        public IServiceProvider RootProvider { get; } = Substitute.For<IServiceProvider>();
        public IServiceProvider ScopeProvider { get; } = Substitute.For<IServiceProvider>();

        public OutboxProcessorService CreateSut() =>
            new(RootProvider, Logger, Options.Create(Settings));
    }
}
