namespace Yandex.Taxi.Bookz.Books.Domain.Exceptions;

/// <summary>
/// Raised when an operation against the object storage backend fails.
/// </summary>
public sealed class StorageException : Exception
{
    public StorageException(string message) : base(message)
    {
    }

    public StorageException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
