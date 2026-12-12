using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
/// A player let go of the camera of a scanner room's dock (out in the water, or back in its dock): the server stores it in the room's <see cref="MapRoomMetadata" /> and the other players put
/// their copy of that camera there.
/// </summary>
[Serializable]
public class MapRoomCameraMoved : Packet
{
    public NitroxId RoomId { get; }
    public MapRoomMetadata.CameraState State { get; }

    public MapRoomCameraMoved(NitroxId roomId, MapRoomMetadata.CameraState state)
    {
        RoomId = roomId;
        State = state;
    }
}
