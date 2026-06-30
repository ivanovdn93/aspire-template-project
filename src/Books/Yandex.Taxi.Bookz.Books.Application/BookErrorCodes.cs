namespace Yandex.Taxi.Bookz.Books.Application;

/// <summary>
/// Machine-readable error codes returned in <c>ErrorResponse.ErrorCode</c> for book operations.
/// </summary>
public static class BookErrorCodes
{
    public const string InvalidFile = "book.invalid_file";
    public const string InvalidFileName = "book.invalid_file_name";
    public const string InvalidMetadata = "book.invalid_metadata";
    public const string NotFound = "book.not_found";
    public const string StorageError = "book.storage_error";
    public const string UploadError = "book.upload_error";
    public const string DownloadError = "book.download_error";
    public const string UpdateError = "book.update_error";
    public const string DeleteError = "book.delete_error";
}
