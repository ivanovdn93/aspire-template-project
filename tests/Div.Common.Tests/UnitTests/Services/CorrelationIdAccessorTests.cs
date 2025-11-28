using System.Diagnostics;
using Div.Common.Middleware;
using Div.Common.Services.CorrelationId;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace Div.Common.Tests.UnitTests.Services;

public class CorrelationIdAccessorTests
{
    [Fact]
    public void GetCorrelationId_WhenResponseHeaderPresent_ShouldReturnHeaderValue()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Response.Headers[CorrelationIdMiddleware.CorrelationIdHeaderName] = "header-id";
        var accessor = new CorrelationIdAccessor(new HttpContextAccessor { HttpContext = context });

        // Act
        var result = accessor.GetCorrelationId();

        // Assert
        result.Should().Be("header-id");
    }

    [Fact]
    public void GetCorrelationId_WhenActivityContainsCorrelationTag_ShouldReturnTagValue()
    {
        // Arrange
        var contextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var accessor = new CorrelationIdAccessor(contextAccessor);

        using (var activity = new Activity("correlation-test"))
        {
            activity.Start();
            activity.SetTag("correlation.id", "activity-tag");

            // Act
            var result = accessor.GetCorrelationId();

            // Assert
            result.Should().Be("activity-tag");
            activity.Stop();
        }
    }

    [Fact]
    public void GetCorrelationId_WhenActivityHasTraceId_ShouldReturnTraceId()
    {
        // Arrange
        var contextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var accessor = new CorrelationIdAccessor(contextAccessor);

        using (var activity = new Activity("trace-test"))
        {
            activity.Start();

            // Act
            var result = accessor.GetCorrelationId();

            // Assert
            result.Should().Be(activity.TraceId.ToString());
            activity.Stop();
        }
    }

    [Fact]
    public void GetCorrelationId_WhenContextAndActivityMissing_ShouldReturnNull()
    {
        // Arrange
        var accessor = new CorrelationIdAccessor(new HttpContextAccessor());

        // Act
        var result = accessor.GetCorrelationId();

        // Assert
        result.Should().BeNull();
    }
}

