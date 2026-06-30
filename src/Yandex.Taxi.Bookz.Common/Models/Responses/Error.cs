namespace Yandex.Taxi.Bookz.Common.Models.Responses;

public sealed record Error(
    string Code,
    string? Message = null,
    IReadOnlyDictionary<string, object>? Metadata = null);
