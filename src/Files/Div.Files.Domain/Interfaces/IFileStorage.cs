namespace Div.Files.Domain.Interfaces;

public interface IFileStorage
{
    Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default);
    Task<Stream> DownloadAsync(string storedName, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storedName, CancellationToken cancellationToken = default);
}
