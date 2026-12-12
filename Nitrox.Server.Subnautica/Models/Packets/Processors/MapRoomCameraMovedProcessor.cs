using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
/// A player let go of the camera of a scanner room's dock: where it is (in its dock, or out at a position) is stored in the room's <see cref="MapRoomMetadata" />, which every client gets
/// with the room and after a restart, and the other players put their copy of the camera there.
/// </summary>
internal sealed class MapRoomCameraMovedProcessor(EntityRegistry entityRegistry, ScannerRoomCameraPilots pilots, ILogger<MapRoomCameraMovedProcessor> logger) : IAuthPacketProcessor<MapRoomCameraMoved>
{
    private readonly ScannerRoomCameraPilots pilots = pilots;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<MapRoomCameraMovedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, MapRoomCameraMoved packet)
    {
        MapRoomMetadata.CameraState? state = packet.State;
        if (state == null || !MapRoomMetadata.IsValidDock(state.Dock))
        {
            logger.ZLogWarning($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} moved the camera of dock {state?.Dock} of room {packet.RoomId}: no such dock, ignored");
            return;
        }
        if (!entityRegistry.TryGetEntityById(packet.RoomId, out MapRoomEntity? room))
        {
            logger.ZLogWarning($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} moved the camera of dock {state.Dock} of room {packet.RoomId}, which the server doesn't know as a scanner room: ignored");
            return;
        }

        // While another player flies the camera, theirs is the say on where it is (this let-go came from a copy that player had taken over)
        if (pilots.TryGetPilot(new ScannerRoomCameraPilots.Camera(packet.RoomId, state.Dock), out ScannerRoomCameraPilots.Pilot pilot) && pilot.Session != context.Sender.SessionId)
        {
            logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} let go of the camera of dock {state.Dock} of room {packet.RoomId}, but {pilot.Name} flies it: ignored");
            return;
        }

        room.Metadata = MapRoomMetadata.WithCamera(room.Metadata as MapRoomMetadata, state);
        logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} let go of the camera of dock {state.Dock} of room {packet.RoomId}: {(state.Docked ? "in its dock" : $"out at {state.Position}")}, stored and sent to the others");
        await context.SendToOthersAsync(packet);
    }
}
