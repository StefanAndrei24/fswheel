using FS.Wheel.Core.Draws;

namespace FS.Wheel.Api.Draws;

internal sealed partial class DrawCompletionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<DrawCompletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var drawService = scope.ServiceProvider.GetRequiredService<IDrawService>();
                await drawService.CompleteAllDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogCompletionFailure(logger, exception);
            }
        }
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Error,
        Message = "Draw completion reconciliation failed.")]
    private static partial void LogCompletionFailure(
        ILogger logger,
        Exception exception);
}
