using System.Collections.Generic;

namespace Div.Common.Models.Responses;

public sealed record Error(
    string Code,
    string? Message = null,
    IReadOnlyDictionary<string, object>? Metadata = null);
