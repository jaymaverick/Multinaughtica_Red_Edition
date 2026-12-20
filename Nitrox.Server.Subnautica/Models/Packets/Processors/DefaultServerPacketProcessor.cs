using System.Collections.Generic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class DefaultServerPacketProcessor(ILogger<DefaultServerPacketProcessor> logger) : IAuthPacketProcessor<Packet>
{
    /// <summary>
    ///     Packet types which don't have a server packet processor but should not be transmitted
    /// </summary>
    private readonly HashSet<Type> defaultPacketProcessorBlacklist =
    [
        typeof(GameModeChanged),
        typeof(DropSimulationOwnership),
        // An answer to a claim for crafting from lockers is the server's alone: relayed, a client could grant a claim to another player that took no items from the lockers
        typeof(CraftingClaimResponse),
        // The refusal of a module install is the server's alone (EntitySpawnedByClientProcessor answers the loser of a race with it): relayed, a client could make every other player's game take a
        // module of its choosing back out of a vehicle slot
        typeof(ModuleSlotRejected),
        // The route and the cooldowns of the engineer console are the server's alone (CyclopsEngineerArbiter): relayed, a client could give any Cyclops the engines route and an overdrive with no seat and no cooldown,
        // or wipe the display of the real engineer
        typeof(CyclopsEngineerState)
    ];

    private readonly ILogger<DefaultServerPacketProcessor> logger = logger;

    private readonly HashSet<Type> loggingPacketBlackList =
    [
        typeof(AnimationChangeEvent),
        typeof(PlayerMovement),
        typeof(ItemPosition),
        typeof(PlayerStats),
        typeof(StoryGoalExecuted),
        typeof(FMODAssetPacket),
        typeof(FMODCustomEmitterPacket),
        typeof(FMODCustomLoopingEmitterPacket),
        typeof(FMODStudioEmitterPacket),
        typeof(PlayerCinematicControllerCall),
        typeof(TorpedoShot),
        typeof(TorpedoHit),
        typeof(TorpedoTargetAcquired),
        typeof(StasisSphereShot),
        typeof(StasisSphereHit),
        typeof(SeaTreaderChunkPickedUp),
        typeof(ToggleLights),
        // Sent many times a second while a Prawn Suit's arm is used: they drowned the server log (4600 lines in one session for the grappling arm)
        typeof(GrapplingHookMovement),
        typeof(ExosuitArmActionPacket)
    ];

    public async Task Process(AuthProcessorContext context, Packet packet)
    {
        Type packetType = packet.GetType();
        if (!loggingPacketBlackList.Contains(packetType))
        {
            logger.ZLogDebug($"Using default packet processor for: {packet} and player #{context.Sender.SessionId}");
        }
        if (defaultPacketProcessorBlacklist.Contains(packetType))
        {
            logger.ZLogErrorOnce($"Player {context.Sender.Name} #{context.Sender.SessionId} sent a packet which is blacklisted by the server. It's likely that the said player is using a modified version of Nitrox and action could be taken accordingly.");
            return;
        }

        await context.SendToOthersAsync(packet);
    }
}
