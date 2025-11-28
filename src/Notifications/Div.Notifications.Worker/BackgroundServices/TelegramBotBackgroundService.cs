using Div.Notifications.Application.Services;

namespace Div.Notifications.Worker.BackgroundServices;

public sealed class TelegramBotBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<TelegramBotBackgroundService> logger)
    : BackgroundService
{
    private TelegramBotApiService? _telegramBotApiService;
    private IServiceScope? _serviceScope;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Telegram Bot Background Service starting");

        _serviceScope = scopeFactory.CreateScope();
        _telegramBotApiService = _serviceScope.ServiceProvider.GetRequiredService<TelegramBotApiService>();

        try
        {
            await _telegramBotApiService.Start(cancellationToken);
            logger.LogInformation("Telegram Bot API started successfully");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to start Telegram Bot API");
            _serviceScope?.Dispose();
            _serviceScope = null;
            throw;
        }

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Telegram Bot Background Service is running");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Telegram Bot Background Service is stopping");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Telegram Bot Background Service stopping");

        _serviceScope?.Dispose();
        _serviceScope = null;

        await base.StopAsync(cancellationToken);
        logger.LogInformation("Telegram Bot Background Service stopped");
    }
}
