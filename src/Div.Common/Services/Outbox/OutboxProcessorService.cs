using System;
using Div.Common.Services.Kafka;
using Div.Common.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Common.Services.Outbox;

public sealed class OutboxProcessorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxProcessorService> _logger;
    private readonly OutboxSettings _settings;

    public OutboxProcessorService(
        IServiceProvider serviceProvider,
        ILogger<OutboxProcessorService> logger,
        IOptions<OutboxSettings> options)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _settings = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            bool processedBatch;
            try
            {
                processedBatch = await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while processing outbox messages");
                processedBatch = false;
            }

            if (!processedBatch)
            {
                await Task.Delay(_settings.PollingIntervalMs, stoppingToken);
            }
        }
    }

    private async Task<bool> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        using (var scope = _serviceProvider.CreateScope())
        {
            var outboxService = scope.ServiceProvider.GetRequiredService<IOutboxService>();
            var eventProducer = scope.ServiceProvider.GetRequiredService<IEventProducer>();

            var pendingMessages = (await outboxService.GetPendingMessagesAsync(_settings.BatchSize, cancellationToken))
                .ToList();

            if (pendingMessages.Count > 0)
            {
                foreach (var message in pendingMessages)
                {
                    try
                    {
                        await eventProducer.ProduceAsync(message.Topic, message.Payload, message.PartitionKey, cancellationToken);
                        await outboxService.MarkAsProcessedAsync(message.Id, cancellationToken);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to process outbox message {MessageId}", message.Id);
                        await outboxService.MarkAsFailedAsync(message.Id, ex.Message, cancellationToken);
                    }
                }
            }

            await CleanupOutboxAsync(outboxService, cancellationToken);

            return pendingMessages.Count > 0;
        }
    }

    private async Task CleanupOutboxAsync(IOutboxService outboxService, CancellationToken cancellationToken)
    {
        if (!_settings.EnableAutoCleanup || _settings.MaxMessageAgeHours <= 0)
        {
            return;
        }

        try
        {
            var removed = await outboxService.CleanupProcessedAsync(
                TimeSpan.FromHours(_settings.MaxMessageAgeHours),
                cancellationToken);

            if (removed > 0)
            {
                _logger.LogDebug("Outbox cleanup removed {Count} processed messages", removed);
            }
        }
        catch (Exception cleanupEx)
        {
            _logger.LogWarning(cleanupEx, "Outbox cleanup failed");
        }
    }
}
