namespace Div.Common.Models.Responses;

/// <summary>
/// Error response containing a code for localization.
/// Message is automatically localized based on ErrorCode and current culture.
/// </summary>
public sealed record ErrorResponse(string ErrorCode, string? Message = null);