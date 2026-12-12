using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Networking;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
/// Where the pilot of a scanner room's dock camera has it now, a few times a second while it is flown (shared cameras, step 2). The server passes it on only from the camera's pilot
/// (<see cref="MapRoomCameraPilot" />); the others move their copy there. Where the camera is left is <see cref="MapRoomCameraMoved" />, which is stored; this is not.
/// </summary>
[Serializable]
public class MapRoomCameraPose : Packet
{
    public NitroxId RoomId { get; }

    public int Dock { get; }

    public NitroxVector3 Position { get; }

    public NitroxQuaternion Rotation { get; }

    /// <summary>Whether the pilot has the camera's lights on (the pilot can switch them); the others' copies show the same.</summary>
    public bool LightsOn { get; }

    public MapRoomCameraPose(NitroxId roomId, int dock, NitroxVector3 position, NitroxQuaternion rotation, bool lightsOn)
    {
        RoomId = roomId;
        Dock = dock;
        Position = position;
        Rotation = rotation;
        LightsOn = lightsOn;
        DeliveryMethod = NitroxDeliveryMethod.DeliveryMethod.UNRELIABLE_SEQUENCED;
        UdpChannel = UdpChannelId.MOVEMENTS;
    }
}
