namespace Div.Files.Application.Models;

public record OcrResultDto(
    Guid OriginalFileId,
    string OriginalFileName,
    string ExtractedText,
    string ProcessedAt);