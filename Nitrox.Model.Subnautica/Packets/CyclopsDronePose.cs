using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Networking;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
/// Where the pilot of a Cyclops' Scout Drone has it now, and whether its lights are on, a few times a second while it flies (docs/coop/VEHICLE_UPGRADES.md, station 4). The drone is no entity of the world: every
/// client makes its own copy when the server says it was launched and removes it when the server says it ended (<see cref="CyclopsDroneSeat" />). The server passes this on only from the pilot of that Cyclops; the
/// others move their copy there and show its lights. Not stored.
/// </summary>
[Serializable]
public class CyclopsDronePose : Packet
{
    public NitroxId CyclopsId { get; }

    public NitroxVector3 Position { get; }

    public NitroxQuaternion Rotation { get; }

    /// <summary>Whether the pilot has the drone's lights on (the pilot can switch them); the others' copies show the same.</summary>
    public bool LightsOn { get; }

    public CyclopsDronePose(NitroxId cyclopsId, NitroxVector3 position, NitroxQuaternion rotation, bool lightsOn)
    {
        CyclopsId = cyclopsId;
        Position = position;
        Rotation = rotation;
        LightsOn = lightsOn;
        DeliveryMethod = NitroxDeliveryMethod.DeliveryMethod.UNRELIABLE_SEQUENCED;
        UdpChannel = UdpChannelId.MOVEMENTS;
    }
}
