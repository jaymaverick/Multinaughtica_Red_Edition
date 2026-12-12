using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>Another player let go of a scanner room's dock camera: this client's copy of it is put there (<see cref="ScannerRoomCameraSync" />).</summary>
internal sealed class MapRoomCameraMovedProcessor : IClientPacketProcessor<MapRoomCameraMoved>
{
    public Task Process(ClientProcessorContext context, MapRoomCameraMoved packet)
    {
        ScannerRoomCameraSync.Moved(packet.RoomId, packet.State);
        return Task.CompletedTask;
    }
}
