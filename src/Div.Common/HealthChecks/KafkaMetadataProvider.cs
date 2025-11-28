using Confluent.Kafka;
using System.Linq;

namespace Div.Common.HealthChecks;

/// <summary>
/// Immutable metadata snapshot needed by KafkaHealthCheck.
/// </summary>
public sealed record KafkaClusterMetadata(IReadOnlyList<string> Brokers, int TopicCount)
{
    public int BrokerCount => Brokers.Count;
}

/// <summary>
/// Abstraction for retrieving cluster metadata. Helps mocking in tests.
/// </summary>
public interface IKafkaMetadataProvider
{
    KafkaClusterMetadata GetMetadata(AdminClientConfig config, int timeoutMs);
}

/// <summary>
/// Default provider that uses the Confluent admin client to fetch metadata.
/// </summary>
public sealed class KafkaMetadataProvider : IKafkaMetadataProvider
{
    private readonly IKafkaAdminClientFactory _adminClientFactory;

    public KafkaMetadataProvider(IKafkaAdminClientFactory adminClientFactory)
    {
        _adminClientFactory = adminClientFactory ?? throw new ArgumentNullException(nameof(adminClientFactory));
    }

    public KafkaClusterMetadata GetMetadata(AdminClientConfig config, int timeoutMs)
    {
        ArgumentNullException.ThrowIfNull(config);

        using var adminClient = _adminClientFactory.Create(config);

        var metadata = adminClient.GetMetadata(TimeSpan.FromMilliseconds(timeoutMs));
        var brokers = metadata?.Brokers?
            .Select(b => $"{b.Host}:{b.Port}")
            .ToArray() ?? Array.Empty<string>();

        var topicCount = metadata?.Topics?.Count ?? 0;

        return new KafkaClusterMetadata(brokers, topicCount);
    }
}
