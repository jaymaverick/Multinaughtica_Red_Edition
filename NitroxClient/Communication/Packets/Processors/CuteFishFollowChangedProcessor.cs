using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class CuteFishFollowChangedProcessor(CuteFishFollowers followers) : IClientPacketProcessor<CuteFishFollowChanged>
{
    private readonly CuteFishFollowers followers = followers;

    public Task Process(ClientProcessorContext context, CuteFishFollowChanged packet)
    {
        // The fish picks it up itself, whenever it is loaded (CuteFishFollowSync)
        followers.Set(packet.Id, packet.Follower);
        return Task.CompletedTask;
    }
}
