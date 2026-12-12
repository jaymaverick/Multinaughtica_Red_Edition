using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

/// <summary>
/// Keeps every player's copy of a scanner room's dock cameras in the same place (step 1 of the shared cameras). Every client still makes its own two cameras per room (see
/// <see cref="MapRoomCameraBatteries" />); what is shared is where each one is: when a player lets go of a dock camera, out in the water or back in its dock, the server stores it in the
/// room's <see cref="MapRoomMetadata" /> (<see cref="MapRoomCameraMoved" />) and every other client puts its copy there, also when it joins later and after a restart.
/// <para>
/// A camera is known by its room's id and its dock's number (<see cref="ScannerRoomCameraRules.OrderDocks" />). Not shared yet: the flight itself (the others see the camera move only once
/// it is let go), who may fly it (two players can fly their copies at once, the last one to let go decides) and the battery.
/// </para>
/// </summary>
public static class ScannerRoomCameraSync
{
    /// <summary>How long a received state waits for its room, dock and camera to exist on this client (a joining client gets the room before the cells around it are built).</summary>
    private const float WAIT_SECONDS = 20f;

    private const float RETRY_SECONDS = 0.25f;

    /// <summary>The last state of every dock camera, as the server has it: put again when a dock makes a new camera (the base rebuilt its pieces).</summary>
    private static readonly Dictionary<(NitroxId Room, int Dock), MapRoomMetadata.CameraState> known = [];

    /// <summary>The docks whose state is waiting to be put (one wait each: a newer state replaces the one in <see cref="known" /> and the wait puts that one).</summary>
    private static readonly HashSet<(NitroxId Room, int Dock)> waiting = [];

    /// <summary>A new session: the states of the last world are not this world's.</summary>
    public static void Clear()
    {
        known.Clear();
        waiting.Clear();
    }

    /// <summary>The docks of a room in the order that every client agrees on (their numbers).</summary>
    public static List<MapRoomCameraDocking> OrderedDocks(MapRoomFunctionality room)
    {
        List<MapRoomCameraDocking> docks = ScannerRoomLog.DocksOf(room);
        List<(float X, float Y, float Z)> local = docks.Select(dock =>
        {
            Vector3 position = room.transform.InverseTransformPoint(dock.transform.position);
            return (position.x, position.y, position.z);
        }).ToList();
        return ScannerRoomCameraRules.OrderDocks(local).Select(index => docks[index]).ToList();
    }

    /// <summary>
    /// The room id and dock number of one of the docks' cameras (false for any other camera, or while its room has no id yet). Kept on the camera once known: asked every frame by the screens.
    /// </summary>
    public static bool TryGetSlot(MapRoomCamera camera, out NitroxId roomId, out int number)
    {
        roomId = null;
        number = -1;
        if (!camera || !camera.TryGetComponent(out ScannerRoomCameraHome home) || !home.Dock)
        {
            return false;
        }
        if (home.RoomId != null)
        {
            roomId = home.RoomId;
            number = home.Number;
            return true;
        }
        MapRoomFunctionality room = ScannerRoomLog.RoomOf(home.Dock);
        if (!room || !room.TryGetNitroxId(out NitroxId id))
        {
            return false;
        }
        int index = OrderedDocks(room).IndexOf(home.Dock);
        if (!MapRoomMetadata.IsValidDock(index))
        {
            return false;
        }
        home.RoomId = id;
        home.Number = index;
        roomId = id;
        number = index;
        return true;
    }

    /// <summary>The copy on this client of the camera of a room's dock, by its room id and dock number (null when it is not there).</summary>
    public static MapRoomCamera CameraAt(NitroxId roomId, int number)
    {
        foreach (MapRoomCamera camera in ScannerRoomCameraHome.AllCameras())
        {
            if (TryGetSlot(camera, out NitroxId id, out int index) && index == number && id == roomId)
            {
                return camera;
            }
        }
        return null;
    }

