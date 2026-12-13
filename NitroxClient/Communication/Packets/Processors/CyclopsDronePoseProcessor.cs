using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.MonoBehaviours.Cyclops;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>Where the pilot of a Cyclops' Scout Drone has it now, and its lights: this client's copy follows (<see cref="DroneBay.OnPose" />). A Cyclops that is not loaded here has no copy to move.</summary>
internal sealed class CyclopsDronePoseProcessor : IClientPacketProcessor<CyclopsDronePose>
{
    public Task Process(ClientProcessorContext context, CyclopsDronePose packet)
    {
        DroneBay bay = DroneBay.Find(packet.CyclopsId);
        if (bay)
        {
            bay.OnPose(packet);
        }
        return Task.CompletedTask;
    }
}
