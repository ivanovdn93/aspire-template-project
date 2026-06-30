namespace Yandex.Taxi.Bookz.Books.Domain.Entities;

/// <summary>
/// A book that belongs to a single user (<see cref="OwnerId"/>). The actual file content is
/// kept in object storage (MinIO) under <see cref="StoredName"/>; this entity holds the metadata.
/// </summary>
public sealed class BookEntity
{
    public Guid Id { get; init; }

    /// <summary>Identifier of the user who owns this book.</summary>
    public Guid OwnerId { get; init; }

    public required string Title { get; set; }

    public required string Author { get; set; }

    /// <summary>Original file name as uploaded by the user (e.g. "war-and-peace.pdf").</summary>
    public required string FileName { get; init; }

    /// <summary>Unique object key in the storage bucket.</summary>
    public required string StoredName { get; init; }

    public required string ContentType { get; init; }

    public long Size { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}
