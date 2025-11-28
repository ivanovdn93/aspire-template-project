namespace Div.Common.Services.CorrelationId;

/// <summary>
/// Provides access to the current request's correlation ID.
/// </summary>
public interface ICorrelationIdAccessor
{
    string? GetCorrelationId();
}
