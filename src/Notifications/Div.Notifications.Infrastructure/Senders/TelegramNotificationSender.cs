using System.Net.Http.Json;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Senders;

public sealed class TelegramNotificationSender(
    HttpClient httpClient,
    IOptions<TelegramSettings> options,
    ILogger<TelegramNotificationSender> logger) : INotificationSender
{
    public NotificationType Type => NotificationType.Telegram;
    
    public async Task<bool> SendAsync(
        NotificationEntity notification,
        CancellationToken cancellationToken)
    {
        var url = $"{options.Value.ApiUrl}/bot{options.Value.BotToken}/sendMessage";

        var payload = new
        {
            chat_id = notification.Destination,
            text = notification.Content
        };
    
        try
        {
            var response = await httpClient.PostAsJsonAsync(url, payload, cancellationToken);
            response.EnsureSuccessStatusCode();
            logger.LogInformation("Telegram message was sent to user {UserId}", notification.UserId);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send telegram message to {Username}", notification.UserId);
            return false;
        }
    }
}