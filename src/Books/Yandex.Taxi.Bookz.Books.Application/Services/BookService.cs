using Microsoft.Extensions.Logging;
using Yandex.Taxi.Bookz.Books.Application.Models;
using Yandex.Taxi.Bookz.Books.Domain.Entities;
using Yandex.Taxi.Bookz.Books.Domain.Exceptions;
using Yandex.Taxi.Bookz.Books.Domain.Interfaces;
using Yandex.Taxi.Bookz.Common.Infrastructure;
using Yandex.Taxi.Bookz.Common.Models.Responses;

namespace Yandex.Taxi.Bookz.Books.Application.Services;

/// <summary>
/// Orchestrates the book library use cases. Every operation is scoped to the owner
/// (<c>ownerId</c>) so a user can only ever see or touch their own books.
/// </summary>
public sealed class BookService(
    IBookRepository bookRepository,
    IBookStorage bookStorage,
    IDateTimeProvider dateTimeProvider,
    ILogger<BookService> logger)
{
    private const long MaxUploadSizeBytes = 200 * 1024 * 1024; // 200 MB

    private static readonly Dictionary<string, string> ExtensionToContentType = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".epub"] = "application/epub+zip",
        [".fb2"] = "application/x-fictionbook+xml",
        [".txt"] = "text/plain",
        [".djvu"] = "image/vnd.djvu",
        [".mobi"] = "application/x-mobipocket-ebook",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    };

    public async Task<ApiResponse<BookDto>> UploadBookAsync(
        Stream fileStream,
        string fileName,
        string? contentType,
        string title,
        string author,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateUpload(fileStream, fileName, title, out var safeFileName, out var resolvedContentType);
        if (validationError is not null)
        {
            return validationError;
        }

        var book = new BookEntity
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Title = title.Trim(),
            Author = string.IsNullOrWhiteSpace(author) ? "Неизвестный автор" : author.Trim(),
            FileName = safeFileName!,
            StoredName = $"{ownerId:N}/{Guid.NewGuid():N}_{safeFileName}",
            ContentType = string.IsNullOrWhiteSpace(contentType) ? resolvedContentType! : contentType!,
            Size = fileStream.Length,
            CreatedAt = dateTimeProvider.UtcNowOffset
        };

        var uploadedToStorage = false;
        try
        {
            await bookStorage.UploadAsync(fileStream, book.StoredName, book.ContentType, cancellationToken);
            uploadedToStorage = true;

            await bookRepository.AddAsync(book, cancellationToken);

            logger.LogInformation("User {OwnerId} uploaded book {BookId} ({Title})", ownerId, book.Id, book.Title);
            return ApiResponse<BookDto>.Ok(MapToDto(book));
        }
        catch (Exception ex)
        {
            if (uploadedToStorage)
            {
                await TryDeleteFromStorageAsync(book.StoredName, cancellationToken);
            }

            if (ex is StorageException storageEx)
            {
                logger.LogError(storageEx, "Storage error uploading book {Title}", title);
                return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.StorageError));
            }

            logger.LogError(ex, "Unexpected error uploading book {Title}", title);
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.UploadError));
        }
    }

    public async Task<ApiResponse<IEnumerable<BookDto>>> GetBooksAsync(Guid ownerId, CancellationToken cancellationToken = default)
    {
        try
        {
            var books = await bookRepository.GetByOwnerAsync(ownerId, cancellationToken);
            return ApiResponse<IEnumerable<BookDto>>.Ok(books.Select(MapToDto));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error listing books for owner {OwnerId}", ownerId);
            return ApiResponse<IEnumerable<BookDto>>.Fail(new ErrorResponse(BookErrorCodes.DownloadError));
        }
    }

    public async Task<ApiResponse<BookDto>> GetBookAsync(Guid bookId, Guid ownerId, CancellationToken cancellationToken = default)
    {
        var book = await GetOwnedBookAsync(bookId, ownerId, cancellationToken);
        return book is null
            ? ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.NotFound))
            : ApiResponse<BookDto>.Ok(MapToDto(book));
    }

    public async Task<ApiResponse<DownloadResult>> DownloadBookAsync(Guid bookId, Guid ownerId, CancellationToken cancellationToken = default)
    {
        try
        {
            var book = await GetOwnedBookAsync(bookId, ownerId, cancellationToken);
            if (book is null)
            {
                return ApiResponse<DownloadResult>.Fail(new ErrorResponse(BookErrorCodes.NotFound));
            }

            var stream = await bookStorage.DownloadAsync(book.StoredName, cancellationToken);
            return ApiResponse<DownloadResult>.Ok(new DownloadResult(stream, MapToDto(book)));
        }
        catch (StorageException ex)
        {
            logger.LogError(ex, "Storage error downloading book {BookId}", bookId);
            return ApiResponse<DownloadResult>.Fail(new ErrorResponse(BookErrorCodes.StorageError));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error downloading book {BookId}", bookId);
            return ApiResponse<DownloadResult>.Fail(new ErrorResponse(BookErrorCodes.DownloadError));
        }
    }

    public async Task<ApiResponse<BookDto>> UpdateBookAsync(
        Guid bookId,
        Guid ownerId,
        string title,
        string author,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidMetadata));
        }

        try
        {
            var book = await GetOwnedBookAsync(bookId, ownerId, cancellationToken);
            if (book is null)
            {
                return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.NotFound));
            }

            book.Title = title.Trim();
            book.Author = string.IsNullOrWhiteSpace(author) ? "Неизвестный автор" : author.Trim();
            await bookRepository.UpdateAsync(book, cancellationToken);

            return ApiResponse<BookDto>.Ok(MapToDto(book));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating book {BookId}", bookId);
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.UpdateError));
        }
    }

    public async Task<ApiResponse> DeleteBookAsync(Guid bookId, Guid ownerId, CancellationToken cancellationToken = default)
    {
        try
        {
            var book = await GetOwnedBookAsync(bookId, ownerId, cancellationToken);
            if (book is null)
            {
                return ApiResponse.Fail(new ErrorResponse(BookErrorCodes.NotFound));
            }

            await bookRepository.DeleteAsync(book, cancellationToken);

            try
            {
                await bookStorage.DeleteAsync(book.StoredName, cancellationToken);
            }
            catch (Exception storageEx)
            {
                // The metadata row is already gone; log and report storage cleanup failure.
                logger.LogError(storageEx, "Book {BookId} removed from DB but storage delete failed", bookId);
                return ApiResponse.Fail(new ErrorResponse(BookErrorCodes.StorageError));
            }

            logger.LogInformation("User {OwnerId} deleted book {BookId}", ownerId, bookId);
            return ApiResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting book {BookId}", bookId);
            return ApiResponse.Fail(new ErrorResponse(BookErrorCodes.DeleteError));
        }
    }

    private async Task<BookEntity?> GetOwnedBookAsync(Guid bookId, Guid ownerId, CancellationToken cancellationToken)
    {
        var book = await bookRepository.GetByIdAsync(bookId, cancellationToken);
        return book is not null && book.OwnerId == ownerId ? book : null;
    }

    private async Task TryDeleteFromStorageAsync(string storedName, CancellationToken cancellationToken)
    {
        try
        {
            await bookStorage.DeleteAsync(storedName, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to roll back stored object {StoredName} after an error", storedName);
        }
    }

    private static BookDto MapToDto(BookEntity book) => new(
        book.Id,
        book.Title,
        book.Author,
        book.FileName,
        book.ContentType,
        book.Size,
        book.CreatedAt);

    private static ApiResponse<BookDto>? ValidateUpload(
        Stream fileStream,
        string fileName,
        string title,
        out string? safeFileName,
        out string? resolvedContentType)
    {
        safeFileName = null;
        resolvedContentType = null;

        if (fileStream.Length is 0 or > MaxUploadSizeBytes)
        {
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidFile));
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidMetadata));
        }

        safeFileName = SanitizeFileName(fileName);
        if (string.IsNullOrWhiteSpace(safeFileName))
        {
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidFileName));
        }

        var extension = Path.GetExtension(safeFileName);
        if (string.IsNullOrWhiteSpace(extension) || !ExtensionToContentType.TryGetValue(extension, out var contentType))
        {
            return ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidFile));
        }

        resolvedContentType = contentType;
        return null;
    }

    private static string? SanitizeFileName(string fileName)
    {
        var trimmed = Path.GetFileName(fileName)?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return null;
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        var cleaned = new string(trimmed.Select(ch => invalidChars.Contains(ch) ? '_' : ch).ToArray());

        return cleaned.Length > 255 ? cleaned[..255] : cleaned;
    }
}
