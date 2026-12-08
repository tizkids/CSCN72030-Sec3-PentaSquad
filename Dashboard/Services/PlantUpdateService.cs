namespace Dashboard.Services;

/// <summary>Moves the plant forward and saves its readings every 2 seconds while the app runs.</summary>
public sealed class PlantUpdateService(ColdStoragePlant plant, ILogger<PlantUpdateService> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                plant.Tick();
            }
            catch (Exception e)
            {
                // Keep running: one bad reading should not stop the dashboard.
                logger.LogError(e, "Plant update failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
