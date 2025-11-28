using Div.Common.Diagnostics;
using Div.Common.Infrastructure;
using Div.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Div.Common.Services.DeadLetter;

public sealed class DeadLetterService : IDeadLetterService
{
    private readonly IOutboxDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ILogger<DeadLetterService> _logger;

    public DeadLetterService(
        IOutboxDbContext context,
        IDateTimeProvider dateTimeProvider,
        ILogger<DeadLetterService> logger)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
        _logger = logger;
    }

    public async Task<Guid> MoveToDeadLetterQueueAsync(OutboxMessage message, Exception? exception = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        using (var activity = CommonDiagnostics.ActivitySource.StartActivity("DeadLetterService.MoveToDlq"))
        {
            activity?.SetTag(CommonDiagnostics.TagMessageId, message.Id);
            activity?.SetTag(CommonDiagnostics.TagTopic, message.Topic);
            activity?.SetTag(CommonDiagnostics.TagRetryCount, message.RetryCount);

            var deadLetterMessage = new DeadLetterMessage
            {
                Id = Guid.NewGuid(),
                OriginalMessageId = message.Id,
                Topic = message.Topic,
                MessageType = message.MessageType,
                Payload = message.Payload,
                OriginalCreatedAt = message.CreatedAt,
                MovedToDlqAt = _dateTimeProvider.UtcNow,
                TotalRetryCount = message.RetryCount,
                LastError = message.LastError ?? exception?.Message ?? "Unknown error",
                ErrorStackTrace = exception?.StackTrace ?? exception?.ToString(),
                IsReprocessed = false
            };

            _context.DeadLetterMessages.Add(deadLetterMessage);
            await _context.SaveChangesAsync(cancellationToken);

            CommonDiagnostics.DlqMessagesAdded.Add(1, new KeyValuePair<string, object?>(CommonDiagnostics.TagTopic, message.Topic));

            var dlqCount = await _context.DeadLetterMessages.Where(m => !m.IsReprocessed).CountAsync(cancellationToken);
            CommonDiagnostics.SetDlqMessageCount(dlqCount);

            activity?.SetTag("dlq_message_id", deadLetterMessage.Id);

            _logger.LogWarning(
                "Outbox message {MessageId} moved to DLQ as {DlqId} after {RetryCount} retries. Topic: {Topic}, Error: {Error}",
                message.Id, deadLetterMessage.Id, message.RetryCount, message.Topic, message.LastError);

            return deadLetterMessage.Id;
        }
    }

    public async Task<List<DeadLetterMessage>> GetDeadLetterMessagesAsync(string? topic = null, CancellationToken cancellationToken = default)
    {
        var query = _context.DeadLetterMessages.AsQueryable();

        if (!string.IsNullOrWhiteSpace(topic))
        {
            query = query.Where(m => m.Topic == topic);
        }

        return await query
            .OrderByDescending(m => m.MovedToDlqAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<DeadLetterMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.DeadLetterMessages
            .FirstOrDefaultAsync(m => m.Id == id, cancellationToken);
    }

    public async Task<Guid> ReprocessAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using (var activity = CommonDiagnostics.ActivitySource.StartActivity("DeadLetterService.Reprocess"))
        {
            activity?.SetTag("dlq_message_id", id);

            var deadLetterMessage = await GetByIdAsync(id, cancellationToken);

            if (deadLetterMessage is null)
            {
                throw new InvalidOperationException($"Dead letter message with ID {id} not found.");
            }

            activity?.SetTag(CommonDiagnostics.TagTopic, deadLetterMessage.Topic);

            if (deadLetterMessage.IsReprocessed)
            {
                _logger.LogWarning(
                    "Dead letter message {DlqId} has already been reprocessed at {ReprocessedAt}",
                    id, deadLetterMessage.ReprocessedAt);
            }

            var newOutboxMessage = new OutboxMessage
            {
                Id = Guid.NewGuid(),
                Topic = deadLetterMessage.Topic,
                MessageType = deadLetterMessage.MessageType,
                Payload = deadLetterMessage.Payload,
                CreatedAt = _dateTimeProvider.UtcNow,
                IsProcessed = false,
                RetryCount = 0,
                NextRetryAt = null
            };

            _context.OutboxMessages.Add(newOutboxMessage);

            deadLetterMessage.IsReprocessed = true;
            deadLetterMessage.ReprocessedAt = _dateTimeProvider.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);

            CommonDiagnostics.DlqMessagesReprocessed.Add(1, new KeyValuePair<string, object?>(CommonDiagnostics.TagTopic, deadLetterMessage.Topic));

            var dlqCount = await _context.DeadLetterMessages.Where(m => !m.IsReprocessed).CountAsync(cancellationToken);
            CommonDiagnostics.SetDlqMessageCount(dlqCount);

            activity?.SetTag(CommonDiagnostics.TagMessageId, newOutboxMessage.Id);

            _logger.LogInformation(
                "Dead letter message {DlqId} reprocessed as new outbox message {MessageId}",
                id, newOutboxMessage.Id);

            return newOutboxMessage.Id;
        }
    }

    public async Task AddAdminNotesAsync(Guid id, string notes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notes);

        var deadLetterMessage = await GetByIdAsync(id, cancellationToken);

        if (deadLetterMessage is null)
        {
            throw new InvalidOperationException($"Dead letter message with ID {id} not found.");
        }

        deadLetterMessage.AdminNotes = notes;
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Admin notes added to dead letter message {DlqId}",
            id);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var deadLetterMessage = await GetByIdAsync(id, cancellationToken);

        if (deadLetterMessage is null)
        {
            throw new InvalidOperationException($"Dead letter message with ID {id} not found.");
        }

        _context.DeadLetterMessages.Remove(deadLetterMessage);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Dead letter message {DlqId} deleted",
            id);
    }
}
