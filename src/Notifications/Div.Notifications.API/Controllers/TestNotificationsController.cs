using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Notifications.API.Requests;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Infrastructure.Senders;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Div.Notifications.API.Controllers;

[Authorize(Policy = nameof(UserRole.Admin))]
[ApiController]
[Route("api/test")]
public sealed class TestNotificationsController(
    EmailNotificationSender emailNotificationSender,
    TelegramNotificationSender telegramNotificationSender,
    IDateTimeProvider dateTimeProvider) : ControllerBase
{
    /// <summary>
    /// Send test email notification
    /// </summary>
    /// <param name="request">Test email request containing recipient email and message</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Success message or error response</returns>
    /// <response code="200">Test email notification sent successfully</response>
    /// <response code="400">Error occurred during email sending</response>
    [HttpPost("email")]
    public async Task<IActionResult> TestEmail([FromBody] TestEmailRequest request, CancellationToken cancellationToken)
    {
        var notification = new NotificationEntity(
            Guid.Empty,
            request.Message,
            NotificationType.Email,
            request.RecipientEmail,
            dateTimeProvider.UtcNow);
        
        var response = await emailNotificationSender.SendAsync(notification, cancellationToken);

        if (!response)
        {
            return BadRequest("An error occurred while sending email");
        }

        return Ok("Test email notification sent");
    }

    /// <summary>
    /// Send test Telegram notification
    /// </summary>
    /// <param name="request">Test Telegram request containing Telegram ID and message</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Success message or error response</returns>
    /// <response code="200">Test Telegram notification sent successfully</response>
    /// <response code="400">Error occurred during Telegram notification sending</response>
    [HttpPost("telegram")]
    public async Task<IActionResult> TestTelegram([FromBody] TestTelegramRequest request, CancellationToken cancellationToken)
    {
        var notification = new NotificationEntity(
            Guid.Empty,
            request.Message,
            NotificationType.Telegram,
            request.TelegramId,
            dateTimeProvider.UtcNow);
        
        var response = await telegramNotificationSender.SendAsync(notification, cancellationToken);

        if (!response)
        {
            return BadRequest("An error occurred while sending Telegram notification");
        }

        return Ok("Test Telegram notification sent");
    }
}
