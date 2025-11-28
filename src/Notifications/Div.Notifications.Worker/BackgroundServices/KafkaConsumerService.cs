using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;

namespace Div.Notifications.Worker.BackgroundServices;

public sealed class KafkaConsumerService : BackgroundService
{
    private readonly ILogger<KafkaConsumerService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;

    private static readonly TimeSpan ServiceDelay = TimeSpan.FromSeconds(5);

    public KafkaConsumerService(IServiceScopeFactory scopeFactory, 
                                IConfiguration configuration, 
                                ILogger<KafkaConsumerService> logger)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(logger);

        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tasks = EventConsumerList.EventConsumerTypes
            .Select(consumerType => ProcessConsumerAsync(consumerType, stoppingToken))
            .ToArray();

        await Task.WhenAll(tasks);
    }

    private async Task ProcessConsumerAsync(Type consumerType, CancellationToken stoppingToken)
    {
        var topic = _configuration[$"Kafka:Consumers:{consumerType.Name}:Topic"];
        if (string.IsNullOrWhiteSpace(topic))
        {
            _logger.LogError("Kafka topic not configured for consumer {ConsumerType}", consumerType.Name);
            return;
        }

        using var consumerScope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["ConsumerType"] = consumerType.Name,
            ["Topic"] = topic
        });

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                if (scope.ServiceProvider.GetRequiredService(consumerType) is not IEventConsumer consumer)
                {
                    _logger.LogError("Resolved consumer does not implement IEventConsumer");
                    await Task.Delay(ServiceDelay, stoppingToken);
                    continue;
                }

                consumer.Subscribe(topic);
                _logger.LogInformation("Kafka consumer subscribed to topic");
                await consumer.ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in consumer, restarting after delay");
                try
                {
                    await Task.Delay(ServiceDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
