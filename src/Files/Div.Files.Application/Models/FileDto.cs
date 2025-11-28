namespace Div.Files.Application.Models;

public record FileDto(
    Guid Id,
    string OriginalName,
    long Size,
    string MimeType,
    DateTimeOffset CreatedAt);