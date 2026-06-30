namespace Yandex.Taxi.Bookz.Books.Application.Models;

/// <summary>The content stream of a book plus the metadata needed to build an HTTP file response.</summary>
public sealed record DownloadResult(Stream Stream, BookDto Book);
