using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
///     Who flies the camera of which scanner room dock (shared cameras, step 2): one pilot per camera, the first to take control wins. The others are told (<see cref="MapRoomCameraPilot" />), so that their screens
///     skip the camera and their copy follows the pilot's flight (<see cref="MapRoomCameraPose" />, passed on from the pilot only). A pilot who disconnects lets go of the camera where it was last seen, and that
///     place is stored like any let-go (<see cref="MapRoomMetadata.WithCamera" />). Kept in memory only.
/// </summary>
/// <remarks>The pilots are kept by session, by value (never by <see cref="Player" />, who may have reconnected under another session).</remarks>
internal sealed class ScannerRoomCameraPilots(IPacketSender packetSender, EntityRegistry entityRegistry, ILogger<ScannerRoomCameraPilots> logger) : ISessionCleaner
{
    internal readonly record struct Camera(NitroxId RoomId, int Dock);

    internal readonly record struct Pilot(Camera Camera, SessionId Session, string Name);

    private readonly object gate = new();
    private readonly Dictionary<Camera, Pilot> pilots = [];
    private readonly Dictionary<Camera, (NitroxVector3 Position, NitroxQuaternion Rotation, bool LightsOn)> lastPose = [];
    private readonly IPacketSender packetSender = packetSender;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly ILogger<ScannerRoomCameraPilots> logger = logger;

    /// <summary>
    ///     A player took control of a camera. Granted when nobody else flies it (again to the same pilot is fine); a player flies one camera at a time, so a camera they flew before is let go of and returned in
    ///     <paramref name="leftBehind" />. When refused, <paramref name="holder" /> is the pilot.
    /// </summary>
    public bool TryTake(Camera camera, SessionId session, string name, out Pilot holder, out IReadOnlyList<Pilot> leftBehind)
    {
        lock (gate)
        {
            if (pilots.TryGetValue(camera, out holder) && holder.Session != session)
            {
                leftBehind = [];
                return false;
            }
            leftBehind = pilots.Values.Where(pilot => pilot.Session == session && pilot.Camera != camera).ToList();
            foreach (Pilot old in leftBehind)
            {
                pilots.Remove(old.Camera);
                lastPose.Remove(old.Camera);
            }
            holder = new Pilot(camera, session, name);
            pilots[camera] = holder;
            lastPose.Remove(camera);
            return true;
        }
    }

    /// <summary>The pilot let go of the camera. False when this player was not its pilot.</summary>
    public bool Release(Camera camera, SessionId session, out Pilot released)
    {
        lock (gate)
        {
            if (!pilots.TryGetValue(camera, out released) || released.Session != session)
            {
                return false;
            }
            pilots.Remove(camera);
            lastPose.Remove(camera);
            return true;
        }
    }

    /// <summary>A pose of the camera from <paramref name="session" />: kept and passed on only when that player is its pilot.</summary>
    public bool AcceptPose(Camera camera, SessionId session, NitroxVector3 position, NitroxQuaternion rotation, bool lightsOn = false)
    {
        lock (gate)
        {
            if (!pilots.TryGetValue(camera, out Pilot pilot) || pilot.Session != session)
            {
                return false;
            }
            lastPose[camera] = (position, rotation, lightsOn);
            return true;
        }
    }

    public bool TryGetPilot(Camera camera, out Pilot pilot)
    {
        lock (gate)
        {
            return pilots.TryGetValue(camera, out pilot);
        }
    }

    /// <summary>The player is gone: the cameras they flew are let go of, each with the last pose they sent (none when no pose arrived).</summary>
    public IReadOnlyList<(Pilot Pilot, (NitroxVector3 Position, NitroxQuaternion Rotation, bool LightsOn)? Pose)> ReleaseSession(SessionId session)
    {
        lock (gate)
        {
            List<(Pilot, (NitroxVector3, NitroxQuaternion, bool)?)> released = [];
            foreach (Pilot pilot in pilots.Values.Where(pilot => pilot.Session == session).ToList())
            {
                pilots.Remove(pilot.Camera);
                (NitroxVector3, NitroxQuaternion, bool)? last = lastPose.TryGetValue(pilot.Camera, out (NitroxVector3, NitroxQuaternion, bool) pose) ? pose : null;
                released.Add((pilot, last));
                lastPose.Remove(pilot.Camera);
            }
            return released;
        }
    }

    public IReadOnlyList<Pilot> Snapshot()
    {
        lock (gate)
        {
            return pilots.Values.ToList();
        }
    }

    /// <summary>Tells a client that joined which cameras are flown, and by whom.</summary>
    public async Task SendSnapshotAsync(SessionId session)
    {
        foreach (Pilot pilot in Snapshot())
        {
            await packetSender.SendPacketAsync(Flown(pilot), session);
        }
    }

    public static MapRoomCameraPilot Flown(Pilot pilot) => new(MapRoomCameraPilotMessage.Flown, pilot.Camera.RoomId, pilot.Camera.Dock, pilot.Session, pilot.Name);

    public static MapRoomCameraPilot Released(Pilot pilot) => new(MapRoomCameraPilotMessage.Released, pilot.Camera.RoomId, pilot.Camera.Dock, pilot.Session, pilot.Name);

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        foreach ((Pilot pilot, (NitroxVector3 Position, NitroxQuaternion Rotation, bool LightsOn)? pose) in ReleaseSession(args.Session.Id))
        {
            await packetSender.SendPacketToOthersAsync(Released(pilot), pilot.Session);
            if (!pose.HasValue || !entityRegistry.TryGetEntityById(pilot.Camera.RoomId, out MapRoomEntity? room))
            {
                logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {pilot.Name} disconnected while flying the camera of dock {pilot.Camera.Dock} of room {pilot.Camera.RoomId}: let go of, its place stays as it was");
                continue;
            }
            // Where the pilot had it last is where it stays, for everybody and in the save
            MapRoomMetadata.CameraState state = new(pilot.Camera.Dock, false, pose.Value.Position, pose.Value.Rotation, pose.Value.LightsOn);
            room.Metadata = MapRoomMetadata.WithCamera(room.Metadata as MapRoomMetadata, state);
            await packetSender.SendPacketToOthersAsync(new MapRoomCameraMoved(pilot.Camera.RoomId, state), pilot.Session);
            logger.ZLogInformation($"{ScannerRoomLogRules.CAMERA_TAG} {pilot.Name} disconnected while flying the camera of dock {pilot.Camera.Dock} of room {pilot.Camera.RoomId}: left out at {pose.Value.Position}");
        }
    }
}
