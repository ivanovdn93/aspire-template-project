namespace Div.Files.Domain.Interfaces;

public interface IOcrService
{
    /// <summary>
    /// Extracts text from an image stream using OCR technology
    /// </summary>
    /// <param name="imageStream">The image stream to process</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Extracted text content</returns>
    /// <exception cref="ArgumentNullException">Thrown when imageStream is null</exception>
    /// <exception cref="InvalidOperationException">Thrown when OCR processing fails</exception>
    Task<string> ExtractTextFromImageAsync(Stream imageStream, CancellationToken cancellationToken = default);

    /// <summary>
    /// Extracts text from a PDF stream
    /// </summary>
    /// <param name="pdfStream">The PDF stream to process</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Extracted text content, or empty string if extraction fails</returns>
    /// <exception cref="ArgumentNullException">Thrown when pdfStream is null</exception>
    Task<string> ExtractTextFromPdfAsync(Stream pdfStream, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines if the specified MIME type represents a supported image format
    /// </summary>
    /// <param name="mimeType">The MIME type to check</param>
    /// <returns>True if the image format is supported for OCR</returns>
    bool IsImageFormatSupported(string? mimeType);

    /// <summary>
    /// Determines if the specified MIME type represents a PDF document
    /// </summary>
    /// <param name="mimeType">The MIME type to check</param>
    /// <returns>True if the MIME type represents a PDF document</returns>
    bool IsPdfFormat(string? mimeType);
}