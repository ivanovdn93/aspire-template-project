using Microsoft.AspNetCore.Http;
using System.Diagnostics;

namespace Div.Common.Services.CorrelationId;

public class CorrelationIdAccessor : ICorrelationIdAccessor
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public string? GetCorrelationId()
    {
        var httpContext = _httpContextAccessor.HttpContext;
        if (httpContext?.Response.Headers.TryGetValue(Middleware.CorrelationIdMiddleware.CorrelationIdHeaderName, 
                out var correlationId) == true)
        {
            return correlationId.ToString();
        }

        var activity = Activity.Current;
        if (activity != null)
        {
            var correlationIdTag = activity.GetTagItem("correlation.id");
            if (correlationIdTag != null)
            {
                return correlationIdTag.ToString();
            }

            if (activity.TraceId != default)
            {
                return activity.TraceId.ToString();
            }
        }

        return null;
    }
}
