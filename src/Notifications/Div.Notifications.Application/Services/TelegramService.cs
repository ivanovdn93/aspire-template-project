using Div.Common.Localization;
using Div.Common.Models.Responses;
using Div.Common.Infrastructure;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using Div.Notifications.Application.Models;

namespace Div.Notifications.Application.Services;

public sealed class TelegramService(
    NotificationDbContext context,
    IConfiguration configuration,
    ILogger<TelegramService> logger,
    IDateTimeProvider dateTimeProvider)
    : ITelegramService
{
    /// <summary>
    /// Generates a deep link for linking the user's Telegram account.
    /// </summary>
    public async Task<ApiResponse<TelegramLinkResponse>> GenerateTelegramLinkAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        try
        {
            if (await IsUserAlreadyLinkedAsync(userId, cancellationToken))
            {
                return ApiResponse<TelegramLinkResponse>.Fail(new ErrorResponse(
                    ErrorCodes.UserAlreadyLinked));
            }

            var existingToken = await GetValidTokenAsync(userId, cancellationToken);
            if (existingToken != null)
            {
                return CreateLinkResponse(existingToken);
            }

            var newToken = await CreateNewTokenAsync(userId, cancellationToken);
            return CreateLinkResponse(newToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error generating Telegram Deep Link for user {UserId}", userId);
            return ApiResponse<TelegramLinkResponse>.Fail(new ErrorResponse(
                ErrorCodes.LinkGenerationFailed));
        }
    }

    /// <summary>
    /// Processes the /start command from the Telegram bot to link the user's account.
    /// </summary>
    public async Task<ApiResponse> ProcessStartCommandAsync(string token, long chatId, CancellationToken cancellationToken = default)
    {
        try
        {
            var linkingResult = await ProcessLinkingAsync(token, chatId, cancellationToken);
            return linkingResult;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing Telegram /Start command");
            return ApiResponse.Fail(new ErrorResponse(
                ErrorCodes.TelegramProcessingFailed));
        }
    }

    private async Task<bool> IsUserAlreadyLinkedAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await context.TelegramUsers
            .AnyAsync(tu => tu.UserId == userId, cancellationToken);
    }

    private async Task<TelegramLinkingTokenEntity?> GetValidTokenAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        return await context.TelegramLinkingTokens
            .FirstOrDefaultAsync(t => t.UserId == userId && !t.IsUsed && t.ExpiresAt > now, cancellationToken);
    }

    private async Task<TelegramLinkingTokenEntity> CreateNewTokenAsync(Guid userId, CancellationToken cancellationToken)
    {
        var token = GenerateSecureToken();
        var now = dateTimeProvider.UtcNow;
        var linkingToken = new TelegramLinkingTokenEntity(
            userId, 
            token, 
            createdAt: now, 
            expiresAt: now.Add(TimeSpan.FromMinutes(15)));

        context.TelegramLinkingTokens.Add(linkingToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Generated Telegram Deep Link for user {UserId} with token {Token}", userId, token);
        return linkingToken;
    }

    private ApiResponse<TelegramLinkResponse> CreateLinkResponse(TelegramLinkingTokenEntity linkingToken)
    {
        var botUsername = configuration["Telegram:BotUsername"];
        var deepLink = $"https://t.me/{botUsername}?start={linkingToken.Token}";

        return ApiResponse<TelegramLinkResponse>.Ok(new TelegramLinkResponse(
            deepLink,
            linkingToken.Token,
            linkingToken.ExpiresAt));
    }

    private async Task<ApiResponse> ProcessLinkingAsync(string token, long chatId, CancellationToken cancellationToken)
    {
        var linkingToken = await GetValidLinkingTokenAsync(token, cancellationToken);
        if (linkingToken == null)
        {
            logger.LogWarning("Invalid or expired token {Token} used for linking", token);
            return ApiResponse.Ok();
        }

        if (await IsUserAlreadyLinkedAsync(linkingToken.UserId, cancellationToken))
        {
            logger.LogWarning("User {UserId} already has Telegram linked", linkingToken.UserId);
            return ApiResponse.Ok();
        }

        await CreateUserLinkingAsync(linkingToken, chatId, cancellationToken);
        return ApiResponse.Ok();
    }

    private async Task<TelegramLinkingTokenEntity?> GetValidLinkingTokenAsync(string token, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        return await context.TelegramLinkingTokens
            .FirstOrDefaultAsync(t => t.Token == token && !t.IsUsed && now < t.ExpiresAt, cancellationToken);
    }

    private async Task CreateUserLinkingAsync(TelegramLinkingTokenEntity linkingToken, long chatId, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        var telegramUser = new TelegramUserEntity(linkingToken.UserId, chatId, linkedAt: now);
        context.TelegramUsers.Add(telegramUser);
        linkingToken.IsUsed = true;
        linkingToken.UsedAt = now;

        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Successfully linked user {UserId} with Telegram chat {ChatId}",
            linkingToken.UserId, chatId);
    }

    private static string GenerateSecureToken()
    {
        using var rng = RandomNumberGenerator.Create();
        var bytes = new byte[32];
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .Replace("=", "")
            .Substring(0, 32);
    }
}