using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>Where the pilot of a scanner room's dock camera has it now: passed on to the others, from the camera's pilot only (<see cref="ScannerRoomCameraPilots" />). Not logged: a few times a second.</summary>
internal sealed class MapRoomCameraPoseProcessor(ScannerRoomCameraPilots pilots) : IAuthPacketProcessor<MapRoomCameraPose>
{
    private readonly ScannerRoomCameraPilots pilots = pilots;

    public async Task Process(AuthProcessorContext context, MapRoomCameraPose packet)
    {
        if (packet.RoomId == null || !MapRoomMetadata.IsValidDock(packet.Dock))
        {
            return;
        }
        if (pilots.AcceptPose(new ScannerRoomCameraPilots.Camera(packet.RoomId, packet.Dock), context.Sender.SessionId, packet.Position, packet.Rotation, packet.LightsOn))
        {
            await context.SendToOthersAsync(packet);
        }
    }
}
