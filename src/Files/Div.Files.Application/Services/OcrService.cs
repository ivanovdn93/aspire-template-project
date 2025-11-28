using Div.Files.Domain.Interfaces;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Tesseract;

namespace Div.Files.Application.Services;

/// <summary>
/// Service for text recognition from images and PDF documents using OCR (Tesseract) and iText.
/// </summary>
public sealed class OcrService : IOcrService
{
    private readonly ILogger<OcrService> _logger;
    private readonly string _tessdataPath;

    private const int MaxImageWidth = 10000;
    private const int MaxImageHeight = 10000;

    private static readonly HashSet<string> SupportedImageMimeTypes =
    [
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/bmp",
        "image/tiff",
        "image/gif",
        "image/webp"
    ];

    public OcrService(ILogger<OcrService> logger)
    {
        _logger = logger;
        _tessdataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata");

        EnsureTessdataExists();
    }

    /// <summary>
    /// Extracts text from an image using Tesseract OCR.
    /// </summary>
    public async Task<string> ExtractTextFromImageAsync(Stream imageStream, CancellationToken cancellationToken = default)
    {
        ValidateImageStream(imageStream);

        string? tempFilePath = null;
        try
        {
            PrepareStreamForReading(imageStream);

            using var image = await LoadImageFromStreamAsync(imageStream, cancellationToken);
            ValidateImageDimensions(image);

            tempFilePath = await SaveImageToTempFileAsync(image, cancellationToken);

            var text = ExtractTextUsingTesseract(tempFilePath);

            LogSuccessfulImageExtraction(text.Length);
            return text.Trim();
        }
        catch (Exception ex)
        {
            throw TranslateImageException(ex);
        }
        finally
        {
            CleanupTempFile(tempFilePath);
        }
    }

    /// <summary>
    /// Extracts text from a PDF document using iText7.
    /// </summary>
    /// <remarks>
    /// Processes up to 1000 pages. Returns an empty string on recoverable errors; cancellation and critical failures propagate.
    /// </remarks>
    public async Task<string> ExtractTextFromPdfAsync(Stream pdfStream, CancellationToken cancellationToken = default)
    {
        ValidatePdfStream(pdfStream);

        PdfReader? pdfReader = null;
        PdfDocument? pdfDocument = null;

        try
        {
            PrepareStreamForReading(pdfStream);

            if (pdfStream.Length == 0)
            {
                _logger.LogWarning("PDF stream is empty");
                return string.Empty;
            }

            if (!IsValidPdfStream(pdfStream))
            {
                _logger.LogWarning("Stream does not contain valid PDF data - no PDF header found");
                return string.Empty;
            }

            (pdfReader, pdfDocument) = CreatePdfDocuments(pdfStream);
            var numberOfPages = GetLimitedPageCount(pdfDocument);

            if (numberOfPages == 0)
            {
                _logger.LogWarning("PDF document has no pages to process");
                return string.Empty;
            }

            var extractedText = await ExtractTextFromAllPagesAsync(pdfDocument, numberOfPages, cancellationToken);

            return ProcessExtractedText(extractedText, numberOfPages);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("PDF text extraction was cancelled");
            throw;
        }
        catch (Exception ex)
        {
            return HandlePdfException(ex);
        }
        finally
        {
            ClosePdfDocuments(pdfDocument, pdfReader);
        }
    }

    /// <summary>
    /// Checks if the specified image format is supported for OCR.
    /// </summary>
    public bool IsImageFormatSupported(string? mimeType)
    {
        return SupportedImageMimeTypes.Contains(mimeType?.ToLowerInvariant() ?? string.Empty);
    }

