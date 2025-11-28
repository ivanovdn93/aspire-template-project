using System.ComponentModel.DataAnnotations;

namespace Div.Files.Application.Settings;

/// <summary>
/// Kafka topics for file service domain events.
/// </summary>
public sealed record FileTopicsOptions
{
    [Required]
    [MinLength(1)]
    public string FileUploaded { get; init; } = string.Empty;

    [Required]
    [MinLength(1)]
    public string FileDeleted { get; init; } = string.Empty;

    [Required]
    [MinLength(1)]
    public string TextExtracted { get; init; } = string.Empty;
}
