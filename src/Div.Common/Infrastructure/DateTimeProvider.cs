namespace Div.Common.Infrastructure;

/// <summary>
/// Production implementation of <see cref="IDateTimeProvider"/> that uses <see cref="TimeProvider"/> for clock access.
/// For testing, provide a custom <see cref="TimeProvider"/> or mock <see cref="IDateTimeProvider"/>.
/// Thread-safe and suitable for singleton registration in DI container.
/// </summary>
public sealed class DateTimeProvider : IDateTimeProvider
{
    private static readonly DateTime MinValidDateTime = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime MaxValidDateTime = new(2100, 12, 31, 23, 59, 59, DateTimeKind.Utc);

    private readonly TimeProvider _timeProvider;

    public DateTimeProvider(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public DateTime UtcToday => UtcNow.Date;

    /// <inheritdoc />
    public DateTimeOffset UtcNowOffset => _timeProvider.GetUtcNow();

    /// <inheritdoc />
    public long UnixTimeSeconds => UtcNowOffset.ToUnixTimeSeconds();

    /// <inheritdoc />
    public long UnixTimeMilliseconds => UtcNowOffset.ToUnixTimeMilliseconds();

    /// <inheritdoc />
    public DateTimeOffset FromUnixTimeSeconds(long unixTimeSeconds)
        => CreateFromUnixTimestamp(unixTimeSeconds, DateTimeOffset.FromUnixTimeSeconds, nameof(unixTimeSeconds));

    /// <inheritdoc />
    public DateTimeOffset FromUnixTimeMilliseconds(long unixTimeMilliseconds)
        => CreateFromUnixTimestamp(unixTimeMilliseconds, DateTimeOffset.FromUnixTimeMilliseconds, nameof(unixTimeMilliseconds));

    /// <inheritdoc />
    public long ToUnixTimeSeconds(DateTimeOffset dateTimeOffset)
    {
        var utcValue = EnsureUtc(dateTimeOffset);
        ValidateDateTime(utcValue.UtcDateTime, nameof(dateTimeOffset));

        return utcValue.ToUnixTimeSeconds();
    }

    /// <inheritdoc />
    public long ToUnixTimeMilliseconds(DateTimeOffset dateTimeOffset)
    {
        var utcValue = EnsureUtc(dateTimeOffset);
        ValidateDateTime(utcValue.UtcDateTime, nameof(dateTimeOffset));

        return utcValue.ToUnixTimeMilliseconds();
    }

    private static DateTimeOffset EnsureUtc(DateTimeOffset dateTimeOffset)
        => dateTimeOffset.Offset == TimeSpan.Zero ? dateTimeOffset : dateTimeOffset.ToUniversalTime();

    private static DateTimeOffset CreateFromUnixTimestamp(
        long unixTime,
        Func<long, DateTimeOffset> factory,
        string parameterName)
    {
        try
        {
            var dateTimeOffset = factory(unixTime);
            ValidateDateTime(dateTimeOffset.UtcDateTime, parameterName);

            return dateTimeOffset;
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                unixTime,
                $"Invalid Unix timestamp: {unixTime}. Must be between {MinValidDateTime:O} and {MaxValidDateTime:O}.");
        }
    }

    /// <summary>
    /// Validates that DateTime is within acceptable range.
    /// Prevents data corruption from invalid timestamps.
    /// </summary>
    private static void ValidateDateTime(DateTime dateTime, string parameterName)
    {
        if (dateTime < MinValidDateTime || dateTime > MaxValidDateTime)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                dateTime,
                $"DateTime must be between {MinValidDateTime:O} and {MaxValidDateTime:O}.");
        }
    }
}
