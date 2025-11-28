using System.Text.Json;
using Div.Common.Localization;
using Div.Common.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.Middleware;

public class ErrorLocalizationMiddlewareTests
{
    private readonly ILogger<ErrorLocalizationMiddleware> _logger = Substitute.For<ILogger<ErrorLocalizationMiddleware>>();

    [Fact]
    public async Task InvokeAsync_WithErrorResponse_ShouldLocalizeMessage()
    {
        // Arrange
        var context = CreateHttpContext();
        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetErrorMessage("USER_NOT_FOUND").Returns("User not found");

        var responsePayload = JsonSerializer.Serialize(new
        {
            success = false,
            error = new
            {
                code = "USER_NOT_FOUND"
            }
        });

        var middleware = new ErrorLocalizationMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                ctx.Response.ContentType = "application/json";
                return ctx.Response.WriteAsync(responsePayload);
            },
            _logger);

        // Act
        await middleware.InvokeAsync(context, localizationService);

        // Assert
        var body = await ReadResponseBodyAsync(context);
        using var document = JsonDocument.Parse(body);
        var errorElement = document.RootElement.GetProperty("error");
        errorElement.GetProperty("message").GetString().Should().Be("User not found");
        localizationService.Received(1).GetErrorMessage("USER_NOT_FOUND");
    }

    [Fact]
    public async Task InvokeAsync_WithExistingMessage_ShouldPreserveOriginalText()
    {
        // Arrange
        var context = CreateHttpContext();
        var localizationService = Substitute.For<ILocalizationService>();

        var responsePayload = JsonSerializer.Serialize(new
        {
            success = false,
            error = new
            {
                code = "VALIDATION_ERROR",
                message = "Detailed explanation"
            }
        });

        var middleware = new ErrorLocalizationMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                ctx.Response.ContentType = "application/json";
                return ctx.Response.WriteAsync(responsePayload);
            },
            _logger);

        // Act
        await middleware.InvokeAsync(context, localizationService);

        // Assert
        var body = await ReadResponseBodyAsync(context);
        using var document = JsonDocument.Parse(body);
        var errorElement = document.RootElement.GetProperty("error");
        errorElement.GetProperty("message").GetString().Should().Be("Detailed explanation");
        localizationService.DidNotReceive().GetErrorMessage(Arg.Any<string>());
    }

    [Fact]
    public async Task InvokeAsync_WhenNextThrows_ShouldReturnLocalizedErrorResponse()
    {
        // Arrange
        var context = CreateHttpContext();
        var localizationService = Substitute.For<ILocalizationService>();
        localizationService.GetErrorMessage("INVALID_OPERATION").Returns("Operation is unavailable");

        var middleware = new ErrorLocalizationMiddleware(
            ctx => throw new InvalidOperationException("Broken"),
            _logger);

        // Act
        await middleware.InvokeAsync(context, localizationService);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        context.Response.ContentType.Should().Be("application/json");
        localizationService.Received(1).GetErrorMessage("INVALID_OPERATION");
    }

    [Fact]
    public async Task InvokeAsync_WithNonJsonResponse_ShouldLeaveBodyUnchanged()
    {
        // Arrange
        var context = CreateHttpContext();
        var localizationService = Substitute.For<ILocalizationService>();

        var middleware = new ErrorLocalizationMiddleware(
            ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
                ctx.Response.ContentType = "text/plain";
                return ctx.Response.WriteAsync("raw-text-error");
            },
            _logger);

        // Act
        await middleware.InvokeAsync(context, localizationService);

        // Assert
        var body = await ReadResponseBodyAsync(context);
        body.Should().Be("raw-text-error");
        localizationService.DidNotReceive().GetErrorMessage(Arg.Any<string>());
    }

    private static DefaultHttpContext CreateHttpContext()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<string> ReadResponseBodyAsync(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body, leaveOpen: true);
        var result = await reader.ReadToEndAsync();
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        return result;
    }
}
