using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>Shared scanner room cameras, step 2 (<see cref="ScannerRoomCameraFlight" />).</summary>
internal sealed class MapRoomCameraPoseProcessor : IClientPacketProcessor<MapRoomCameraPose>
{
    public Task Process(ClientProcessorContext context, MapRoomCameraPose packet)
    {
        ScannerRoomCameraFlight.PoseReceived(packet);
        return Task.CompletedTask;
    }
}
