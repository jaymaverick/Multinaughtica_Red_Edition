using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.NetworkingLayer.LiteNetLib;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class TimeChangeProcessor(TimeManager timeManager, IMultiplayerSession multiplayerSession) : IClientPacketProcessor<TimeChange>
{
    private readonly TimeManager timeManager = timeManager;
    private readonly IMultiplayerSession multiplayerSession = multiplayerSession;

    public Task Process(ClientProcessorContext context, TimeChange timeChangePacket)
    {
        // The round trip tells how long the packet should have taken, so that what it is off from that can be taken out of the clock as drift
        int roundTripMs = multiplayerSession.Client is LiteNetLibClient liteNetLibClient ? liteNetLibClient.RoundTripMs : -1;
        timeManager.ProcessUpdate(timeChangePacket, roundTripMs);
        return Task.CompletedTask;
    }
}
