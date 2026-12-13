using Nitrox.Server.Subnautica.Models.GameLogic;

namespace Nitrox.Server.Subnautica.Services;

/// <summary>
///     Ends the Scout Drone launches that are over without anybody saying so (<see cref="CyclopsDroneArbiter.SweepAsync" />): a drone whose time is up and whose pilot's client did not end it (it froze), and a payment the
///     simulator never answered. The pilot's own client ends a flight on time; this is the server's backstop, twice a second.
/// </summary>
internal sealed class CyclopsDroneClockService(CyclopsDroneArbiter arbiter, ILogger<CyclopsDroneClockService> logger) : BackgroundService
{
    private readonly CyclopsDroneArbiter arbiter = arbiter;
    private readonly ILogger<CyclopsDroneClockService> logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(500));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    if (arbiter.Count > 0)
                    {
                        await arbiter.SweepAsync();
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.ZLogWarning(ex, $"The scout drone clock failed to end a launch");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // the server stops
        }
    }
}
