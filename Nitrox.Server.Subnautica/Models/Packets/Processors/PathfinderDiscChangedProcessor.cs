using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     The discs of the Pathfinder Tools (<see cref="PathfinderDiscChanged" />, docs/coop/PATHFINDER.md): a player says that they threw a disc, that a disc came to rest or that they took the discs of a tool
///     back. The server checks that it can be true (the tool is a Pathfinder Tool that the server knows, the place is in the world, the tool has room), keeps the books in <see cref="PathfinderDiscRegistry" />
///     and passes it on to everybody else, who draw the discs. A throw that is refused stays on the thrower's screen only, as in the game without Nitrox.
/// </summary>
internal sealed class PathfinderDiscChangedProcessor(PathfinderDiscRegistry registry, EntityRegistry entityRegistry, ILogger<PathfinderDiscChangedProcessor> logger) : IAuthPacketProcessor<PathfinderDiscChanged>
{
    private const string LOG_TAG = "[Pathfinder]";

    private readonly PathfinderDiscRegistry registry = registry;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<PathfinderDiscChangedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, PathfinderDiscChanged packet)
    {
        Player sender = context.Sender;
        if (packet.ReelId == null || !sender.IsOnline)
        {
            return;
        }
        if (!IsPathfinder(packet.ReelId))
        {
            logger.ZLogInformation($"{LOG_TAG} {sender.Name} sent {packet.Change} for {packet.ReelId}, which is not a Pathfinder Tool the server knows; ignored");
            return;
        }

        switch (packet.Change)
        {
            case PathfinderDiscChange.Placed:
                await ProcessPlacedAsync(context, packet);
                break;
            case PathfinderDiscChange.Settled:
                if (packet.DiscId != null && IsValidPosition(packet.Position) && registry.TrySettle(packet.ReelId, packet.DiscId, packet.Position, out PathfinderDiscRegistry.Disc? settled) && settled != null)
                {
                    await context.SendToOthersAsync(new PathfinderDiscChanged(PathfinderDiscChange.Settled, packet.ReelId, packet.DiscId, settled.Position, settled.Rotation, NitroxVector3.Zero, false, sender.Name));
                }
                break;
            case PathfinderDiscChange.Cleared:
                int cleared = registry.Clear(packet.ReelId);
                if (cleared > 0)
                {
                    logger.ZLogInformation($"{LOG_TAG} {sender.Name} took back the {cleared} discs of Pathfinder Tool {packet.ReelId}");
                    await context.SendToOthersAsync(new PathfinderDiscChanged(PathfinderDiscChange.Cleared, packet.ReelId, new NitroxId(), NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.Zero, false, sender.Name));
                }
                break;
        }
    }

    private async Task ProcessPlacedAsync(AuthProcessorContext context, PathfinderDiscChanged packet)
    {
        Player sender = context.Sender;
        NitroxVector3 push = packet.ThrowDirection;
        if (packet.DiscId == null || !IsValidPosition(packet.Position) || !PathfinderDiscRules.IsValidThrow(push.X, push.Y, push.Z))
        {
            logger.ZLogInformation($"{LOG_TAG} {sender.Name}'s disc for Pathfinder Tool {packet.ReelId} is not a place in the world; refused");
            return;
        }
        // The thrower is the sender, whatever the packet said
        PathfinderDiscRegistry.Disc disc = new(packet.DiscId, packet.Position, packet.Rotation, sender.Name);
        if (!registry.TryPlace(packet.ReelId, disc, out bool isNew, out bool first))
        {
            logger.ZLogInformation($"{LOG_TAG} {sender.Name}'s disc for Pathfinder Tool {packet.ReelId} was refused (the tool has {registry.Count(packet.ReelId)} discs out, or the disc id is taken); only {sender.Name} sees it");
            return;
        }
        if (!isNew)
        {
            return;
        }
        logger.ZLogInformation($"{LOG_TAG} {sender.Name} threw disc {registry.Count(packet.ReelId)} of Pathfinder Tool {packet.ReelId} at {packet.Position}");
        await context.SendToOthersAsync(new PathfinderDiscChanged(PathfinderDiscChange.Placed, packet.ReelId, packet.DiscId, packet.Position, packet.Rotation, push, first, sender.Name));
    }

    private bool IsPathfinder(NitroxId id)
    {
        return entityRegistry.TryGetEntityById(id, out Entity? entity) && PathfinderDiscRules.IsPathfinder(entity.TechType?.Name);
    }

    private static bool IsValidPosition(NitroxVector3 position) => PathfinderDiscRules.IsValidPosition(position.X, position.Y, position.Z);
}
