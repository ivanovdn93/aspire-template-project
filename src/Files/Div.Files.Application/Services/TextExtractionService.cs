using System.Text;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Common.Services.Outbox;
using Div.Files.Application.Models;
using Div.Files.Application.Settings;
using Div.Files.Application.Events;
using Div.Files.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Div.Files.Domain.Entities;

namespace Div.Files.Application.Services;

/// <summary>
/// Extracts text from PDF/images, caches by source file, saves result as a text file and emits an event.
/// </summary>
public sealed class TextExtractionService(
    FileService fileService,
    IOcrService ocrService,
    IOutboxService outboxService,
    IFileRepository fileRepository,
    IOptions<FileTopicsOptions> fileTopicsOptions,
    ILogger<TextExtractionService> logger)
{
    private const long MaxFileSizeForOcr = 100 * 1024 * 1024; // 100 MB
    private readonly FileTopicsOptions _topics = fileTopicsOptions.Value;

    /// <summary>
    /// Extracts text from a file (PDF or image), returning a cached text file if it already exists.
    /// </summary>
    public async Task<ApiResponse<FileDto>> ExtractTextToFileAsync(
        Guid fileId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        DownloadResult? originalFile = null;
        try
        {
            var cached = await GetCachedTextFileAsync(fileId, cancellationToken);
            if (cached != null)
            {
                logger.LogInformation("Returning cached text extraction result for file {FileId}", fileId);
                return ApiResponse<FileDto>.Ok(cached);
            }

            originalFile = await DownloadOriginalFileAsync(fileId, cancellationToken);

            ValidateFileSizeForOcr(originalFile);

            var extractedText = await ExtractAndValidateTextAsync(originalFile, cancellationToken);
            var uploadResult = await CreateTextFileAsync(extractedText, originalFile, userId, cancellationToken);

            LogSuccessfulConversion(fileId, uploadResult.Data!.Id);
            await PublishTextExtractedEventAsync(fileId, uploadResult.Data.Id, userId, cancellationToken);
            return uploadResult;
        }
        catch (Exception ex)
        {
            return HandleExtractionFailure(ex, fileId);
        }
        finally
        {
            originalFile?.Stream.Dispose();
        }
    }

    private void ValidateFileSizeForOcr(DownloadResult downloadResult)
    {
        if (downloadResult.FileDto.Size > MaxFileSizeForOcr)
        {
            logger.LogWarning("File {FileId} is too large for OCR processing: {FileSize} bytes (max: {MaxSize} bytes)",
                downloadResult.FileDto.Id, downloadResult.FileDto.Size, MaxFileSizeForOcr);

            throw new ApiException(new ErrorResponse(ErrorCodes.FileTooLarge));
        }
    }

    private async Task<string> ExtractTextFromFile(DownloadResult downloadResult, CancellationToken cancellationToken)
    {
        var mimeType = downloadResult.FileDto.MimeType;

        try
        {
            if (ocrService.IsPdfFormat(mimeType))
            {
                logger.LogDebug("Extracting text from PDF file: {FileName}", downloadResult.FileDto.OriginalName);
                return await ocrService.ExtractTextFromPdfAsync(downloadResult.Stream, cancellationToken);
            }

            if (ocrService.IsImageFormatSupported(mimeType))
            {
                logger.LogDebug("Extracting text from image file: {FileName}", downloadResult.FileDto.OriginalName);
                return await ocrService.ExtractTextFromImageAsync(downloadResult.Stream, cancellationToken);
            }

            throw new NotSupportedException($"File type {mimeType} is not supported for text extraction");
        }
        catch (Exception ex) when (ex is not NotSupportedException and not OperationCanceledException)
        {
            logger.LogError(ex, "Error extracting text from file {FileName} ({MimeType})",
                downloadResult.FileDto.OriginalName, mimeType);
            throw;
        }
    }

    private static string GetTextFileName(string originalFileName)
    {
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(originalFileName);
        return $"{nameWithoutExtension}.txt";
    }

    private async Task<DownloadResult> DownloadOriginalFileAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var downloadResult = await fileService.DownloadFileAsync(fileId, cancellationToken);
        if (!downloadResult.Success)
        {
            throw new ApiException(downloadResult.Error!);
        }

        var result = downloadResult.Data!;

        if (result.Stream == null || result.Stream.Length == 0)
        {
            throw new ApiException(new ErrorResponse(ErrorCodes.InvalidStream));
        }

        logger.LogDebug("Downloaded file {FileId}: {FileName}, Size: {Size} bytes, MimeType: {MimeType}",
            fileId, result.FileDto.OriginalName, result.Stream.Length, result.FileDto.MimeType);

        return result;
    }

    private async Task<string> ExtractAndValidateTextAsync(DownloadResult originalFile, CancellationToken cancellationToken)
    {
        var extractedText = await ExtractTextFromFile(originalFile, cancellationToken);

        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new ApiException(new ErrorResponse(ErrorCodes.NoTextExtracted));
        }

        return extractedText;
    }

    private async Task<ApiResponse<FileDto>> CreateTextFileAsync(
        string extractedText,
        DownloadResult originalFile,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var textFileName = GetTextFileName(originalFile.FileDto.OriginalName);
        var textBytes = Encoding.UTF8.GetBytes(extractedText);

        await using var textStream = new MemoryStream(textBytes);
        var uploadResult = await fileService.UploadFileAsync(
            textStream,
            textFileName,
            "text/plain",
            userId,
            cancellationToken,
            sourceFileId: originalFile.FileDto.Id);

        if (!uploadResult.Success)
        {
            throw new ApiException(uploadResult.Error!);
        }

        return uploadResult;
    }

    private Task<Guid> PublishTextExtractedEventAsync(
        Guid sourceFileId,
        Guid textFileId,
        Guid requestedBy,
        CancellationToken cancellationToken)
    {
        var evt = new TextExtractedEvent(sourceFileId, textFileId, requestedBy);

        return outboxService.AddMessageAsync(
            _topics.TextExtracted,
            evt,
            partitionKey: requestedBy.ToString("N"),
            idempotencyKey: null,
            cancellationToken: cancellationToken);
    }

    private void LogSuccessfulConversion(Guid originalFileId, Guid textFileId)
    {
        logger.LogInformation("Successfully converted file {OriginalFileId} to text file {TextFileId}",
            originalFileId, textFileId);
    }

    private async Task<FileDto?> GetCachedTextFileAsync(Guid sourceFileId, CancellationToken cancellationToken)
    {
        var cached = await fileRepository.GetTextFileBySourceAsync(sourceFileId, cancellationToken);
        return cached != null ? MapToDto(cached) : null;
    }

    private static FileDto MapToDto(FileEntity fileEntity) => new(
        fileEntity.Id,
        fileEntity.OriginalName,
        fileEntity.Size,
        fileEntity.MimeType,
        fileEntity.CreatedAt);

    private ApiResponse<FileDto> HandleExtractionFailure(Exception exception, Guid fileId)
    {
        switch (exception)
        {
            case ApiException apiException:
                return ApiResponse<FileDto>.Fail(apiException.ErrorResponse);

            case OperationCanceledException:
                logger.LogWarning("Text extraction was cancelled for file {FileId}", fileId);
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.ExtractionCancelled));

            case NotSupportedException notSupported:
                logger.LogWarning(notSupported, "Unsupported file format for text extraction. FileId: {FileId}", fileId);
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.UnsupportedFormat));

            case InvalidOperationException invalidOperation:
                logger.LogError(invalidOperation, "OCR processing failed for file {FileId}", fileId);
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.OcrProcessingError));

            default:
                logger.LogError(exception, "Unexpected error extracting text from file {FileId}", fileId);
                return ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.ExtractionError));
        }
    }

    private class ApiException(ErrorResponse errorResponse) : Exception
    {
        public ErrorResponse ErrorResponse { get; } = errorResponse;
    }
}
