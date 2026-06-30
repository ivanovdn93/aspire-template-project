using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Yandex.Taxi.Bookz.Web.Services;

/// <summary>
/// Talks to the Books API on behalf of the signed-in user. The caller supplies the user's JWT
/// (read from the auth cookie / claims) which is forwarded as a Bearer token.
/// </summary>
public sealed class BooksApiClient(HttpClient http)
{
    public async Task<IReadOnlyList<BookDto>> GetBooksAsync(string token, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, "/api/books", token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Array.Empty<BookDto>();
        }

        var body = await response.Content.ReadFromJsonAsync<WebApiResponse<List<BookDto>>>(cancellationToken);
        return body?.Data ?? new List<BookDto>();
    }

    public async Task<(bool Ok, string? ErrorCode)> UploadAsync(
        string title, string author, string fileName, string contentType, Stream content,
        string token, CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        var fileContent = new StreamContent(content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(
            string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        form.Add(fileContent, "file", fileName);
        form.Add(new StringContent(title), "title");
        form.Add(new StringContent(author ?? string.Empty), "author");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/books") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return (true, null);
        }

        return (false, await TryReadErrorAsync(response, cancellationToken));
    }

    public async Task<bool> UpdateAsync(Guid id, string title, string author, string token, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Put, $"/api/books/{id}", token);
        request.Content = JsonContent.Create(new { title, author });
        using var response = await http.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteAsync(Guid id, string token, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, $"/api/books/{id}", token);
        using var response = await http.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    /// <summary>Streams a book's file content. The returned stream is owned by the caller.</summary>
    public async Task<(Stream? Stream, string ContentType, string FileName)> DownloadAsync(
        Guid id, string token, CancellationToken cancellationToken = default)
    {
        var request = CreateRequest(HttpMethod.Get, $"/api/books/{id}/content", token);
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            response.Dispose();
            return (null, string.Empty, string.Empty);
        }

        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";
        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                       ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
                       ?? "book";
        return (stream, contentType, fileName);
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string uri, string token)
    {
        var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private static async Task<string?> TryReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<WebApiResponse<object>>(cancellationToken);
            return body?.Error?.ErrorCode;
        }
        catch
        {
            return null;
        }
    }
}
