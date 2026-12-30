using Microsoft.Extensions.Options;

namespace StockReservation.Api.Background;

/// <summary>Runs <see cref="ReservationExpirer"/> on a fixed interval for as long as the API is running.</summary>
public sealed class ReservationExpiryService(
    IServiceScopeFactory scopeFactory,
    IOptions<ReservationExpiryOptions> options,
    ILogger<ReservationExpiryService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.IntervalSeconds));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The application is shutting down.
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        try
        {
            var batchSize = options.Value.BatchSize;
            int expired;

            // A full batch means there may be more due reservations, so keep going until the backlog is gone.
            do
            {
                using var scope = scopeFactory.CreateScope();
                var expirer = scope.ServiceProvider.GetRequiredService<ReservationExpirer>();
                expired = await expirer.ExpireDueAsync(batchSize, ct);

                if (expired > 0)
                {
                    logger.LogInformation("Expired {Count} reservations.", expired);
                }
            }
            while (expired >= batchSize);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // A failed run must not stop the job: log it and try again on the next tick.
            logger.LogError(ex, "A reservation expiry run failed. It will be retried at the next interval.");
        }
    }
}
