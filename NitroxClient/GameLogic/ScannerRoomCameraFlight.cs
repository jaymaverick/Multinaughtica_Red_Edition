using System;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
/// Shared cameras, step 2: one pilot per dock camera, and the others see it fly. Taking control of a dock camera tells the server (<see cref="MapRoomCameraPilot" />); the server says who flies which
/// camera to everybody, so that no other screen can fly it (<see cref="IsFlownByAnother" />). While flown, the pilot's client sends where the camera is (<see cref="ScannerRoomCameraPoseSender" />) and
/// every other client moves its copy there (<see cref="ScannerRoomCameraFollower" />). Where it is left is still <see cref="ScannerRoomCameraSync" />'s let-go, which the server stores.
/// </summary>
public static class ScannerRoomCameraFlight
{
    private readonly record struct Pilot(SessionId Session, string Name);

    /// <summary>Who flies which camera, as the server said (this player included).</summary>
    private static readonly Dictionary<(NitroxId Room, int Dock), Pilot> pilots = [];

    /// <summary>The camera this player flies, by room and dock (none when not flying a dock camera).</summary>
    private static (NitroxId Room, int Dock)? flying;

    private static SessionId LocalSession => NitroxServiceLocator.LocateService<IMultiplayerSession>().Reservation.SessionId;

    /// <summary>A new session: nobody flies anything yet.</summary>
    public static void Clear()
    {
        pilots.Clear();
        flying = null;
    }

    /// <summary>Another player flies this camera now (the screens of this client must not fly it).</summary>
    public static bool IsFlownByAnother(MapRoomCamera camera)
    {
        try
        {
            return pilots.Count > 0 && ScannerRoomCameraSync.TryGetSlot(camera, out NitroxId roomId, out int dock) && pilots.TryGetValue((roomId, dock), out Pilot pilot) &&
                   !ScannerRoomCameraRules.MayFly(pilot.Session == LocalSession);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>The local player took control of a camera (<c>MapRoomCamera.ControlCamera</c>): a dock camera is claimed on the server and its flight is sent from now on.</summary>
    public static void TookControl(MapRoomCamera camera)
    {
        try
        {
            if (!ScannerRoomLog.IsScannerRoomCamera(camera) || camera.TryGetNitroxId(out _) || !ScannerRoomCameraSync.TryGetSlot(camera, out NitroxId roomId, out int dock))
            {
                return;
            }
            // A camera this client followed for another player is this player's now (the server decides if two asked at once)
            if (camera.TryGetComponent(out ScannerRoomCameraFollower follower))
            {
                follower.Stop();
            }
            flying = (roomId, dock);
            NitroxServiceLocator.LocateService<IPacketSender>().Send(MapRoomCameraPilot.Take(roomId, dock));
            camera.gameObject.EnsureComponent<ScannerRoomCameraPoseSender>().Begin(roomId, dock);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not claim a camera");
        }
    }

    /// <summary>The local player let go of a camera (<c>MapRoomCamera.FreeCamera</c>): its flight is no longer sent and the server hears that nobody flies it.</summary>
    public static void LetGo(MapRoomCamera camera)
    {
        try
        {
            if (camera && camera.TryGetComponent(out ScannerRoomCameraPoseSender sender))
            {
                sender.End();
            }
            // as on the other screens: a camera nobody flies is unlit
            ScannerRoomCameraLights.Set(camera, false, "this player let go");
            if (!ScannerRoomCameraSync.TryGetSlot(camera, out NitroxId roomId, out int dock) || flying != (roomId, dock))
            {
                return;
            }
            flying = null;
            NitroxServiceLocator.LocateService<IPacketSender>().Send(MapRoomCameraPilot.Release(roomId, dock));
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not let go of a camera");
        }
    }

    /// <summary>What the server says about a camera's pilot.</summary>
    public static void Received(MapRoomCameraPilot packet)
    {
        try
        {
            if (packet.RoomId == null)
            {
                return;
            }
            (NitroxId, int) key = (packet.RoomId, packet.Dock);
            bool mine = packet.SessionId == LocalSession;
            MapRoomCamera camera = ScannerRoomCameraSync.CameraAt(packet.RoomId, packet.Dock);
            string name = $"the camera of dock {packet.Dock} of room {packet.RoomId}";
            switch (packet.Message)
            {
                case MapRoomCameraPilotMessage.Flown:
                    pilots[key] = new Pilot(packet.SessionId, packet.PlayerName);
                    if (mine)
                    {
                        return;
                    }
                    ScannerRoomLog.CameraLine($"{packet.PlayerName} flies {name}: this client follows it and its screens skip it");
                    // This player had it too (both took it at once and the other one was first): the server's word goes
                    if (camera && camera.IsControlled())
                    {
                        Refuse(camera, packet.PlayerName);
                    }
                    break;
                case MapRoomCameraPilotMessage.Released:
                    if (pilots.TryGetValue(key, out Pilot pilot) && pilot.Session == packet.SessionId)
                    {
                        pilots.Remove(key);
                    }
                    if (!mine)
                    {
                        ScannerRoomLog.CameraLine($"{packet.PlayerName} stopped flying {name}");
                        if (camera && camera.TryGetComponent(out ScannerRoomCameraFollower follower))
                        {
                            follower.Stop();
                        }
                    }
                    break;
                case MapRoomCameraPilotMessage.Refused:
                    pilots[key] = new Pilot(packet.SessionId, packet.PlayerName);
                    if (flying == key)
                    {
                        flying = null;
                    }
                    if (camera && camera.IsControlled())
                    {
                        Refuse(camera, packet.PlayerName);
                    }
                    break;
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not take in who flies a camera");
        }
    }

    /// <summary>Where another player's camera is now: this client's copy is moved there (only while that player flies it).</summary>
    public static void PoseReceived(MapRoomCameraPose packet)
    {
        try
        {
            if (packet.RoomId == null || !pilots.TryGetValue((packet.RoomId, packet.Dock), out Pilot pilot) || pilot.Session == LocalSession)
            {
                return;
            }
            MapRoomCamera camera = ScannerRoomCameraSync.CameraAt(packet.RoomId, packet.Dock);
            if (!camera || camera.IsControlled())
            {
                return;
            }
            camera.gameObject.EnsureComponent<ScannerRoomCameraFollower>().Follow(packet.Position.ToUnity(), packet.Rotation.ToUnity(), packet.LightsOn);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not move a camera another player flies");
        }
    }

    private static void Refuse(MapRoomCamera camera, string pilotName)
    {
        ScannerRoomLog.CameraLine($"{ScannerRoomLog.LocalPlayerName()} let go of {ScannerRoomLog.NameOf(camera)}: {pilotName} flies it");
        ErrorMessage.AddMessage($"{pilotName} is flying this camera");
        camera.FreeCamera(true);
    }
}
