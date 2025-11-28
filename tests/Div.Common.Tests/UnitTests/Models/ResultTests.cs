using Div.Common.Models.Responses;
using FluentAssertions;
using Xunit;

namespace Div.Common.Tests.UnitTests.Models;

public class ResultTests
{
    [Fact]
    public void Success_ShouldCreateSuccessfulResult()
    {
        var result = Result.Success("value");

        result.IsSuccess.Should().BeTrue();
        result.Error.Should().BeNull();
        result.Value.Should().Be("value");
    }

    [Fact]
    public void Failure_ShouldExposeError()
    {
        var error = new Error("TEST");

        var result = Result.Failure<string>(error);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(error);
        result.Value.Should().BeNull();
    }

    [Fact]
    public void Failure_WithNullError_ShouldThrow()
    {
        var act = () => Result.Failure<int>(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
