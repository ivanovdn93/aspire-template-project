using Div.Common.Infrastructure;
using FluentAssertions;
using Xunit;

namespace Div.Common.Tests.UnitTests.Infrastructure;

public class DateTimeProviderTests
{
    [Fact]
    public void UtcNow_ShouldReturnUtcTime()
    {
        // Arrange
        var provider = new DateTimeProvider();
        var before = DateTime.UtcNow;

        // Act
        var result = provider.UtcNow;
        var after = DateTime.UtcNow;

        // Assert
        result.Kind.Should().Be(DateTimeKind.Utc);
        result.Should().BeOnOrAfter(before);
        result.Should().BeOnOrBefore(after);
    }

    [Fact]
    public void UtcNow_CalledMultipleTimes_ShouldReturnIncreasingValues()
    {
        // Arrange
        var provider = new DateTimeProvider();

        // Act
        var time1 = provider.UtcNow;
        Thread.Sleep(10); // Small delay to ensure time difference
        var time2 = provider.UtcNow;

        // Assert
        time2.Should().BeOnOrAfter(time1);
    }

    [Fact]
    public void UtcNow_ShouldNotReturnLocalTime()
    {
        // Arrange
        var provider = new DateTimeProvider();

        // Act
        var result = provider.UtcNow;

        // Assert
        result.Kind.Should().NotBe(DateTimeKind.Local);
    }
}
