namespace Div.Files.Application.Events;

public sealed record FileUploadedEvent(
    Guid FileId,
    string OriginalName,
    string MimeType,
    long Size,
    Guid UploadedBy);

public sealed record FileDeletedEvent(
    Guid FileId,
    string OriginalName,
    Guid DeletedBy);

public sealed record TextExtractedEvent(
    Guid SourceFileId,
    Guid TextFileId,
    Guid RequestedBy);
