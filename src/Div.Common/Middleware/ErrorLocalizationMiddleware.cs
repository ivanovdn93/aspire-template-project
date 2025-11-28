using System.Diagnostics;
using System.Text.Json;
using Div.Common.Diagnostics;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Div.Common.Middleware;

/// <summary>
/// Middleware for automatic error localization in API responses.
/// Intercepts ErrorResponse and adds a localized message based on the current request culture.
/// Enhanced with global exception handling, structured logging, and observability.
/// </summary>
public sealed class ErrorLocalizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorLocalizationMiddleware> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ErrorLocalizationMiddleware(
        RequestDelegate next,
        ILogger<ErrorLocalizationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ILocalizationService localizationService)
    {
        using (var activity = CommonDiagnostics.ActivitySource.StartActivity("ErrorLocalizationMiddleware"))
        {
            activity?.SetTag("http.method", context.Request.Method);
            activity?.SetTag("http.path", context.Request.Path);

            var originalBodyStream = context.Response.Body;

            try
            {
                await using var responseBody = new MemoryStream();
                context.Response.Body = responseBody;

                try
                {
                    await _next(context);
                }
                catch (Exception ex)
                {
                    context.Response.Body = originalBodyStream;
                    await HandleExceptionAsync(context, ex, localizationService, activity);
                    return;
                }

                responseBody.Seek(0, SeekOrigin.Begin);

                if (ShouldProcessResponse(context, responseBody))
                {
                    using var reader = new StreamReader(responseBody, leaveOpen: true);
                    var responseText = await reader.ReadToEndAsync();

                    responseText = ProcessErrorResponse(
                        responseText,
                        localizationService,
                        context.Response.StatusCode,
                        activity);

                    context.Response.Body = originalBodyStream;
                    await context.Response.WriteAsync(responseText);
                }
                else
                {
                    context.Response.Body = originalBodyStream;
                    responseBody.Seek(0, SeekOrigin.Begin);
                    await responseBody.CopyToAsync(originalBodyStream);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Critical error in ErrorLocalizationMiddleware");
                context.Response.Body = originalBodyStream;

                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "application/json";

                var fallbackError = JsonSerializer.Serialize(new
                {
                    success = false,
                    error = new
                    {
                        code = "INTERNAL_ERROR",
                        message = "An unexpected error occurred."
                    }
                }, JsonOptions);

                await context.Response.WriteAsync(fallbackError);
            }
        }
    }

    private async Task HandleExceptionAsync(
        HttpContext context,
        Exception exception,
        ILocalizationService localizationService,
        Activity? activity)
    {
        _logger.LogError(exception, "Unhandled exception: {Message}", exception.Message);

        activity?.SetTag("exception.type", exception.GetType().Name);
        activity?.SetTag("exception.message", exception.Message);
        activity?.SetTag("exception.stacktrace", exception.StackTrace);

        var (statusCode, errorCode) = MapExceptionToError(exception);

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var errorResponse = new ApiResponse
        {
            Success = false,
            Error = new ErrorResponse(errorCode, localizationService.GetErrorMessage(errorCode))
        };

        var json = JsonSerializer.Serialize(errorResponse, JsonOptions);
        await context.Response.WriteAsync(json);
    }

    private string ProcessErrorResponse(
        string responseText,
        ILocalizationService localizationService,
        int statusCode,
        Activity? activity)
    {
        try
        {
            using (var jsonDocument = JsonDocument.Parse(responseText))
            {
                if (!TryGetErrorCode(jsonDocument, out var errorCode) || string.IsNullOrEmpty(errorCode))
                    return responseText;

                activity?.SetTag(CommonDiagnostics.TagErrorCode, errorCode);
                activity?.SetTag("http.status_code", statusCode);

                var existingMessage = GetExistingMessage(jsonDocument);
                var localizedMessage = ShouldLocalizeMessage(existingMessage, errorCode)
                    ? localizationService.GetErrorMessage(errorCode)
                    : existingMessage ?? errorCode;

                var modifiedResponse = new
                {
                    success = false,
                    error = new
                    {
                        code = errorCode,
                        message = localizedMessage
                    }
                };

                return JsonSerializer.Serialize(modifiedResponse, JsonOptions);
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse JSON response for localization");
            return responseText;
        }
    }

    private static bool ShouldProcessResponse(HttpContext context, Stream responseBody)
    {
        return responseBody.Length > 0
            && context.Response.ContentType?.Contains("application/json") == true
            && context.Response.StatusCode >= 400;
    }

    private static bool TryGetErrorCode(JsonDocument document, out string? errorCode)
    {
        errorCode = null;

        if (document.RootElement.TryGetProperty("error", out var errorElement) &&
            errorElement.ValueKind != JsonValueKind.Null)
        {
            if (errorElement.TryGetProperty("code", out var codeElement) ||
                errorElement.TryGetProperty("errorCode", out codeElement))
            {
                errorCode = codeElement.GetString();
                return !string.IsNullOrEmpty(errorCode);
            }
        }

        return false;
    }

    private static string? GetExistingMessage(JsonDocument document)
    {
        if (document.RootElement.TryGetProperty("error", out var errorElement) &&
            errorElement.TryGetProperty("message", out var messageElement) &&
            messageElement.ValueKind == JsonValueKind.String)
        {
            return messageElement.GetString();
        }

        return null;
    }

    private static bool ShouldLocalizeMessage(string? existingMessage, string errorCode)
    {
        return string.IsNullOrEmpty(existingMessage) || existingMessage == errorCode;
    }

    private static (int StatusCode, string ErrorCode) MapExceptionToError(Exception exception)
    {
        return exception switch
        {
            ArgumentNullException or ArgumentException => (StatusCodes.Status400BadRequest, "VALIDATION_ERROR"),
            InvalidOperationException => (StatusCodes.Status400BadRequest, "INVALID_OPERATION"),
            UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "UNAUTHORIZED"),
            KeyNotFoundException => (StatusCodes.Status404NotFound, "NOT_FOUND"),
            TimeoutException => (StatusCodes.Status408RequestTimeout, "TIMEOUT"),
            OperationCanceledException => (StatusCodes.Status499ClientClosedRequest, "REQUEST_CANCELLED"),
            _ => (StatusCodes.Status500InternalServerError, "INTERNAL_ERROR")
        };
    }
}
