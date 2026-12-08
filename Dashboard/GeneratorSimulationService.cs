using ColdStorage.Devices;

namespace Dashboard;

public sealed class GeneratorSimulationService(Generator generator) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
            generator.UpdateTick(TimeSpan.FromSeconds(1).TotalHours);
    }
}
