using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic.Drone;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>
/// The server says who flies the Scout Drone of a Cyclops and for how long, when it ended and the cooldown, refuses this client's launch, or asks this client (the Cyclops' simulator) to pay a launch (<see cref="DroneSeats.OnPacket" />).
/// </summary>
internal sealed class CyclopsDroneSeatProcessor : IClientPacketProcessor<CyclopsDroneSeat>
{
    public Task Process(ClientProcessorContext context, CyclopsDroneSeat packet)
    {
        DroneSeats.OnPacket(packet);
        return Task.CompletedTask;
    }
}
