using System.Net;
using System.Net.Mail;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Senders;

public sealed class EmailNotificationSender(
    IOptions<SmtpSettings> options,
    ILogger<EmailNotificationSender> logger) : INotificationSender
{
    public NotificationType Type => NotificationType.Email;
    
    public async Task<bool> SendAsync(
        NotificationEntity notification,
        CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(options.Value.Server, options.Value.Port);
        client.EnableSsl = true;
        client.Credentials = new NetworkCredential(
            options.Value.Username,
            options.Value.Password);

        using var mail = new MailMessage(
            from: options.Value.FromAddress,
            to: notification.Destination,
            subject: "New message",
            body: notification.Content);

        try
        {
            await client.SendMailAsync(mail, cancellationToken);
            logger.LogInformation("Email sent to {Email}", notification.Destination);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {Email}", notification.Destination);
            return false;
        }
    }
}
