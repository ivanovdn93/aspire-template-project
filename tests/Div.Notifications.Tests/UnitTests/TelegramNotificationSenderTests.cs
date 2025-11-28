using System.Net;
using System.Net.Http.Json;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Infrastructure.Senders;
using Div.Notifications.Infrastructure.Settings;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Notifications.Tests.UnitTests;

public sealed class TelegramNotificationSenderTests
{
    [Fact]
    public async Task SendAsync_ReturnsTrue_OnSuccess()
    {
        var handler = new FakeHandler(req =>
        {
            req.RequestUri!.ToString().Should().Contain("fake-token");
            var payload = req.Content!.ReadFromJsonAsync<Dictionary<string, string>>().Result;
            payload.Should().NotBeNull();
            payload!["chat_id"].Should().Be("123");
            payload["text"].Should().Be("hello");
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var sender = CreateSender(handler);
        var notification = new NotificationEntity(Guid.NewGuid(), "hello", NotificationType.Telegram, "123", DateTime.UtcNow);

        var result = await sender.SendAsync(notification, CancellationToken.None);

        result.Should().BeTrue();
    }

    [Fact]
    public async Task SendAsync_ReturnsFalse_OnException()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("boom"));
        var sender = CreateSender(handler);
        var notification = new NotificationEntity(Guid.NewGuid(), "hi", NotificationType.Telegram, "123", DateTime.UtcNow);

        var result = await sender.SendAsync(notification, CancellationToken.None);

        result.Should().BeFalse();
    }

    private static TelegramNotificationSender CreateSender(HttpMessageHandler handler)
    {
        var client = new HttpClient(handler);
        var options = Options.Create(new TelegramSettings
        {
            ApiUrl = "https://api.telegram.org",
            BotToken = "fake-token",
            BotUsername = "test"
        });
        var logger = Substitute.For<ILogger<TelegramNotificationSender>>();
        return new TelegramNotificationSender(client, options, logger);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _factory;

        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> factory)
        {
            _factory = factory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_factory(request));
        }
    }
}
