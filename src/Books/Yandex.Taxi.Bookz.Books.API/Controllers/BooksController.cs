using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Yandex.Taxi.Bookz.Books.Application;
using Yandex.Taxi.Bookz.Books.Application.Models;
using Yandex.Taxi.Bookz.Books.Application.Services;
using Yandex.Taxi.Bookz.Common.Models.Responses;

namespace Yandex.Taxi.Bookz.Books.API.Controllers;

/// <summary>
/// CRUD endpoints for the current user's book library. Every action is scoped to the
/// authenticated user (the <c>sub</c> claim), so users only ever see their own books.
/// </summary>
[ApiController]
[Route("api/books")]
[Authorize]
public sealed class BooksController(BookService bookService) : ControllerBase
{
    /// <summary>Returns the current user's books, newest first.</summary>
    [HttpGet]
    public async Task<IActionResult> GetMyBooks(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return ToActionResult(await bookService.GetBooksAsync(userId, cancellationToken));
    }

    /// <summary>Returns metadata for a single book the user owns.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetBook(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return ToActionResult(await bookService.GetBookAsync(id, userId, cancellationToken));
    }

    /// <summary>Streams the file content of a book the user owns.</summary>
    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> DownloadBook(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await bookService.DownloadBookAsync(id, userId, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return ErrorToActionResult(result.Error);
        }

        return File(result.Data.Stream, result.Data.Book.ContentType, result.Data.Book.FileName);
    }

    /// <summary>Uploads a new book (multipart form: file + title + author).</summary>
    [HttpPost]
    [RequestSizeLimit(210_000_000)]
    public async Task<IActionResult> UploadBook(
        [FromForm] string title,
        [FromForm] string? author,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (file is null || file.Length == 0)
        {
            return BadRequest(ApiResponse<BookDto>.Fail(new ErrorResponse(BookErrorCodes.InvalidFile)));
        }

        await using var stream = file.OpenReadStream();
        var result = await bookService.UploadBookAsync(
            stream, file.FileName, file.ContentType, title, author ?? string.Empty, userId, cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>Updates the title/author metadata of a book the user owns.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateBook(Guid id, [FromBody] UpdateBookRequest request, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await bookService.UpdateBookAsync(id, userId, request.Title, request.Author ?? string.Empty, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Deletes a book the user owns (metadata + stored file).</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteBook(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return ToActionResult(await bookService.DeleteBookAsync(id, userId, cancellationToken));
    }

    public sealed record UpdateBookRequest(string Title, string? Author);

    private bool TryGetUserId(out Guid userId)
    {
        userId = Guid.Empty;
        var sub = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(sub, out userId);
    }

    private IActionResult ToActionResult<T>(ApiResponse<T> response)
        => response.Success ? Ok(response) : ErrorToActionResult(response.Error);

    private IActionResult ToActionResult(ApiResponse response)
        => response.Success ? Ok(response) : ErrorToActionResult(response.Error);

    private IActionResult ErrorToActionResult(ErrorResponse? error)
    {
        var status = error?.ErrorCode switch
        {
            BookErrorCodes.NotFound => StatusCodes.Status404NotFound,
            BookErrorCodes.StorageError or BookErrorCodes.UploadError or BookErrorCodes.DownloadError
                or BookErrorCodes.UpdateError or BookErrorCodes.DeleteError => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status400BadRequest
        };

        return StatusCode(status, ApiResponse.Fail(error ?? new ErrorResponse("unknown")));
    }
}
