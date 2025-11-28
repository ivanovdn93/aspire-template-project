using System.Security.Claims;
using Div.Common.Localization;
using Div.Common.Models;
using Div.Common.Models.Responses;
using Div.Files.Application.Models;
using Div.Files.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Div.Files.API.Controllers;

[ApiController]
[Route("api/files")]
[Authorize]
public sealed class FilesController(FileService fileService, TextExtractionService textExtractionService) : ControllerBase
{
    /// <summary>
    /// Uploads a file to storage
    /// </summary>
    /// <param name="file">File to upload</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Metadata of the uploaded file</returns>
    /// <response code="201">File uploaded successfully</response>
    /// <response code="400">Invalid request</response>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<FileDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<FileDto>>> UploadFile(IFormFile? file, CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return ToActionResult(ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidFile)));
        }

        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return ToActionResult(ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidUser)));
        }

        await using var stream = file.OpenReadStream();
        var result = await fileService.UploadFileAsync(stream, file.FileName, file.ContentType, userId, cancellationToken);

        return ToActionResult(result, StatusCodes.Status201Created);
    }

    /// <summary>
    /// Downloads a file by its identifier
    /// </summary>
    /// <param name="id">File identifier</param>
    /// <param name="cancellationToken"></param>
    /// <returns>File for download</returns>
    /// <response code="200">File found and returned</response>
    /// <response code="404">File not found</response>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = "FileOwnership")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadFile(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await fileService.DownloadFileAsync(id, cancellationToken);
        
        if (!result.Success)
        {
            return ToErrorResult(result.Error!);
        }

        Response.Headers[HeaderNames.CacheControl] = "no-store";
        return File(result.Data!.Stream, result.Data.FileDto.MimeType, result.Data.FileDto.OriginalName);
    }

    /// <summary>
    /// Deletes a file by its identifier
    /// </summary>
    /// <param name="id">File identifier</param>
    /// <param name="cancellationToken"></param>
    /// <returns>Operation result</returns>
    /// <response code="200">File successfully deleted</response>
    /// <response code="404">File not found</response>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "FileOwnership")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse>> DeleteFile(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await fileService.DeleteFileAsync(id, cancellationToken);
        
        return ToActionResult(result);
    }

    /// <summary>
    /// Retrieves file metadata by identifier
    /// </summary>
    /// <param name="id">File identifier</param>
    /// <param name="cancellationToken"></param>
    /// <returns>File metadata</returns>
    /// <response code="200">File metadata</response>
    /// <response code="404">File not found</response>
    [HttpGet("{id:guid}/metadata")]
    [Authorize(Policy = "FileOwnership")]
    [ProducesResponseType(typeof(ApiResponse<FileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<FileDto>>> GetFileMetadata(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await fileService.GetFileMetadataAsync(id, cancellationToken);
        
        return ToActionResult(result);
    }

    /// <summary>
    /// Retrieves a list of all files (administrators only)
    /// </summary>
    /// <returns>List of all files</returns>
    /// <response code="200">File list</response>
    /// <response code="403">Access denied</response>
    [HttpGet]
    [Authorize(Policy = nameof(UserRole.Admin))]
    [ProducesResponseType(typeof(ApiResponse<IEnumerable<FileDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApiResponse<IEnumerable<FileDto>>>> GetAllFiles(CancellationToken cancellationToken = default)
    {
        var result = await fileService.GetAllFilesAsync(cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>
    /// Extracts text from a PDF file or image using OCR and saves it as a text file (uses cached result if present).
    /// </summary>
    /// <param name="id">Identifier of the PDF file or image</param>
    /// <param name="cancellationToken">Operation cancellation token</param>
    /// <returns>Metadata of the file with extracted text. If text was already extracted, returns cached result.</returns>
    /// <response code="200">Text successfully extracted or returned from cache</response>
    /// <response code="400">Format not supported, extraction failed, or file size exceeds limit (max 100 MB)</response>
    /// <response code="404">File not found</response>
    /// <remarks>
    /// Supported inputs: PDF (up to 1000 pages) and common images (JPEG, PNG, BMP, TIFF, GIF, WebP).
    /// Limits: max size 100 MB, max image dimensions 10000x10000 pixels.
    /// Repeated calls return the same text file id for the source file. To download the text, use GET /api/files/{id}.
    /// </remarks>
    [HttpPost("{id:guid}/extract-text")]
    [Authorize(Policy = "FileOwnership")]
    [ProducesResponseType(typeof(ApiResponse<FileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<FileDto>>> ExtractTextFromFile(Guid id, CancellationToken cancellationToken = default)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            return ToActionResult(ApiResponse<FileDto>.Fail(new ErrorResponse(ErrorCodes.InvalidUser)));
        }

        var result = await textExtractionService.ExtractTextToFileAsync(id, userId, cancellationToken);

        return ToActionResult(result);
    }

    private ActionResult<ApiResponse<T>> ToActionResult<T>(ApiResponse<T> response, int successStatusCode = StatusCodes.Status200OK)
    {
        if (response.Success)
        {
            return StatusCode(successStatusCode, response);
        }

        return StatusCode(
            GetStatusCode(response.Error!),
            new ApiResponse<T> { Success = false, Error = response.Error });
    }

    private ActionResult<ApiResponse> ToActionResult(ApiResponse response, int successStatusCode = StatusCodes.Status200OK)
    {
        if (response.Success)
        {
            return StatusCode(successStatusCode, response);
        }

        return StatusCode(
            GetStatusCode(response.Error!),
            new ApiResponse { Success = false, Error = response.Error });
    }

    private IActionResult ToErrorResult(ErrorResponse error)
    {
        return StatusCode(
            GetStatusCode(error),
            new ApiResponse { Success = false, Error = error });
    }

    private static int GetStatusCode(ErrorResponse error) =>
        error.ErrorCode switch
        {
            ErrorCodes.FileNotFound => StatusCodes.Status404NotFound,
            ErrorCodes.FileAccessDenied => StatusCodes.Status403Forbidden,
            ErrorCodes.InvalidUser => StatusCodes.Status401Unauthorized,
            ErrorCodes.NetworkError or ErrorCodes.StorageError or ErrorCodes.IoError => StatusCodes.Status503ServiceUnavailable,
            ErrorCodes.UploadError or ErrorCodes.DownloadError or ErrorCodes.DeleteError or ErrorCodes.InternalError => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status400BadRequest
        };
}