    /// <summary>
    /// Called after <c>MapRoomCameraDocking.Start</c>: the camera the dock just made is marked as this dock's, and when the server already said where this dock's camera is (the base rebuilt
    /// its pieces and the dock made a new one), it is put there.
    /// </summary>
    public static void DockMadeCamera(MapRoomCameraDocking dock)
    {
        try
        {
            MapRoomCamera camera = dock ? dock.camera : null;
            if (!ScannerRoomLog.IsScannerRoomCamera(camera) || camera.TryGetNitroxId(out _))
            {
                return;
            }
            ScannerRoomCameraHome.Mark(camera, dock);

            MapRoomFunctionality room = ScannerRoomLog.RoomOf(dock);
            // On a join the docks are made before the room has its id: the room's metadata puts the cameras then (ApplyRoom)
            if (!room || !room.TryGetNitroxId(out NitroxId roomId))
            {
                return;
            }
            int number = OrderedDocks(room).IndexOf(dock);
            if (number >= 0 && known.ContainsKey((roomId, number)))
            {
                Schedule(roomId, number);
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not mark the camera of a dock");
        }
    }

    /// <summary>
    /// The local player let go of a camera (<c>MapRoomCamera.FreeCamera</c>): when it is one of the docks' cameras, where it is now is sent to the server and from there to the others.
    /// </summary>
    public static void Report(MapRoomCamera camera)
    {
        try
        {
            if (!ScannerRoomLog.IsScannerRoomCamera(camera) || camera.TryGetNitroxId(out _))
            {
                // a crafted camera, or one that was picked up once: an item, which the server knows by its id
                return;
            }
            if (!camera.TryGetComponent(out ScannerRoomCameraHome home) || !home.Dock)
            {
                ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} was let go, but the dock that made it is gone: not sent");
                return;
            }
            MapRoomFunctionality room = ScannerRoomLog.RoomOf(home.Dock);
            if (!room || !room.TryGetNitroxId(out NitroxId roomId))
            {
                ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} was let go, but its room has no id yet: not sent");
                return;
            }
            int number = OrderedDocks(room).IndexOf(home.Dock);
            if (!MapRoomMetadata.IsValidDock(number))
            {
                ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} was let go, but its dock has no number in {ScannerRoomLog.NameOf(room)} ({number}): not sent");
                return;
            }

