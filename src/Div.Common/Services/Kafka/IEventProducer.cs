namespace Div.Common.Services.Kafka;

/// <summary>
/// Interface for producing events to a messaging system.
/// </summary>
public interface IEventProducer
{
    Task ProduceAsync(string topic, string message, CancellationToken cancellationToken = default);

    Task ProduceAsync(string topic, string message, string? key, CancellationToken cancellationToken = default);
}