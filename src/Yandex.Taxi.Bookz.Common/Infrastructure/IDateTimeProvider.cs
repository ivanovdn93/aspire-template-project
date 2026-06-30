namespace Yandex.Taxi.Bookz.Common.Infrastructure;

/// <summary>
/// Provides an abstraction over retrieving the current time to make business logic deterministic and testable.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>
    /// Gets the current UTC date and time.
    /// </summary>
    DateTime UtcNow { get; }

    /// <summary>
    /// Gets the current date in UTC at the start of the day (00:00:00).
    /// </summary>
    DateTime UtcToday { get; }

    /// <summary>
    /// Gets the current UTC time as a <see cref="DateTimeOffset"/>.
    /// </summary>
    DateTimeOffset UtcNowOffset { get; }
}
