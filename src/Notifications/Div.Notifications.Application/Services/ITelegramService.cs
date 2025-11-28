using Div.Common.Models.Responses;
using Div.Notifications.Application.Models;

namespace Div.Notifications.Application.Services;

/// <summary>
/// Defines the contract for the Telegram integration management service.
/// </summary>
public interface ITelegramService
{
    /// <summary>
    /// Generates a deep link for linking the user's Telegram account.
    /// </summary>
    Task<ApiResponse<TelegramLinkResponse>> GenerateTelegramLinkAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes the /start command from the Telegram bot to link the user's account.
    /// </summary>
    Task<ApiResponse> ProcessStartCommandAsync(string messageText, long chatId, CancellationToken cancellationToken = default);
}