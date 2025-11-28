using Div.Common.Infrastructure;
using Div.Common.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Common.HealthChecks;

/// <summary>
/// Health check for Outbox pattern.
/// Monitors the number of pending messages in the outbox.
/// - Healthy: Pending messages below degraded threshold
/// - Degraded: Pending messages between degraded and unhealthy threshold
/// - Unhealthy: Pending messages exceed unhealthy threshold or database unreachable
/// </summary>
public class OutboxHealthCheck : IHealthCheck
{
    private readonly IOutboxDbContext _dbContext;
    private readonly ILogger<OutboxHealthCheck> _logger;
    private readonly DiagnosticSettings _settings;

    public OutboxHealthCheck(
        IOutboxDbContext dbContext,
        ILogger<OutboxHealthCheck> logger,
        IOptions<DiagnosticSettings> settings)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _settings = settings?.Value ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var pendingCount = await _dbContext.OutboxMessages
                .Where(m => m.ProcessedAt == null)
                .CountAsync(cancellationToken);

            var dlqCount = await _dbContext.DeadLetterMessages
                .Where(m => !m.IsReprocessed)
                .CountAsync(cancellationToken);

            var data = new Dictionary<string, object>
            {
                { "pending_messages", pendingCount },
                { "dlq_messages", dlqCount },
                { "degraded_threshold", _settings.HealthChecks.OutboxDegradedThreshold },
                { "unhealthy_threshold", _settings.HealthChecks.OutboxUnhealthyThreshold }
            };

            if (pendingCount >= _settings.HealthChecks.OutboxUnhealthyThreshold)
            {
                _logger.LogWarning(
                    "Outbox is unhealthy: {PendingCount} pending messages (threshold: {Threshold})",
                    pendingCount,
                    _settings.HealthChecks.OutboxUnhealthyThreshold);

                return HealthCheckResult.Unhealthy(
                    $"Too many pending messages in outbox: {pendingCount} (threshold: {_settings.HealthChecks.OutboxUnhealthyThreshold})",
                    data: data);
            }

            if (pendingCount >= _settings.HealthChecks.OutboxDegradedThreshold)
            {
                _logger.LogWarning(
                    "Outbox is degraded: {PendingCount} pending messages (threshold: {Threshold})",
                    pendingCount,
                    _settings.HealthChecks.OutboxDegradedThreshold);

                return HealthCheckResult.Degraded(
                    $"Outbox has elevated pending messages: {pendingCount} (threshold: {_settings.HealthChecks.OutboxDegradedThreshold})",
                    data: data);
            }

            return HealthCheckResult.Healthy(
                $"Outbox is healthy: {pendingCount} pending messages, {dlqCount} DLQ messages",
                data: data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check outbox health");

            return HealthCheckResult.Unhealthy(
                "Failed to query outbox database",
                exception: ex);
        }
    }
}
