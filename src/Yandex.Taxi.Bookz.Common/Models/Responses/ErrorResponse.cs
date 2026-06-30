namespace Yandex.Taxi.Bookz.Common.Models.Responses;

/// <summary>
/// Error response containing a machine-readable code and an optional human-readable message.
/// </summary>
public sealed record ErrorResponse(string ErrorCode, string? Message = null);
