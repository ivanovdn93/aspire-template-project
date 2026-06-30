namespace Yandex.Taxi.Bookz.Common.Infrastructure;

/// <summary>
/// Production implementation of <see cref="IDateTimeProvider"/> that uses <see cref="TimeProvider"/> for clock access.
/// Thread-safe and suitable for singleton registration in the DI container.
/// </summary>
public sealed class DateTimeProvider : IDateTimeProvider
{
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
}