            // In its own dock, or out (a camera in the room's other dock is sent as out, where it is)
            bool docked = camera.dockingPoint == home.Dock && home.Dock.cameraDocked;
            Transform transform = camera.transform;
            // the game leaves the lights as the pilot had them: so does everybody else
            bool lightsOn = camera.lightsParent && camera.lightsParent.activeSelf;
            MapRoomMetadata.CameraState state = new(number, docked, transform.position.ToDto(), transform.rotation.ToDto(), lightsOn);
            known[(roomId, number)] = state;
            NitroxServiceLocator.LocateService<IPacketSender>().Send(new MapRoomCameraMoved(roomId, state));
            ScannerRoomLog.CameraLine($"the camera of dock {number} of {ScannerRoomLog.NameOf(room)} is {Where(state)}: sent to the server and the other players");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not send where a camera was let go");
        }
    }

    /// <summary>The room's metadata arrived (with the room on a join or a resync, or a change of its scan target): the cameras it lists are put where it says.</summary>
    public static void ApplyRoom(MapRoomFunctionality room, MapRoomMetadata metadata)
    {
        try
        {
            if (metadata?.Cameras == null || metadata.Cameras.Count == 0 || !room || !room.TryGetNitroxId(out NitroxId roomId))
            {
                return;
            }
            foreach (MapRoomMetadata.CameraState state in metadata.Cameras)
            {
                Receive(roomId, state, "with the room");
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not put the cameras of a room");
        }
    }

    /// <summary>Another player let go of a dock camera (<see cref="MapRoomCameraMoved" />).</summary>
    public static void Moved(NitroxId roomId, MapRoomMetadata.CameraState state)
    {
        try
        {
            Receive(roomId, state, "from another player");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not put a camera another player moved");
        }
    }

    private static void Receive(NitroxId roomId, MapRoomMetadata.CameraState state, string source)
    {
        if (roomId == null || state == null || !MapRoomMetadata.IsValidDock(state.Dock))
        {
            return;
        }
        known[(roomId, state.Dock)] = state;
        ScannerRoomLog.CameraLine($"the camera of dock {state.Dock} of room {roomId} is {Where(state)}, {source}");
        Schedule(roomId, state.Dock);
    }

    private static void Schedule(NitroxId roomId, int number)
    {
        if (waiting.Add((roomId, number)))
        {
            CoroutineHost.StartCoroutine(PutWhenReady(roomId, number));
        }
    }

    /// <summary>
    /// Waits until the room, its dock and the dock's camera exist and the camera has had its own Start (the game's camera lets go of any dock in its Start), then puts the camera where
    /// the latest known state says.
    /// </summary>
    private static IEnumerator PutWhenReady(NitroxId roomId, int number)
    {
        float waited = 0f;
        MapRoomCamera seen = null;
        int framesSeen = 0;
        while (waited < WAIT_SECONDS)
        {
            if (ScannerRoomLog.Leaving)
            {
                waiting.Remove((roomId, number));
                yield break;
            }
            MapRoomCameraDocking dock = null;
            MapRoomCamera camera = null;
            if (NitroxEntity.TryGetComponentFrom(roomId, out MapRoomFunctionality room))
            {
                List<MapRoomCameraDocking> docks = OrderedDocks(room);
                dock = number < docks.Count ? docks[number] : null;
                camera = ScannerRoomCameraHome.CameraOf(dock);
            }
            if (camera)
            {
                // two frames with the same camera: its Start has run
                framesSeen = camera == seen ? framesSeen + 1 : 0;
                seen = camera;
                if (framesSeen >= 2)
                {
                    waiting.Remove((roomId, number));
                    if (known.TryGetValue((roomId, number), out MapRoomMetadata.CameraState state))
                    {
                        Put(dock, camera, state, number, room);
                    }
                    yield break;
                }
                yield return null;
                continue;
            }
            yield return new WaitForSeconds(RETRY_SECONDS);
            waited += RETRY_SECONDS;
        }
        waiting.Remove((roomId, number));
        ScannerRoomLog.CameraLine($"the camera of dock {number} of room {roomId} was not put: the room, its dock or its camera did not show up on this client within {WAIT_SECONDS:F0} s");
    }

    private static void Put(MapRoomCameraDocking dock, MapRoomCamera camera, MapRoomMetadata.CameraState state, int number, MapRoomFunctionality room)
    {
        try
        {
            if (!dock || !camera)
            {
                return;
            }
            string name = $"the camera of dock {number} of {ScannerRoomLog.NameOf(room)}";
            if (!ScannerRoomCameraRules.ShouldPutReceivedState(camera.IsControlled()))
            {
                ScannerRoomLog.CameraLine($"{name} is not moved: {ScannerRoomLog.LocalPlayerName()} is flying it here");
                return;
            }
            // Nobody flies it now (a let-go or the stored state): lit as the last pilot left it
            if (!camera.TryGetComponent(out ScannerRoomCameraFollower _))
            {
                ScannerRoomCameraLights.Set(camera, state.LightsOn, state.LightsOn ? "the last pilot left them on" : "the last pilot left them off");
            }
            bool inItsDock = camera.dockingPoint == dock && dock.cameraDocked;
            if (state.Docked)
            {
                if (!inItsDock)
                {
                    dock.DockCamera(camera);
                    ScannerRoomLog.CameraLine($"{name} put back in its dock on this client");
                }
                return;
            }
            if (inItsDock)
            {
                dock.UndockCamera();
            }
            camera.transform.SetPositionAndRotation(state.Position.ToUnity(), state.Rotation.ToUnity());
            if (camera.rigidBody && !camera.rigidBody.isKinematic)
            {
                camera.rigidBody.velocity = Vector3.zero;
                camera.rigidBody.angularVelocity = Vector3.zero;
            }
            ScannerRoomLog.CameraLine($"{name} put out at {ScannerRoomLog.Position(camera.transform.position)} on this client");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not put the camera of dock {number}");
        }
    }

    private static string Where(MapRoomMetadata.CameraState state)
    {
        return state.Docked ? "in its dock" : $"out at {ScannerRoomLog.Position(state.Position.ToUnity())}";
    }
}
