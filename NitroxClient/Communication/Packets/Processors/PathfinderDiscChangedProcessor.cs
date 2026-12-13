using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
/// The server says that another player threw a disc of a Pathfinder Tool, that a disc came to rest or that the discs of a tool were taken back (<see cref="PathfinderDiscs.OnPacket" />); it also sends the discs
/// that are out to a client that joins.
/// </summary>
internal sealed class PathfinderDiscChangedProcessor : IClientPacketProcessor<PathfinderDiscChanged>
{
    public Task Process(ClientProcessorContext context, PathfinderDiscChanged packet)
    {
        PathfinderDiscs.OnPacket(packet);
        return Task.CompletedTask;
    }
}
