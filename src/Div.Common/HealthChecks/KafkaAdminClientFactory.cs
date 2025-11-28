using Confluent.Kafka;

namespace Div.Common.HealthChecks;

/// <summary>
/// Factory abstraction for creating Kafka admin clients. Allows KafkaHealthCheck
/// to be unit tested by injecting a fake factory.
/// </summary>
public interface IKafkaAdminClientFactory
{
    IAdminClient Create(AdminClientConfig config);
}

/// <summary>
/// Default implementation that uses Confluent.Kafka AdminClientBuilder.
/// </summary>
public sealed class KafkaAdminClientFactory : IKafkaAdminClientFactory
{
    public static IKafkaAdminClientFactory Instance { get; } = new KafkaAdminClientFactory();

    public IAdminClient Create(AdminClientConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return new AdminClientBuilder(config).Build();
    }
}

