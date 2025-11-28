using Div.Files.Domain.Exceptions;
using Div.Files.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Minio;
using Minio.DataModel.Args;
using System.Threading;

namespace Div.Files.Infrastructure.Storage;

public sealed class S3MinioFileStorage(
    IMinioClient minioClient,
    string bucketName,
    ILogger<S3MinioFileStorage> logger)
    : IFileStorage
{
    private readonly IMinioClient _minioClient = minioClient ?? throw new ArgumentNullException(nameof(minioClient));
    private readonly string _bucketName = bucketName ?? throw new ArgumentNullException(nameof(bucketName));
    private readonly ILogger<S3MinioFileStorage> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly SemaphoreSlim _bucketSemaphore = new(1, 1);
    private bool _bucketReady;

    public async Task<string> UploadAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken)
    {
        await EnsureBucketExistsAsync(cancellationToken);

        using var _ = _logger.BeginScope("File upload operation for {FileName}", fileName);
        try
        {
            var putObjectArgs = new PutObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(fileName)
                .WithStreamData(content)
                .WithObjectSize(content.Length)
                .WithContentType(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);

            await _minioClient.PutObjectAsync(putObjectArgs, cancellationToken).ConfigureAwait(false);

            _logger.LogInformation("Successfully uploaded file {FileName}", fileName);
            return fileName;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw TranslateUploadException(ex, fileName);
        }
    }

    public async Task<Stream> DownloadAsync(string storedName, CancellationToken cancellationToken)
    {
        await EnsureBucketExistsAsync(cancellationToken);

        using var _ = _logger.BeginScope("File download operation for {StoredName}", storedName);
        const int maxRetries = 3;
        var attempt = 1;

        while (attempt <= maxRetries)
        {
            MemoryStream? memoryStream = null;
            try
            {
                memoryStream = new MemoryStream();

                var getObjectArgs = new GetObjectArgs()
                    .WithBucket(_bucketName)
                    .WithObject(storedName);

                var getObjectArgsWithCallback = getObjectArgs
                    .WithCallbackStream(async (stream, ct) =>
                    {
                        try
                        {
                            await stream.CopyToAsync(memoryStream, ct).ConfigureAwait(false);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Error copying stream for {StoredName} (attempt {Attempt})",
                                storedName, attempt);
                            throw;
                        }
                    });

                await _minioClient.GetObjectAsync(getObjectArgsWithCallback, cancellationToken).ConfigureAwait(false);

                memoryStream.Position = 0;

                _logger.LogInformation("Successfully downloaded file {StoredName} ({Size} bytes, attempt {Attempt})",
                    storedName, memoryStream.Length, attempt);
                return memoryStream;
            }
            catch (OperationCanceledException)
            {
                memoryStream?.Dispose();
                _logger.LogInformation("File download cancelled for {StoredName}", storedName);
                throw;
            }
            catch (Exception ex)
            {
                memoryStream?.Dispose();
                if (HandleDownloadRetryable(ex, storedName, attempt, maxRetries, cancellationToken))
                {
                    attempt++;
                    continue;
                }

                throw TranslateDownloadException(ex, storedName);
            }
        }

        throw new StorageException("Failed to download file after all retry attempts");
    }

    public async Task DeleteAsync(string storedName, CancellationToken cancellationToken)
    {
        await EnsureBucketExistsAsync(cancellationToken);

        using var _ = _logger.BeginScope("File deletion operation for {StoredName}", storedName);
        try
        {
            var removeObjectArgs = new RemoveObjectArgs()
                .WithBucket(_bucketName)
                .WithObject(storedName);

            await _minioClient.RemoveObjectAsync(removeObjectArgs, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Successfully deleted file {StoredName}", storedName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw TranslateDeleteException(ex, storedName);
        }
    }

    private async Task EnsureBucketExistsAsync(CancellationToken cancellationToken)
    {
        if (_bucketReady)
        {
            return;
        }

        await _bucketSemaphore.WaitAsync(cancellationToken);

        try
        {
            if (_bucketReady)
            {
                return;
            }

            var bucketExists = await _minioClient.BucketExistsAsync(
                new BucketExistsArgs().WithBucket(_bucketName),
                cancellationToken).ConfigureAwait(false);

            if (!bucketExists)
            {
                await _minioClient.MakeBucketAsync(
                    new MakeBucketArgs().WithBucket(_bucketName),
                    cancellationToken).ConfigureAwait(false);

                _logger.LogInformation("Created missing bucket {BucketName}", _bucketName);
            }

            _bucketReady = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to ensure bucket {BucketName} exists", _bucketName);
            throw new StorageException($"Bucket '{_bucketName}' is not available", ex);
        }
        finally
        {
            _bucketSemaphore.Release();
        }
    }

    private Exception TranslateUploadException(Exception exception, string fileName)
    {
        return exception switch
        {
            System.Net.Sockets.SocketException socketEx => WrapWithStorage("Network connection error during file upload", fileName, socketEx),
            IOException ioEx => WrapWithStorage("I/O error during file upload", fileName, ioEx),
            _ => WrapWithStorage("Failed to upload file", fileName, exception)
        };
    }

    private Exception TranslateDownloadException(Exception exception, string storedName)
    {
        return exception switch
        {
            System.Net.Sockets.SocketException socketEx => WrapWithStorage("Network connection error during file download", storedName, socketEx),
            IOException ioEx => WrapWithStorage("I/O error during file download", storedName, ioEx),
            _ => new StorageException("Failed to download file after multiple attempts", exception)
        };
    }

    private Exception TranslateDeleteException(Exception exception, string storedName)
    {
        return exception switch
        {
            System.Net.Sockets.SocketException socketEx => WrapWithStorage("Network connection error during file deletion", storedName, socketEx),
            IOException ioEx => WrapWithStorage("I/O error during file deletion", storedName, ioEx),
            _ => WrapWithStorage("Failed to delete file", storedName, exception)
        };
    }

    private bool HandleDownloadRetryable(Exception exception, string storedName, int attempt, int maxRetries, CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case System.Net.Sockets.SocketException socketEx when attempt < maxRetries:
                _logger.LogWarning(socketEx, "Network error downloading file {StoredName} (attempt {Attempt}/{MaxRetries}), retrying...",
                    storedName, attempt, maxRetries);
                return DelayRetry(attempt, cancellationToken).GetAwaiter().GetResult();
            case IOException ioEx when attempt < maxRetries:
                _logger.LogWarning(ioEx, "I/O error downloading file {StoredName} (attempt {Attempt}/{MaxRetries}), retrying...",
                    storedName, attempt, maxRetries);
                return DelayRetry(attempt, cancellationToken).GetAwaiter().GetResult();
            default:
                _logger.LogError(exception, "Error downloading file {StoredName} (attempt {Attempt}/{MaxRetries})", storedName, attempt, maxRetries);
                return false;
        }
    }

    private async Task<bool> DelayRetry(int attempt, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(1000 * attempt), cancellationToken);
        return true;
    }

    private StorageException WrapWithStorage(string message, string name, Exception exception)
    {
        _logger.LogError(exception, "{Message}: {Name}", message, name);
        return new StorageException(message, exception);
    }
}
