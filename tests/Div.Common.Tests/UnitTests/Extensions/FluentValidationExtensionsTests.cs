using Div.Common.Extensions;
using FluentAssertions;
using FluentValidation.Results;

namespace Div.Common.Tests.UnitTests.Extensions;

public class FluentValidationExtensionsTests
{
    [Fact]
    public void ConvertToError_WithFailures_ShouldCreateValidationErrorWithoutMessage()
    {
        // Arrange
        var validationResult = new ValidationResult(new[]
        {
            new ValidationFailure("Email", "Email is invalid"),
            new ValidationFailure("Email", "Email is required"),
            new ValidationFailure("Password", "Password is too short")
        });

        // Act
        var error = validationResult.ConvertToError();

        // Assert
        error.Code.Should().Be("VALIDATION_ERROR");
        error.Message.Should().BeNull();
        error.Metadata.Should().NotBeNull();

        error.Metadata!.Should().ContainKey("Email");
        error.Metadata.Should().ContainKey("Password");

        var emailErrors = error.Metadata["Email"].Should().BeOfType<string[]>().Subject;
        emailErrors.Should().Contain(new[] { "Email is invalid", "Email is required" });

        var passwordErrors = error.Metadata["Password"].Should().BeOfType<string[]>().Subject;
        passwordErrors.Should().ContainSingle().Which.Should().Be("Password is too short");
    }

    [Fact]
    public void ConvertToError_WithValidResult_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var validResult = new ValidationResult();

        // Act
        var act = () => validResult.ConvertToError();

        // Assert
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Cannot convert successful validation result to error");
    }
}
