using Div.Common.Localization;
using Div.Common.Resources;
using FluentAssertions;
using Microsoft.Extensions.Localization;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.Localization;

public class LocalizationServiceTests
{
    private readonly IStringLocalizer<SharedResources> _localizer;
    private readonly LocalizationService _service;

    public LocalizationServiceTests()
    {
        _localizer = Substitute.For<IStringLocalizer<SharedResources>>();
        _service = new LocalizationService(_localizer);
    }

    [Fact]
    public void GetErrorMessage_WithExistingKey_ShouldReturnLocalizedString()
    {
        // Arrange
        var errorCode = "VALIDATION_ERROR";
        var localizedValue = "Validation failed";
        var localizedString = new LocalizedString(errorCode, localizedValue, resourceNotFound: false);
        _localizer[errorCode].Returns(localizedString);

        // Act
        var result = _service.GetErrorMessage(errorCode);

        // Assert
        result.Should().Be(localizedValue);
    }

    [Fact]
    public void GetErrorMessage_WithNonExistingKey_ShouldReturnErrorCode()
    {
        // Arrange
        var errorCode = "UNKNOWN_ERROR";
        var localizedString = new LocalizedString(errorCode, errorCode, resourceNotFound: true);
        _localizer[errorCode].Returns(localizedString);

        // Act
        var result = _service.GetErrorMessage(errorCode);

        // Assert
        result.Should().Be(errorCode);
    }

    [Fact]
    public void GetErrorMessage_WithArguments_ShouldReturnFormattedString()
    {
        // Arrange
        var errorCode = "VALIDATION_ERROR_WITH_FIELD";
        var args = new object[] { "Email" };
        var localizedValue = "Validation failed for field: Email";
        var localizedString = new LocalizedString(errorCode, localizedValue, resourceNotFound: false);
        _localizer[errorCode, args].Returns(localizedString);

        // Act
        var result = _service.GetErrorMessage(errorCode, args);

        // Assert
        result.Should().Be(localizedValue);
    }

    [Fact]
    public void GetErrorMessage_WithArgumentsButResourceNotFound_ShouldReturnErrorCode()
    {
        // Arrange
        var errorCode = "UNKNOWN_ERROR";
        var args = new object[] { "test" };
        var localizedString = new LocalizedString(errorCode, errorCode, resourceNotFound: true);
        _localizer[errorCode, args].Returns(localizedString);

        // Act
        var result = _service.GetErrorMessage(errorCode, args);

        // Assert
        result.Should().Be(errorCode);
    }

    [Fact]
    public void GetString_WithExistingKey_ShouldReturnLocalizedString()
    {
        // Arrange
        var key = "WELCOME_MESSAGE";
        var localizedValue = "Welcome to the application";
        var localizedString = new LocalizedString(key, localizedValue, resourceNotFound: false);
        _localizer[key].Returns(localizedString);

        // Act
        var result = _service.GetString(key);

        // Assert
        result.Should().Be(localizedValue);
    }

    [Fact]
    public void GetString_WithNonExistingKey_ShouldReturnKey()
    {
        // Arrange
        var key = "UNKNOWN_KEY";
        var localizedString = new LocalizedString(key, key, resourceNotFound: true);
        _localizer[key].Returns(localizedString);

        // Act
        var result = _service.GetString(key);

        // Assert
        result.Should().Be(key);
    }

    [Fact]
    public void GetString_WithArguments_ShouldReturnFormattedString()
    {
        // Arrange
        var key = "GREETING";
        var args = new object[] { "John" };
        var localizedValue = "Hello, John!";
        var localizedString = new LocalizedString(key, localizedValue, resourceNotFound: false);
        _localizer[key, args].Returns(localizedString);

        // Act
        var result = _service.GetString(key, args);

        // Assert
        result.Should().Be(localizedValue);
    }

    [Fact]
    public void GetCurrentCulture_ShouldReturnCurrentCultureName()
    {
        // Act
        var result = _service.GetCurrentCulture();

        // Assert
        result.Should().NotBeNullOrEmpty();
        result.Should().MatchRegex(@"^[a-z]{2}(-[A-Z]{2})?$"); // e.g., "en" or "en-US"
    }

    [Fact]
    public void GetErrorMessage_WithMultipleArguments_ShouldFormatCorrectly()
    {
        // Arrange
        var errorCode = "FIELD_RANGE_ERROR";
        var args = new object[] { "Age", 18, 100 };
        var localizedValue = "Field Age must be between 18 and 100";
        var localizedString = new LocalizedString(errorCode, localizedValue, resourceNotFound: false);
        _localizer[errorCode, args].Returns(localizedString);

        // Act
        var result = _service.GetErrorMessage(errorCode, args);

        // Assert
        result.Should().Be(localizedValue);
    }

    [Fact]
    public void GetString_CalledMultipleTimesWithSameKey_ShouldReturnConsistentResults()
    {
        // Arrange
        var key = "TEST_KEY";
        var localizedValue = "Test Value";
        var localizedString = new LocalizedString(key, localizedValue, resourceNotFound: false);
        _localizer[key].Returns(localizedString);

        // Act
        var result1 = _service.GetString(key);
        var result2 = _service.GetString(key);
        var result3 = _service.GetString(key);

        // Assert
        result1.Should().Be(localizedValue);
        result2.Should().Be(localizedValue);
        result3.Should().Be(localizedValue);
    }
}
