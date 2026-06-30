namespace Yandex.Taxi.Bookz.Books.Domain.Interfaces;

/// <summary>
/// Object storage abstraction for book files (backed by MinIO / S3).
/// </summary>
public interface IBookStorage
{
    /// <summary>Uploads the content under <paramref name="storedName"/> and returns that key.</summary>
    Task<string> UploadAsync(Stream content, string storedName, string contentType, CancellationToken cancellationToken);

    /// <summary>Downloads the object content as a seekable stream positioned at the beginning.</summary>
    Task<Stream> DownloadAsync(string storedName, CancellationToken cancellationToken);

    Task DeleteAsync(string storedName, CancellationToken cancellationToken);
}
