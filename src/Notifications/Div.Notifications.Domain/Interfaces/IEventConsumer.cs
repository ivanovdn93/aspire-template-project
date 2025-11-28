namespace Div.Notifications.Domain.Interfaces;

public interface IEventConsumer
{
    void Subscribe(string topic);
    Task ConsumeAsync(CancellationToken cancellationToken);
}