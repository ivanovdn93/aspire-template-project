namespace Div.Common.Models.Responses;

public static class Result
{
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);
}

/// <summary>
/// Lightweight result type for operations that return a value.
/// </summary>
/// <typeparam name="T">Payload type.</typeparam>
public readonly record struct Result<T>
{
    private Result(bool isSuccess, T? value, Error? error)
    {
        if (isSuccess && error is not null)
        {
            throw new InvalidOperationException("Successful result cannot have an error.");
        }

        if (!isSuccess && error is null)
        {
            throw new InvalidOperationException("Failed result must have an error.");
        }

        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public bool IsSuccess { get; }
    public Error? Error { get; }
    public T? Value { get; }

    public static Result<T> Success(T value) => new(true, value, null);

    public static Result<T> Failure(Error error)
        => new(false, default, error ?? throw new ArgumentNullException(nameof(error)));
}
