using Div.Notifications.Application.Models;
using Div.Notifications.Application.Services;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Div.TestSupport;

namespace Div.Notifications.Tests.IntegrationTests;

public sealed class TelegramServiceTests
{
    private readonly DateTimeOffset _now = new(2024, 11, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GenerateTelegramLinkAsync_ShouldCreateTokenAndDeepLink()
    {
        await using var context = TestHelpers.CreateInMemoryContext();
        var configuration = BuildConfiguration();
        var service = new TelegramService(
            context,
            configuration,
            Substitute.For<ILogger<TelegramService>>(),
            new TestDateTimeProvider(_now));

        var userId = Guid.NewGuid();

        var response = await service.GenerateTelegramLinkAsync(userId);

        response.Success.Should().BeTrue();
        response.Data.Should().NotBeNull();
        response.Data.Should().BeOfType<TelegramLinkResponse>();
        response.Data!.DeepLink.Should().Contain("div_test_bot");
        response.Data.Token.Should().NotBeNullOrWhiteSpace();

        var tokenEntity = context.TelegramLinkingTokens.Single(t => t.UserId == userId);
        tokenEntity.Token.Should().Be(response.Data.Token);
        tokenEntity.ExpiresAt.Should().Be(_now.AddMinutes(15).UtcDateTime);
    }

    [Fact]
    public async Task ProcessStartCommandAsync_ShouldLinkUser_WhenTokenIsValid()
    {
        await using var context = TestHelpers.CreateInMemoryContext();
        var configuration = BuildConfiguration();
        var dateTimeProvider = new TestDateTimeProvider(_now);
        var service = new TelegramService(
            context,
            configuration,
            Substitute.For<ILogger<TelegramService>>(),
            dateTimeProvider);

        var userId = Guid.NewGuid();
        var token = new TelegramLinkingTokenEntity(
            userId,
            "valid-token",
            _now.UtcDateTime,
            _now.AddMinutes(10).UtcDateTime);
        context.TelegramLinkingTokens.Add(token);
        await context.SaveChangesAsync();

        var result = await service.ProcessStartCommandAsync("valid-token", 99, CancellationToken.None);

        result.Success.Should().BeTrue();
        context.TelegramUsers.Should().ContainSingle(u =>
            u.UserId == userId && u.TelegramChatId == 99);

        var updatedToken = context.TelegramLinkingTokens.Single(t => t.Token == "valid-token");
        updatedToken.IsUsed.Should().BeTrue();
        updatedToken.UsedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task ProcessStartCommandAsync_ShouldIgnoreExpiredToken()
    {
        await using var context = TestHelpers.CreateInMemoryContext();
        var configuration = BuildConfiguration();
        var dateTimeProvider = new TestDateTimeProvider(_now);
        var service = new TelegramService(
            context,
            configuration,
            Substitute.For<ILogger<TelegramService>>(),
            dateTimeProvider);

        var userId = Guid.NewGuid();
        var token = new TelegramLinkingTokenEntity(
            userId,
            "expired",
            _now.AddMinutes(-30).UtcDateTime,
            _now.AddMinutes(-1).UtcDateTime);
        context.TelegramLinkingTokens.Add(token);
        await context.SaveChangesAsync();

        var result = await service.ProcessStartCommandAsync("expired", 100, CancellationToken.None);

        result.Success.Should().BeTrue();
        context.TelegramUsers.Should().BeEmpty();
        context.TelegramLinkingTokens.Single(t => t.Token == "expired").IsUsed.Should().BeFalse();
    }

    private static IConfiguration BuildConfiguration()
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Telegram:BotUsername"] = "div_test_bot",
                ["Telegram:BotToken"] = "fake"
            })
            .Build();
    }
}
