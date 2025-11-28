using Microsoft.Extensions.Hosting;

namespace Div.TestSupport;

public static class BackgroundServiceTestHost
{
    public static async Task RunUntilAsync(
        BackgroundService service,
        Func<bool> condition,
        TimeSpan? timeout = null,
        TimeSpan? pollInterval = null)
    {
        var waitTimeout = timeout ?? TimeSpan.FromSeconds(3);
        var interval = pollInterval ?? TimeSpan.FromMilliseconds(20);

        using var cts = new CancellationTokenSource(waitTimeout);
        await service.StartAsync(cts.Token);

        var startedAt = DateTime.UtcNow;
        while (!condition())
        {
            if (DateTime.UtcNow - startedAt >= waitTimeout)
            {
                throw new TimeoutException("Condition was not reached before the timeout.");
            }

            await Task.Delay(interval);
        }

        cts.Cancel();
        await service.StopAsync(CancellationToken.None);

        switch (service)
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }
}
