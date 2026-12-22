using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class CuteFishPlayChangedProcessor : IClientPacketProcessor<CuteFishPlayChanged>
{
    public Task Process(ClientProcessorContext context, CuteFishPlayChanged packet)
    {
        // The fish may not be loaded here
        if (NitroxEntity.TryGetComponentFrom(packet.Id, out CuteFish cuteFish))
        {
            CuteFishPlayHold.SetPlayedByOther(cuteFish, packet.Playing);
        }
        return Task.CompletedTask;
    }
}
