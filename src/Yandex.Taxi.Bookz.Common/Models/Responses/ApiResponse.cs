namespace Yandex.Taxi.Bookz.Common.Models.Responses;

/// <summary>
/// Represents a standardized API response without data payload.
/// </summary>
public sealed record ApiResponse
{
    public bool Success { get; init; }

    public ErrorResponse? Error { get; init; }

    public static ApiResponse Ok() => new() { Success = true };

    public static ApiResponse Fail(ErrorResponse error) => new() { Success = false, Error = error };
}

/// <summary>
/// Represents a standardized API response with a data payload of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The type of data contained in the response.</typeparam>
public sealed record ApiResponse<T>
{
    public bool Success { get; init; }

    public ErrorResponse? Error { get; init; }

    public T? Data { get; init; }

    public static ApiResponse<T> Ok(T data) => new() { Success = true, Data = data };

    public static ApiResponse<T> Fail(ErrorResponse error) => new() { Success = false, Error = error };
}
