using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Services;

/// <summary>
///     Brings back a Cuddlefish that the world still has but no game shows any more (<see cref="CuteFishOwners.TryFindMissing" />): the players who have its place loaded get it again, where it was last.
/// </summary>
internal sealed class CuteFishWatchService(CuteFishOwners cuteFishOwners, EntityRegistry entityRegistry, PlayerManager playerManager, IPacketSender packetSender, ILogger<CuteFishWatchService> logger) : BackgroundService
{
    private readonly CuteFishOwners cuteFishOwners = cuteFishOwners;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly PlayerManager playerManager = playerManager;
    private readonly IPacketSender packetSender = packetSender;
    private readonly ILogger<CuteFishWatchService> logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(TimeSpan.FromSeconds(2));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await BringBackMissingAsync();
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.ZLogWarning(ex, $"Looking for missing Cuddlefish failed");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // the server stops
        }
    }

    private async Task BringBackMissingAsync()
    {
        foreach (NitroxId fishId in cuteFishOwners.OwnedFish())
        {
            if (!entityRegistry.TryGetEntityById(fishId, out WorldEntity? fish) ||
                !cuteFishOwners.TryFindMissing(fish, playerManager.GetConnectedPlayers(), Environment.TickCount64, out List<Models.Player> viewers, out SimulatedEntity? simulation))
            {
                continue;
            }

            await packetSender.SendPacketToAllAsync(new SimulationOwnershipChange([simulation]));
            foreach (Models.Player viewer in viewers)
            {
                await packetSender.SendPacketAsync(new SpawnEntities(fish, simulation, true), viewer.SessionId);
            }
        }
    }
}
