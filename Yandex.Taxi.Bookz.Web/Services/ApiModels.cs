namespace Yandex.Taxi.Bookz.Web.Services;

/// <summary>Mirror of the services' standardized response envelope (camelCase JSON, case-insensitive).</summary>
public sealed class WebApiResponse<T>
{
    public bool Success { get; set; }
    public WebErrorResponse? Error { get; set; }
    public T? Data { get; set; }
}

public sealed class WebErrorResponse
{
    public string ErrorCode { get; set; } = string.Empty;
    public string? Message { get; set; }
}

public sealed class BookDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long Size { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class AuthResponseDto
{
    public string Token { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = "user";
}
