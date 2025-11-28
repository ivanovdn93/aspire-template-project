using Div.Common.Infrastructure;
using Div.Common.Services.Outbox;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Files.Application.Events;
using Div.Files.Application.Models;
using Div.Files.Application.Settings;
using Div.Files.Domain.Entities;
using Div.Files.Domain.Exceptions;
using Div.Files.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Files.Application.Services;

public sealed class FileService(
    IFileRepository fileRepository,
    IFileStorage fileStorage,
    IDateTimeProvider dateTimeProvider,
    IOutboxService outboxService,
    IOptions<FileTopicsOptions> fileTopicsOptions,
    IConfiguration configuration,
    IUnitOfWork unitOfWork,
    ILogger<FileService> logger)
{
    private const long MaxUploadSizeBytes = 100 * 1024 * 1024; // 100 MB
    private static readonly HashSet<string> AllowedMimeTypes =
    [
        "image/jpeg", "image/png", "image/bmp", "image/tiff", "image/gif", "image/webp",
        "application/pdf", "text/plain"
    ];
    private static readonly Dictionary<string, string> ExtensionToMimeType = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".bmp"] = "image/bmp",
        [".tif"] = "image/tiff",
        [".tiff"] = "image/tiff",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain"
    };

    private readonly FileTopicsOptions _topics = fileTopicsOptions.Value;
    private readonly string _bucketName = configuration["MinIO:BucketName"] ?? "default";

    public async Task<ApiResponse<FileDto>> UploadFileAsync(
        Stream fileStream,
        string fileName,
        string mimeType,
        Guid userId,
        CancellationToken cancellationToken = default,
        Guid? sourceFileId = null)
    {
        var validationError = ValidateUpload(fileStream, fileName, mimeType, out var sanitizedFileName);
        if (validationError is not null)
        {
            return validationError;
        }
        if (sanitizedFileName is null)
        {
            return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidFilename));
        }

        var fileEntity = new FileEntity
        {
            Id = Guid.NewGuid(),
            OriginalName = sanitizedFileName,
            StoredName = $"{Guid.NewGuid():N}_{sanitizedFileName}",
            BucketName = _bucketName,
            Size = fileStream.Length,
            MimeType = mimeType,
            UploadedBy = userId,
            SourceFileId = sourceFileId,
            CreatedAt = dateTimeProvider.UtcNowOffset
        };

        var uploadedToStorage = false;

        try
        {
            await fileStorage.UploadAsync(fileStream, fileEntity.StoredName, mimeType, cancellationToken);
            uploadedToStorage = true;

            await unitOfWork.BeginTransactionIfNotExistAsync(cancellationToken);
            await fileRepository.AddAsync(fileEntity, cancellationToken);

            await PublishUploadedEventAsync(fileEntity, userId, cancellationToken);

            await unitOfWork.CommitAsync(cancellationToken);

            return ApiResponse<FileDto>.Ok(MapToDto(fileEntity));
        }
        catch (Exception ex)
        {
            return await HandleUploadErrorAsync(ex, fileEntity.StoredName, fileName, uploadedToStorage, cancellationToken);
        }
    }

    public async Task<ApiResponse<DownloadResult>> DownloadFileAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fileEntity = await fileRepository.GetByIdAsync(fileId, cancellationToken);
            if (fileEntity == null)
            {
                return ApiResponse<DownloadResult>.Fail(
                    new ErrorResponse(ErrorCodes.FileNotFound));
            }

            var stream = await fileStorage.DownloadAsync(
                fileEntity.StoredName,
                cancellationToken);

            return ApiResponse<DownloadResult>.Ok(new DownloadResult(stream, MapToDto(fileEntity)));
        }
        catch (Exception ex)
        {
            return HandleDownloadError(ex, fileId);
        }
    }

    public async Task<ApiResponse> DeleteFileAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var fileEntity = await fileRepository.GetByIdAsync(fileId, cancellationToken);
            if (fileEntity == null)
            {
                return ApiResponse.Fail(
                    new ErrorResponse(ErrorCodes.FileNotFound));
            }

            await unitOfWork.BeginTransactionIfNotExistAsync(cancellationToken);
            await fileRepository.DeleteAsync(fileId, cancellationToken);
            await PublishDeletedEventAsync(fileEntity, cancellationToken);

            await unitOfWork.CommitAsync(cancellationToken);

            try
            {
                await fileStorage.DeleteAsync(fileEntity.StoredName, cancellationToken);
            }
            catch (Exception storageEx)
            {
                logger.LogError(storageEx, "Storage error deleting file {FileId}", fileId);
                return ApiResponse.Fail(new ErrorResponse(ErrorCodes.StorageError));
            }

            return ApiResponse.Ok();
        }
        catch (Exception ex)
        {
            return await HandleDeleteErrorAsync(ex, fileId, cancellationToken);
        }
    }

    public async Task<ApiResponse<FileDto>> GetFileMetadataAsync(Guid fileId, CancellationToken cancellationToken = default)
    {
        try
        {
            var fileEntity = await fileRepository.GetByIdAsync(fileId, cancellationToken);
            if (fileEntity == null)
            {
                return ApiResponse<FileDto>.Fail(
                    new ErrorResponse(ErrorCodes.FileNotFound));
            }

            return ApiResponse<FileDto>.Ok(MapToDto(fileEntity));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting file metadata {FileId}", fileId);
            return ApiResponse<FileDto>.Fail(
                new ErrorResponse(ErrorCodes.MetadataError));
        }
    }

    public async Task<ApiResponse<IEnumerable<FileDto>>> GetAllFilesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var files = await fileRepository.GetAllAsync(cancellationToken);
            var fileDtos = files.Select(MapToDto);
            return ApiResponse<IEnumerable<FileDto>>.Ok(fileDtos);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error getting all files");
            return ApiResponse<IEnumerable<FileDto>>.Fail(
                new ErrorResponse(ErrorCodes.GetAllError));
        }
    }

    private static FileDto MapToDto(FileEntity fileEntity) => new(
        fileEntity.Id,
        fileEntity.OriginalName,
        fileEntity.Size,
        fileEntity.MimeType,
        fileEntity.CreatedAt);

    private static bool IsMimeTypeAllowed(string mimeType)
        => AllowedMimeTypes.Contains(mimeType.ToLowerInvariant());

    private static bool IsExtensionMatchingMimeType(string sanitizedFileName, string mimeType)
    {
        var extension = Path.GetExtension(sanitizedFileName);
        if (string.IsNullOrWhiteSpace(extension))
        {
            return false;
        }

        if (!ExtensionToMimeType.TryGetValue(extension, out var expectedMime))
        {
            return false;
        }

        return string.Equals(expectedMime, mimeType, StringComparison.OrdinalIgnoreCase);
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

    private ApiResponse<FileDto>? ValidateUpload(Stream fileStream, string fileName, string mimeType, out string? sanitizedFileName)
    {
        sanitizedFileName = null;

        if (fileStream.Length is 0 or > MaxUploadSizeBytes)
        {
            return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidFile));
        }

        sanitizedFileName = SanitizeFileName(fileName);
        if (string.IsNullOrWhiteSpace(sanitizedFileName))
        {
            return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidFilename));
        }

        if (!IsMimeTypeAllowed(mimeType) || !IsExtensionMatchingMimeType(sanitizedFileName, mimeType))
        {
            return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidFile));
        }

        return null;
    }

    private Task<Guid> PublishUploadedEventAsync(FileEntity fileEntity, Guid userId, CancellationToken cancellationToken)
    {
        var evt = new FileUploadedEvent(
            fileEntity.Id,
            fileEntity.OriginalName,
            fileEntity.MimeType,
            fileEntity.Size,
            userId);

        return outboxService.AddMessageAsync(
            _topics.FileUploaded,
            evt,
            partitionKey: userId.ToString("N"),
            idempotencyKey: null,
            cancellationToken: cancellationToken);
    }

    private Task<Guid> PublishDeletedEventAsync(FileEntity fileEntity, CancellationToken cancellationToken)
    {
        var evt = new FileDeletedEvent(
            fileEntity.Id,
            fileEntity.OriginalName,
            fileEntity.UploadedBy);

        return outboxService.AddMessageAsync(
            _topics.FileDeleted,
            evt,
            partitionKey: fileEntity.UploadedBy.ToString("N"),
            idempotencyKey: null,
            cancellationToken: cancellationToken);
    }

    private async Task TryDeleteStoredFileAsync(string storedName, CancellationToken cancellationToken)
    {
        try
        {
            await fileStorage.DeleteAsync(storedName, cancellationToken);
        }
        catch (Exception cleanupEx)
        {
            logger.LogWarning(cleanupEx, "Failed to rollback stored file {StoredName} after an error", storedName);
        }
    }

    private async Task<ApiResponse<FileDto>> HandleUploadErrorAsync(
        Exception exception,
        string storedName,
        string originalFileName,
        bool uploadedToStorage,
        CancellationToken cancellationToken)
    {
        await unitOfWork.RollbackAsync(cancellationToken);
        switch (exception)
        {
            case OperationCanceledException:
                logger.LogInformation("File upload cancelled for {FileName}", originalFileName);
                if (uploadedToStorage)
                {
                    await TryDeleteStoredFileAsync(storedName, cancellationToken);
                }
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.UploadCancelled));

            case StorageException storageEx:
                logger.LogError(storageEx, "Storage error uploading file {FileName}", originalFileName);
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.StorageError));

            default:
                logger.LogError(exception, "Unexpected error uploading file {FileName}", originalFileName);
                if (uploadedToStorage)
                {
                    await TryDeleteStoredFileAsync(storedName, cancellationToken);
                }
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.UploadError));
        }
    }

    private ApiResponse<DownloadResult> HandleDownloadError(Exception exception, Guid fileId)
    {
        switch (exception)
        {
            case OperationCanceledException:
                logger.LogInformation("File download cancelled for {FileId}", fileId);
                return ApiResponse<DownloadResult>.Fail(new ErrorResponse(ErrorCodes.DownloadCancelled));

            case StorageException storageEx:
                logger.LogError(storageEx, "Storage error downloading file {FileId}", fileId);
                return ApiResponse<DownloadResult>.Fail(new ErrorResponse(ErrorCodes.StorageError));

            default:
                logger.LogError(exception, "Unexpected error downloading file {FileId}", fileId);
                return ApiResponse<DownloadResult>.Fail(new ErrorResponse(ErrorCodes.DownloadError));
        }
    }

    private async Task<ApiResponse> HandleDeleteErrorAsync(Exception exception, Guid fileId, CancellationToken cancellationToken)
    {
        switch (exception)
        {
            case OperationCanceledException:
                await unitOfWork.RollbackAsync(cancellationToken);
                logger.LogInformation("File deletion cancelled for {FileId}", fileId);
                return ApiResponse.Fail(new ErrorResponse(ErrorCodes.DeleteCancelled));

            case StorageException storageEx:
                logger.LogError(storageEx, "Storage error deleting file {FileId}", fileId);
                return ApiResponse.Fail(new ErrorResponse(ErrorCodes.StorageError));

            default:
                await unitOfWork.RollbackAsync(cancellationToken);
                logger.LogError(exception, "Unexpected error deleting file {FileId}", fileId);
                return ApiResponse.Fail(new ErrorResponse(ErrorCodes.DeleteError));
        }
    }
}
