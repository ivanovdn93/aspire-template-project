namespace Div.Common.Infrastructure;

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

    /// <summary>
    /// Gets the current Unix timestamp in seconds (UTC-based).
    /// </summary>
    long UnixTimeSeconds { get; }

    /// <summary>
    /// Gets the current Unix timestamp in milliseconds (UTC-based).
    /// </summary>
    long UnixTimeMilliseconds { get; }

    /// <summary>
    /// Converts Unix timestamp (seconds) to UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="unixTimeSeconds">Unix timestamp in seconds since epoch.</param>
    /// <returns>UTC <see cref="DateTimeOffset"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If timestamp is invalid (before 1970 or too far in future).</exception>
    DateTimeOffset FromUnixTimeSeconds(long unixTimeSeconds);

    /// <summary>
    /// Converts Unix timestamp (milliseconds) to UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="unixTimeMilliseconds">Unix timestamp in milliseconds since epoch.</param>
    /// <returns>UTC <see cref="DateTimeOffset"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">If timestamp is invalid.</exception>
    DateTimeOffset FromUnixTimeMilliseconds(long unixTimeMilliseconds);

    /// <summary>
    /// Converts a UTC <see cref="DateTimeOffset"/> to Unix timestamp in seconds.
    /// </summary>
    /// <param name="dateTimeOffset">UTC timestamp to convert.</param>
    /// <returns>Unix timestamp in seconds.</returns>
    long ToUnixTimeSeconds(DateTimeOffset dateTimeOffset);

    /// <summary>
    /// Converts a UTC <see cref="DateTimeOffset"/> to Unix timestamp in milliseconds.
    /// </summary>
    /// <param name="dateTimeOffset">UTC timestamp to convert.</param>
    /// <returns>Unix timestamp in milliseconds.</returns>
    long ToUnixTimeMilliseconds(DateTimeOffset dateTimeOffset);
}
