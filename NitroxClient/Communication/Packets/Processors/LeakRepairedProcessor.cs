using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class LeakRepairedProcessor : IClientPacketProcessor<LeakRepaired>
{
    public Task Process(ClientProcessorContext context, LeakRepaired packet)
    {
        if (NitroxEntity.TryGetComponentFrom(packet.BaseId, out BaseLeakManager baseLeakManager))
        {
            // Repaired by another player, or a leftover crack of a removed piece that the server dropped
            Log.Info($"[BaseCracks] crack {packet.LeakId} on base {packet.BaseId} at {baseLeakManager.DescribeCell(packet.RelativeCell.ToUnity())} is gone (repaired elsewhere or removed by the server)");
            baseLeakManager.HealLeakToMax(packet.RelativeCell.ToUnity());
        }
        return Task.CompletedTask;
    }
}
