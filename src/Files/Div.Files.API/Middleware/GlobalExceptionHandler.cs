using System.Net;
using System.Text.Json;
using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Files.Domain.Exceptions;

namespace Div.Files.API.Middleware;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An unhandled exception occurred: {ExceptionType} - {Message}",
                ex.GetType().FullName, ex.Message);

            if (!context.Response.HasStarted)
            {
                await HandleExceptionAsync(context, ex);
            }
            else
            {
                logger.LogWarning("Response has already started, cannot send error response");
            }
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var response = context.Response;
        response.ContentType = "application/json";

        var apiResponse = exception switch
        {
            StorageException storageEx => CreateStorageErrorResponse(storageEx, response),
            OperationCanceledException => CreateCancelledResponse(response),
            InvalidOperationException invalidOpEx when invalidOpEx.InnerException?.GetType().Name.Contains("Pdf") == true => CreatePdfErrorResponse(invalidOpEx, response),
            System.Net.Sockets.SocketException socketEx => CreateNetworkErrorResponse(socketEx, response),
            System.IO.IOException ioEx => CreateIOErrorResponse(ioEx, response),
            ArgumentException argEx => CreateArgumentErrorResponse(argEx, response),
            TimeoutException timeoutEx => CreateTimeoutErrorResponse(timeoutEx, response),
            _ => CreateGenericErrorResponse(exception, response)
        };

        var jsonResponse = JsonSerializer.Serialize(apiResponse, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await response.WriteAsync(jsonResponse);
    }

    private ApiResponse CreateStorageErrorResponse(StorageException storageEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;

        var errorCode = storageEx.InnerException switch
        {
            System.Net.Sockets.SocketException => ErrorCodes.NetworkError,
            System.IO.IOException => ErrorCodes.IoError,
            TimeoutException => ErrorCodes.TimeoutError,
            _ => ErrorCodes.StorageError
        };

        logger.LogError(storageEx, "Storage error occurred: {ErrorCode}", errorCode);

        return new ApiResponse
        {
            Error = new ErrorResponse(errorCode)
        };
    }

    private ApiResponse CreateCancelledResponse(HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.RequestTimeout;

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.RequestCancelled)
        };
    }

    private ApiResponse CreatePdfErrorResponse(InvalidOperationException invalidOpEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.BadRequest;

        logger.LogWarning(invalidOpEx, "PDF processing error: {ErrorMessage}", invalidOpEx.InnerException?.Message);

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.PdfProcessingError)
        };
    }

    private ApiResponse CreateNetworkErrorResponse(System.Net.Sockets.SocketException socketEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;

        logger.LogError(socketEx, "Network connection error occurred");

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.NetworkError)
        };
    }

    private ApiResponse CreateIOErrorResponse(IOException ioEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;

        logger.LogError(ioEx, "I/O error occurred");

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.IoError)
        };
    }

    private ApiResponse CreateArgumentErrorResponse(ArgumentException argEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.BadRequest;

        logger.LogWarning(argEx, "Invalid argument provided");

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.InvalidArgument)
        };
    }

    private ApiResponse CreateTimeoutErrorResponse(TimeoutException timeoutEx, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.RequestTimeout;

        logger.LogWarning(timeoutEx, "Request timeout occurred");

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.TimeoutError)
        };
    }

    private ApiResponse CreateGenericErrorResponse(Exception exception, HttpResponse response)
    {
        response.StatusCode = (int)HttpStatusCode.InternalServerError;

        logger.LogError(exception, "Unhandled exception occurred: {ExceptionType} - {Message}",
            exception.GetType().FullName, exception.Message);

        return new ApiResponse
        {
            Error = new ErrorResponse(ErrorCodes.InternalError)
        };
    }
}