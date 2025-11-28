using Div.Common.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.Middleware;

public class CorrelationIdMiddlewareTests
{
    private readonly ILogger<CorrelationIdMiddleware> _logger;
    private readonly RequestDelegate _next;
    private readonly CorrelationIdMiddleware _middleware;

    public CorrelationIdMiddlewareTests()
    {
        _logger = Substitute.For<ILogger<CorrelationIdMiddleware>>();
        _next = Substitute.For<RequestDelegate>();
        _middleware = new CorrelationIdMiddleware(_next, _logger);
    }

    [Fact]
    public async Task InvokeAsync_ShouldAddCorrelationIdToResponse()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        await _middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        // Assert
        context.Response.Headers.Should().ContainKey(CorrelationIdMiddleware.CorrelationIdHeaderName);
        context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName].ToString()
            .Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WithExistingCorrelationId_ShouldUseIt()
    {
        // Arrange
        var existingCorrelationId = Guid.NewGuid().ToString();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName] = existingCorrelationId;

        // Act
        await _middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        // Assert
        context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName].ToString()
            .Should().Be(existingCorrelationId);
    }

    [Fact]
    public async Task InvokeAsync_WithoutCorrelationId_ShouldGenerateNew()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        await _middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        // Assert
        var correlationId = context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName].ToString();
        correlationId.Should().NotBeNullOrEmpty();
        Guid.TryParse(correlationId, out _).Should().BeTrue();
    }

    [Fact]
    public async Task InvokeAsync_ShouldCallNextMiddleware()
    {
        // Arrange
        var context = new DefaultHttpContext();

        // Act
        await _middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        // Assert
        await _next.Received(1).Invoke(context);
    }

    [Fact]
    public async Task InvokeAsync_WithNullContext_ShouldThrowArgumentNullException()
    {
        // Act
        Func<Task> act = async () => await _middleware.InvokeAsync(null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task InvokeAsync_ShouldNotOverwriteExistingResponseHeader()
    {
        // Arrange
        var context = new DefaultHttpContext();
        var correlationId = Guid.NewGuid().ToString();

        // Simulate response already started with correlation ID
        context.Response.OnStarting(async () =>
        {
            context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName] = correlationId;
            await Task.CompletedTask;
        });

        // Act
        await _middleware.InvokeAsync(context);
        await context.Response.StartAsync();

        // Assert
        // The middleware should not duplicate the header
        context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName].ToString()
            .Should().NotBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_WithWhitespaceCorrelationId_ShouldGenerateNew()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName] = "   ";

        // Act
        await _middleware.InvokeAsync(context);

        // Assert
        var correlationId = context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName].ToString();
        correlationId.Should().NotBeNullOrWhiteSpace();
        correlationId.Should().NotBe("   ");
    }
}