    /// <summary>
    /// Checks if the specified MIME type is a PDF format.
    /// </summary>
    public bool IsPdfFormat(string? mimeType)
    {
        return string.Equals(mimeType, "application/pdf", StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateImageStream(Stream imageStream)
    {
        ArgumentNullException.ThrowIfNull(imageStream);

        if (!imageStream.CanRead)
        {
            throw new ArgumentException("Stream must be readable", nameof(imageStream));
        }
    }

    private void ValidateImageDimensions(Image<Rgb24> image)
    {
        if (image.Width > MaxImageWidth || image.Height > MaxImageHeight)
        {
            _logger.LogWarning("Image dimensions too large for OCR: {Width}x{Height} (max: {MaxWidth}x{MaxHeight})",
                image.Width, image.Height, MaxImageWidth, MaxImageHeight);

            throw new InvalidOperationException(
                $"Image dimensions are too large for OCR processing. Maximum dimensions are {MaxImageWidth}x{MaxImageHeight} pixels, " +
                $"but image is {image.Width}x{image.Height} pixels.");
        }
    }

    private static void PrepareStreamForReading(Stream stream)
    {
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }
    }

    private static async Task<Image<Rgb24>> LoadImageFromStreamAsync(Stream imageStream, CancellationToken cancellationToken)
    {
        return await Image.LoadAsync<Rgb24>(imageStream, cancellationToken);
    }

    private static async Task<string> SaveImageToTempFileAsync(Image<Rgb24> image, CancellationToken cancellationToken)
    {
        var tempFilePath = Path.GetTempFileName() + ".png";
        await image.SaveAsPngAsync(tempFilePath, cancellationToken);
        return tempFilePath;
    }

    private string ExtractTextUsingTesseract(string tempFilePath)
    {
        using var engine = new TesseractEngine(_tessdataPath, "eng+rus", EngineMode.Default);
        using var pix = Pix.LoadFromFile(tempFilePath);
        using var page = engine.Process(pix);
        return page.GetText();
    }

    private void LogSuccessfulImageExtraction(int textLength)
    {
        _logger.LogInformation("Successfully extracted text from image. Length: {TextLength}", textLength);
    }

    private void CleanupTempFile(string? tempFilePath)
    {
        if (string.IsNullOrEmpty(tempFilePath))
        {
            return;
        }

        try
        {
            if (File.Exists(tempFilePath))
            {
                File.Delete(tempFilePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete temporary file: {TempFilePath}", tempFilePath);
        }
    }

    private void EnsureTessdataExists()
    {
        CreateTessdataDirectoryIfMissing();
        ValidateLanguageDataFiles();
    }

    private void CreateTessdataDirectoryIfMissing()
    {
        if (!Directory.Exists(_tessdataPath))
        {
            Directory.CreateDirectory(_tessdataPath);
            _logger.LogWarning("Tessdata directory created at {Path}. Please ensure Tesseract language data files are placed here.", _tessdataPath);
        }
    }

    private void ValidateLanguageDataFiles()
    {
        var engTrainedDataPath = Path.Combine(_tessdataPath, "eng.traineddata");
        var rusTrainedDataPath = Path.Combine(_tessdataPath, "rus.traineddata");

        if (!File.Exists(engTrainedDataPath))
        {
            _logger.LogWarning("English language data file not found at {Path}. OCR functionality may not work properly.", engTrainedDataPath);
        }

        if (!File.Exists(rusTrainedDataPath))
        {
            _logger.LogWarning("Russian language data file not found at {Path}. Russian text recognition will not work.", rusTrainedDataPath);
        }
    }

    private static void ValidatePdfStream(Stream pdfStream)
    {
        ArgumentNullException.ThrowIfNull(pdfStream);

        if (!pdfStream.CanRead)
        {
            throw new ArgumentException("Stream must be readable", nameof(pdfStream));
        }
    }

    private bool IsValidPdfStream(Stream pdfStream)
    {
        try
        {
            if (!pdfStream.CanSeek)
            {
                _logger.LogWarning("Cannot validate PDF stream - stream is not seekable");
                return true;
            }

            var originalPosition = pdfStream.Position;
            pdfStream.Position = 0;

            var buffer = new byte[8];
            var bytesRead = pdfStream.Read(buffer, 0, buffer.Length);

            pdfStream.Position = originalPosition;

            if (bytesRead < 4)
            {
                _logger.LogWarning("Stream is too short to be a valid PDF file");
                return false;
            }

            var header = System.Text.Encoding.ASCII.GetString(buffer, 0, 4);
            var isValid = header.Equals("%PDF", StringComparison.OrdinalIgnoreCase);

            if (!isValid)
            {
                _logger.LogWarning("Invalid PDF header found: {Header}", header);
            }

            return isValid;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error validating PDF stream, assuming invalid");
            return false;
        }
    }

    private (PdfReader reader, PdfDocument document) CreatePdfDocuments(Stream pdfStream)
    {
        PdfReader? pdfReader = null;
        PdfDocument? pdfDocument = null;

        try
        {
            _logger.LogDebug("Creating PDF reader from stream. Length: {StreamLength}, Position: {StreamPosition}, CanSeek: {CanSeek}",
                pdfStream.Length, pdfStream.Position, pdfStream.CanSeek);

            pdfReader = new PdfReader(pdfStream);
            pdfReader.SetUnethicalReading(true);

            pdfDocument = new PdfDocument(pdfReader);

            _logger.LogDebug("Successfully created PDF document with {PageCount} pages", pdfDocument.GetNumberOfPages());
            return (pdfReader, pdfDocument);
        }
        catch (Exception ex)
        {
            SafeClosePdfResources(pdfDocument, pdfReader);
            throw TranslatePdfCreationException(ex, pdfStream);
        }
    }

    private int GetLimitedPageCount(PdfDocument pdfDocument)
    {
        try
        {
            var numberOfPages = pdfDocument.GetNumberOfPages();

            if (numberOfPages <= 0)
            {
                _logger.LogWarning("PDF document has no pages or invalid page count: {PageCount}", numberOfPages);
                return 0;
            }

            const int maxPages = 1000;
            if (numberOfPages > maxPages)
            {
                _logger.LogWarning("PDF has {PageCount} pages, limiting to first {MaxPages} pages", numberOfPages, maxPages);
                return maxPages;
            }

            return numberOfPages;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get page count from PDF document");
            return 0;
        }
    }

    private async Task<string> ExtractTextFromAllPagesAsync(PdfDocument pdfDocument, int numberOfPages, CancellationToken cancellationToken)
    {
        if (numberOfPages <= 0)
        {
            _logger.LogWarning("No pages to process in PDF document");
            return string.Empty;
        }

        var textBuilder = new System.Text.StringBuilder();

        var pageNumber = 1;
        while (pageNumber <= numberOfPages)
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var pageText = ExtractTextFromSinglePage(pdfDocument, pageNumber);
                AppendPageText(textBuilder, pageText, pageNumber);

                await YieldControlPeriodically(pageNumber, cancellationToken);
                pageNumber++;
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("PDF text extraction cancelled at page {PageNumber} of {TotalPages}", pageNumber, numberOfPages);
                throw;
            }
            catch (Exception ex)
            {
                HandlePageLoopException(ex, ref pageNumber, numberOfPages);
            }
        }

        return textBuilder.ToString();
    }

    private string ExtractTextFromSinglePage(PdfDocument pdfDocument, int pageNumber)
    {
        try
        {
            var page = pdfDocument.GetPage(pageNumber);
            if (page == null)
            {
                _logger.LogWarning("Page {PageNumber} is null or invalid", pageNumber);
                return string.Empty;
            }

            var strategy = new SimpleTextExtractionStrategy();
            var text = PdfTextExtractor.GetTextFromPage(page, strategy);

            return text ?? string.Empty;
        }
        catch (Exception ex) when (!IsCriticalException(ex))
        {
            _logger.LogWarning(ex, "Failed to extract text from page {PageNumber}, returning empty string", pageNumber);
            return string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Critical failure while processing page {PageNumber}", pageNumber);
            throw;
        }
    }

    private void AppendPageText(System.Text.StringBuilder textBuilder, string pageText, int pageNumber)
    {
        if (!string.IsNullOrWhiteSpace(pageText))
        {
            textBuilder.AppendLine(pageText);
            _logger.LogDebug("Successfully extracted text from page {PageNumber}", pageNumber);
        }
        else
        {
            _logger.LogDebug("Page {PageNumber} contains no extractable text", pageNumber);
        }
    }

    private static async Task YieldControlPeriodically(int pageNumber, CancellationToken cancellationToken)
    {
        if (pageNumber % 10 == 0)
        {
            await Task.Delay(1, cancellationToken);
        }
    }

    private string ProcessExtractedText(string extractedText, int numberOfPages)
    {
        var trimmedText = extractedText.Trim();

        if (string.IsNullOrWhiteSpace(trimmedText))
        {
            _logger.LogWarning("No text extracted from PDF, document might be image-based or corrupted");
            return string.Empty;
        }

        _logger.LogInformation("Successfully extracted text from PDF. Pages: {PageCount}, Text length: {TextLength}",
            numberOfPages, trimmedText.Length);

        return trimmedText;
    }

    private Exception TranslateImageException(Exception ex)
    {
        switch (ex)
        {
            case OperationCanceledException:
                _logger.LogWarning("Image text extraction was cancelled");
                return ex;
            case UnauthorizedAccessException:
                _logger.LogError(ex, "Access denied while processing image file");
                return new InvalidOperationException("Access denied while processing image file", ex);
            case DirectoryNotFoundException:
                _logger.LogError(ex, "Tessdata directory not found");
                return new InvalidOperationException("OCR engine configuration error: tessdata directory not found", ex);
            default:
                _logger.LogError(ex, "Error extracting text from image");
                return new InvalidOperationException("Failed to extract text from image", ex);
        }
    }

    private string HandlePdfException(Exception ex)
    {
        switch (ex)
        {
            case InvalidOperationException invalidOpEx when invalidOpEx.InnerException?.GetType().Name.Contains("Pdf") == true:
                _logger.LogWarning(invalidOpEx, "PDF processing failed - file might be corrupted or not a valid PDF");
                return string.Empty;
            case UnauthorizedAccessException unauthorized:
                _logger.LogWarning(unauthorized, "PDF is password-protected or access denied");
                return string.Empty;
            case IOException ioEx:
                _logger.LogError(ioEx, "I/O error during PDF text extraction - stream might be corrupted");
                return string.Empty;
            default:
                _logger.LogError(ex, "Unexpected error during PDF text extraction");
                return string.Empty;
        }
    }

    private Exception TranslatePdfCreationException(Exception ex, Stream pdfStream)
    {
        switch (ex)
        {
            case iText.IO.Exceptions.IOException ioEx when ioEx.Message.Contains("PDF header not found"):
                _logger.LogWarning("Invalid PDF file - PDF header not found. Stream length: {StreamLength}", pdfStream.Length);
                return new InvalidOperationException("File is not a valid PDF document", ioEx);
            case iText.Kernel.Exceptions.PdfException pdfEx:
                _logger.LogWarning(pdfEx, "PDF structure error: {ErrorMessage}. Stream length: {StreamLength}",
                    pdfEx.Message, pdfStream.Length);
                return new InvalidOperationException("PDF file has structural errors and cannot be processed", pdfEx);
            case IOException ioEx:
                _logger.LogError(ioEx, "I/O error reading PDF stream. Stream length: {StreamLength}, Position: {Position}",
                    pdfStream.Length, pdfStream.Position);
                return new InvalidOperationException("I/O error reading PDF stream. The stream might be incomplete or corrupted.", ioEx);
            default:
                _logger.LogError(ex, "Failed to create PDF documents from stream. Stream length: {StreamLength}", pdfStream.Length);
                return new InvalidOperationException("Failed to initialize PDF reader. The file might be corrupted or not a valid PDF.", ex);
        }
    }

    private static bool IsCriticalException(Exception ex)
    {
        return ex is OutOfMemoryException or
               AccessViolationException or
               StackOverflowException or
               AppDomainUnloadedException or
               BadImageFormatException;
    }

    private void HandlePageLoopException(Exception ex, ref int pageNumber, int totalPages)
    {
        if (IsCriticalException(ex))
        {
            _logger.LogError(ex, "Critical error encountered, stopping PDF processing at page {PageNumber}", pageNumber);
            pageNumber = totalPages + 1;
            return;
        }

        _logger.LogWarning(ex, "Failed to process page {PageNumber} of {TotalPages}, continuing with next page", pageNumber, totalPages);
        pageNumber++;
    }

    private static void SafeClosePdfResources(PdfDocument? pdfDocument, PdfReader? pdfReader)
    {
        try
        {
            pdfDocument?.Close();
        }
        catch (Exception)
        {
            // Ignore errors during resource cleanup
        }

        try
        {
            pdfReader?.Close();
        }
        catch (Exception)
        {
            // Ignore errors during resource cleanup
        }
    }

    private static void ClosePdfDocuments(PdfDocument? pdfDocument, PdfReader? pdfReader)
    {
        SafeClosePdfResources(pdfDocument, pdfReader);
    }
}
