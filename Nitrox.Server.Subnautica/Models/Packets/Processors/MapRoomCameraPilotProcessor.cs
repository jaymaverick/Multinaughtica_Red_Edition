using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
/// A player took control of a scanner room's dock camera, or let go of it (<see cref="ScannerRoomCameraPilots" />): one pilot per camera. Everybody hears who flies it; a player who asks for a camera
/// someone else flies is refused and lets go of it on their client.
/// </summary>
internal sealed class MapRoomCameraPilotProcessor(ScannerRoomCameraPilots pilots, EntityRegistry entityRegistry, ILogger<MapRoomCameraPilotProcessor> logger) : IAuthPacketProcessor<MapRoomCameraPilot>
{
    private readonly ScannerRoomCameraPilots pilots = pilots;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<MapRoomCameraPilotProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, MapRoomCameraPilot packet)
    {
        if (packet.RoomId == null || !MapRoomMetadata.IsValidDock(packet.Dock))
        {
            return;
        }
        ScannerRoomCameraPilots.Camera camera = new(packet.RoomId, packet.Dock);
        switch (packet.Message)
        {
            case MapRoomCameraPilotMessage.Take:
                if (!entityRegistry.TryGetEntityById(packet.RoomId, out MapRoomEntity? _))
                {
                    logger.ZLogWarning($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} took control of the camera of dock {packet.Dock} of room {packet.RoomId}, which the server doesn't know as a scanner room: ignored");
                    return;
                }
                if (!pilots.TryTake(camera, context.Sender.SessionId, context.Sender.Name, out ScannerRoomCameraPilots.Pilot holder, out IReadOnlyList<ScannerRoomCameraPilots.Pilot> leftBehind))
                {
                    logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} can't fly the camera of dock {packet.Dock} of room {packet.RoomId}: {holder.Name} flies it");
                    await context.SendAsync(new MapRoomCameraPilot(MapRoomCameraPilotMessage.Refused, packet.RoomId, packet.Dock, holder.Session, holder.Name), context.Sender.SessionId);
                    return;
                }
                foreach (ScannerRoomCameraPilots.Pilot old in leftBehind)
                {
                    await context.SendToAllAsync(ScannerRoomCameraPilots.Released(old));
                }
                logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} flies the camera of dock {packet.Dock} of room {packet.RoomId}");
                await context.SendToAllAsync(ScannerRoomCameraPilots.Flown(holder));
                break;
            case MapRoomCameraPilotMessage.Release:
                if (pilots.Release(camera, context.Sender.SessionId, out ScannerRoomCameraPilots.Pilot released))
                {
                    logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {context.Sender.Name} stopped flying the camera of dock {packet.Dock} of room {packet.RoomId}");
                    await context.SendToAllAsync(ScannerRoomCameraPilots.Released(released));
                }
                break;
            default:
                // Flown, Released and Refused are the server's own
                return;
        }
    }
}
