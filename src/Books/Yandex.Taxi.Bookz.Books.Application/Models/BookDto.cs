namespace Yandex.Taxi.Bookz.Books.Application.Models;

/// <summary>Metadata about a book returned to API clients.</summary>
public sealed record BookDto(
    Guid Id,
    string Title,
    string Author,
    string FileName,
    string ContentType,
    long Size,
    DateTimeOffset CreatedAt);
