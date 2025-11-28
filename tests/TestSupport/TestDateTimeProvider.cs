using Div.Common.Infrastructure;

namespace Div.TestSupport;

public sealed class TestDateTimeProvider : IDateTimeProvider
{
    public TestDateTimeProvider(DateTimeOffset? now = null)
    {
        UtcNowOffset = now ?? new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    public DateTimeOffset UtcNowOffset { get; set; }

    public DateTime UtcNow => UtcNowOffset.UtcDateTime;

    public DateTime UtcToday => UtcNow.Date;

    public long UnixTimeSeconds => UtcNowOffset.ToUnixTimeSeconds();

    public long UnixTimeMilliseconds => UtcNowOffset.ToUnixTimeMilliseconds();

    public void Advance(TimeSpan delta) => UtcNowOffset = UtcNowOffset.Add(delta);

    public DateTimeOffset FromUnixTimeSeconds(long unixTimeSeconds) =>
        DateTimeOffset.FromUnixTimeSeconds(unixTimeSeconds);

    public DateTimeOffset FromUnixTimeMilliseconds(long unixTimeMilliseconds) =>
        DateTimeOffset.FromUnixTimeMilliseconds(unixTimeMilliseconds);

    public long ToUnixTimeSeconds(DateTimeOffset dateTimeOffset) =>
        dateTimeOffset.ToUnixTimeSeconds();

    public long ToUnixTimeMilliseconds(DateTimeOffset dateTimeOffset) =>
        dateTimeOffset.ToUnixTimeMilliseconds();
}
