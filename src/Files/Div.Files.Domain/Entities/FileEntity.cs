namespace Div.Files.Domain.Entities;

public sealed class FileEntity
{
    public Guid Id { get; init; }
    public required string OriginalName { get; init; }
    public required string StoredName { get; init; }
    public required string BucketName { get; init; }
    public string? Path { get; init; }
    public long Size { get; init; }
    public required string MimeType { get; init; }
    public Guid UploadedBy { get; init; }
    public Guid? SourceFileId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
