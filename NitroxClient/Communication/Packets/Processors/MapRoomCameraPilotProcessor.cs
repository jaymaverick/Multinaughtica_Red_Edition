using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;

namespace NitroxClient.Communication.Packets.Processors;

/// <summary>Shared scanner room cameras, step 2 (<see cref="ScannerRoomCameraFlight" />).</summary>
internal sealed class MapRoomCameraPilotProcessor : IClientPacketProcessor<MapRoomCameraPilot>
{
    public Task Process(ClientProcessorContext context, MapRoomCameraPilot packet)
    {
        ScannerRoomCameraFlight.Received(packet);
        return Task.CompletedTask;
    }
}
