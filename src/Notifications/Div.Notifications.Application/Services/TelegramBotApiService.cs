using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Div.Notifications.Application.Services;

public sealed class TelegramBotApiService
{
    private readonly ITelegramBotClient _botClient;
    private readonly ITelegramService _telegramService;
    private readonly ILogger<TelegramBotApiService> _logger;
    private readonly ReceiverOptions _receiverOptions;

    public TelegramBotApiService(
        IOptions<TelegramSettings> options,
        ITelegramService telegramService,
        ILogger<TelegramBotApiService> logger)
    {
        _logger = logger;
        _telegramService = telegramService;
        var settings = options.Value;
        _botClient = new TelegramBotClient(settings.BotToken);
        _receiverOptions = new ReceiverOptions
        {
            AllowedUpdates = [ UpdateType.Message ]
        };
        logger.LogInformation("Telegram Bot API client created");
    }

    public async Task Start(CancellationToken cancellationToken = default)
    {
        var botInfo = await _botClient.GetMe(cancellationToken);
        using var botScope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["BotId"] = botInfo.Id,
            ["BotUsername"] = botInfo.Username,
            ["BotName"] = botInfo.FirstName
        });

        _logger.LogInformation("Telegram bot is up and running");

        _botClient.StartReceiving(UpdateHandler, ErrorHandler, _receiverOptions, cancellationToken);
    }

    private async Task UpdateHandler(ITelegramBotClient client, Update update, CancellationToken cancellationToken)
    {
        using var updateScope = _logger.BeginScope(new Dictionary<string, object?>
        {
            ["UpdateId"] = update.Id,
            ["UpdateType"] = update.Type.ToString()
        });

        try
        {
            if (update.Message is { Text: { } text, Chat.Id: var chatId } &&
                text.StartsWith("/start", StringComparison.OrdinalIgnoreCase))
            {
                using var chatScope = _logger.BeginScope(new Dictionary<string, object?>
                {
                    ["ChatId"] = chatId
                });

                var token = GetTokenFromStartCommand(text);
                if (!string.IsNullOrEmpty(token))
                {
                    var result = await _telegramService.ProcessStartCommandAsync(
                        token,
                        chatId,
                        cancellationToken);

                    if (result.Success)
                    {
                        await _botClient.SendMessage(
                            chatId: chatId,
                            text: "Notifications successfully connected!",
                            cancellationToken: cancellationToken
                        );
                    }
                }
                else
                {
                    await _botClient.SendMessage(
                        chatId: chatId,
                        text: "Use the application to connect notifications!",
                        cancellationToken: cancellationToken
                    );
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Caught error while handling Telegram update");
        }
    }

    private static string GetTokenFromStartCommand(string command)
    {
        var parts = command.Split(' ');
        return parts.Length > 1 ? parts[1] : string.Empty;
    }

    private Task ErrorHandler(ITelegramBotClient client, Exception error, CancellationToken cancellationToken)
    {
        var errorMessage = error switch
        {
            ApiRequestException ex => new Dictionary<string, object?>
            {
                ["ErrorCode"] = ex.ErrorCode,
                ["Parameters"] = ex.Parameters,
                ["ErrorMessage"] = ex.Message
            },
            _ => null
        };

        if (errorMessage is not null)
        {
            _logger.LogError(error, "Telegram API request failed {@ErrorContext}", errorMessage);
            return Task.CompletedTask;
        }

        _logger.LogError(error, "Unhandled Telegram bot error");
        return Task.CompletedTask;
    }
}
