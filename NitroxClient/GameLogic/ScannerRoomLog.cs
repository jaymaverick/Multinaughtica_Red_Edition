using System;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Cyclops;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
/// The log lines of the scanner room and of its cameras: <c>[ScannerRoom]</c> for the room (built, restored on join or resync, removed, its screen going on or off, the scan target) and
/// <c>[Cameras]</c> for its camera drones (made by a dock, flown, let go, docked, undocked, picked up, dropped, destroyed, left without a room). Only changes are logged, never a frame.
/// <para>
/// The cameras that the docks of a room make are local to each client (no id, the server doesn't know them, see <see cref="MapRoomCameraBatteries" />): every line names a camera by its
/// id when it has one, and otherwise by its Unity instance number with "the server doesn't know it", so that the two clients' logs show which camera each player had.
/// The Scout Drone of the Cyclops is the same game camera and is left out (it has its own logs).
/// </para>
/// <para>
/// Every method here only reads, catches its own exceptions and never throws: a log line must not break the game code it is called from.
/// </para>
/// </summary>
public static class ScannerRoomLog
{
    public const string ROOM_TAG = "[ScannerRoom]";
    public const string CAMERA_TAG = "[Cameras]";

    /// <summary>The TechType name of a scanner room's camera (the Scout Drone of the Cyclops has its own).</summary>
    public const string CAMERA_TECH_TYPE = "MapRoomCamera";

    static ScannerRoomLog()
    {
        Application.quitting += () => Leaving = true;
    }

    /// <summary>
    /// True from the moment the player left the server (or the game quits) until the next join: every room and camera of the world is destroyed then, which is not a change to log
    /// (it filled the log with "removed" lines at every exit) and not a room that went away (<see cref="ScannerRoomCameras.RemoveStrays" /> does nothing).
    /// </summary>
    public static bool Leaving { get; private set; }

    public static void OnJoiningServer()
    {
        Leaving = false;
        ScannerRoomCameraSync.Clear();
        ScannerRoomCameraFlight.Clear();
    }

    public static void OnLeftServer()
    {
        Leaving = true;
    }

    public static void RoomLine(string message)
    {
        Log.Info($"{ROOM_TAG} {message}");
    }

    public static void CameraLine(string message)
    {
        Log.Info($"{CAMERA_TAG} {message}");
    }

    /// <summary>A scanner room's camera, not the Cyclops' Scout Drone.</summary>
    public static bool IsScannerRoomCamera(MapRoomCamera camera)
    {
        return camera && !ScoutDrone.Of(camera, out _);
    }

    public static string NameOf(MapRoomFunctionality room)
    {
        if (!room)
        {
            return "an unknown room";
        }
        return room.TryGetNitroxId(out NitroxId id) ? $"room {id}" : $"room #{room.GetInstanceID()} (no id yet)";
    }

    public static string NameOf(MapRoomCamera camera)
    {
        if (!camera)
        {
            return "a camera that is gone";
        }
        return camera.TryGetNitroxId(out NitroxId id) ? $"camera {id}" : $"local camera #{camera.GetInstanceID()} (the server doesn't know it)";
    }

    public static string BaseOf(Component component)
    {
        Base @base = component ? component.GetComponentInParent<Base>() : null;
        if (!@base)
        {
            return "no base";
        }
        return @base.TryGetNitroxId(out NitroxId id) ? $"base {id}" : "a base without id";
    }

    public static string LocalPlayerName()
    {
        try
        {
            return NitroxServiceLocator.LocateService<LocalPlayer>().PlayerName;
        }
        catch (Exception)
        {
            return "this player";
        }
    }

    public static string Position(Vector3 position)
    {
        return FormattableString.Invariant($"({position.x:F0}, {position.y:F0}, {position.z:F0})");
    }

    public static string Battery(MapRoomCamera camera)
    {
        EnergyMixin mixin = camera ? camera.energyMixin : null;
        if (!mixin)
        {
            return "no battery slot";
        }
        return FormattableString.Invariant($"battery {mixin.charge:F0}/{mixin.capacity:F0}");
    }

    /// <summary>
    /// The scanner room that a dock or a screen belongs to: the room above it, else the closest room of the same base (the docks and the screen are not always children of the room).
    /// </summary>
    public static MapRoomFunctionality RoomOf(Component component)
    {
        if (!component)
        {
            return null;
        }
        MapRoomFunctionality room = component.GetComponentInParent<MapRoomFunctionality>();
        if (room)
        {
            return room;
        }
        Base @base = component.GetComponentInParent<Base>();
        if (!@base)
        {
            return null;
        }
        MapRoomFunctionality closest = null;
        float closestDistance = float.MaxValue;
        foreach (MapRoomFunctionality candidate in @base.GetComponentsInChildren<MapRoomFunctionality>(true))
        {
            float distance = (candidate.transform.position - component.transform.position).sqrMagnitude;
            if (distance < closestDistance)
            {
                closest = candidate;
                closestDistance = distance;
            }
        }
        return closest;
    }

    /// <summary>The docks of a room, as <see cref="RoomOf" /> finds their room.</summary>
    public static List<MapRoomCameraDocking> DocksOf(MapRoomFunctionality room)
    {
        List<MapRoomCameraDocking> docks = [];
        if (!room)
        {
            return docks;
        }
        Base @base = room.GetComponentInParent<Base>();
        Component searchRoot = @base ? @base : room;
        foreach (MapRoomCameraDocking dock in searchRoot.GetComponentsInChildren<MapRoomCameraDocking>(true))
        {
            if (RoomOf(dock) == room)
            {
                docks.Add(dock);
            }
        }
        return docks;
    }

    public static void WatchRoom(MapRoomFunctionality room)
    {
        try
        {
            if (room)
            {
                room.gameObject.EnsureComponent<ScannerRoomLogWatcher>();
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ROOM_TAG} could not watch a room");
        }
    }

    public static void WatchCamera(MapRoomCamera camera, MapRoomFunctionality homeRoom)
    {
        try
        {
            if (!IsScannerRoomCamera(camera))
            {
                return;
            }
            MapRoomCameraLogWatcher watcher = camera.gameObject.EnsureComponent<MapRoomCameraLogWatcher>();
            if (homeRoom)
            {
                watcher.SetHomeRoom(homeRoom);
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not watch a camera");
        }
    }

    /// <summary>A room got its id on this client from a finished ghost (the builder and every other client go through here).</summary>
    public static void RoomBuilt(MapRoomFunctionality room, Int3 cell, bool firstPieceOfNewBase)
    {
        try
        {
            RoomLine($"{NameOf(room)} built on this client in {BaseOf(room)} at cell {cell}{(firstPieceOfNewBase ? ", the first piece of a new base" : "")}");
            WatchRoom(room);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ROOM_TAG} could not log a built room");
        }
    }

    /// <summary>A room was given its id, target and chips from the server (join or resync).</summary>
    public static void RoomRestored(MapRoomFunctionality room, string cell, int upgradeChips)
    {
        try
        {
            RoomLine($"{NameOf(room)} restored from the server in {BaseOf(room)} at cell {cell}, scanning for {room.typeToScan}, {upgradeChips} upgrade chips");
            WatchRoom(room);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ROOM_TAG} could not log a restored room");
        }
    }

    /// <summary>The scan target of a room changed on this client (<c>MapRoomFunctionality.StartScanning</c>), and what became of it.</summary>
    public static void TargetChangedHere(MapRoomFunctionality room, TechType before, TechType after, bool sent, bool screenGoingAway)
    {
        try
        {
            string what = $"{NameOf(room)} scan target {before} -> {after} on {LocalPlayerName()}'s client";
            if (sent)
            {
                RoomLine($"{what}, chosen on the screen and sent to the server");
            }
            else if (screenGoingAway)
            {
                RoomLine($"{what} because its screen went off (power down or the room is going away), not sent: the server keeps the last choice");
            }
            else
            {
                RoomLine($"{what}, not sent: the room has no id yet");
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ROOM_TAG} could not log a scan target");
        }
    }

    public static void TargetReceived(MapRoomFunctionality room, TechType before, TechType after)
    {
        try
        {
            RoomLine($"{NameOf(room)} scan target {before} -> {after}, from the server");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ROOM_TAG} could not log a received scan target");
        }
    }

    /// <summary>The dock of a room made its own camera (<c>MapRoomCameraDocking.Start</c>): every client does this for itself.</summary>
    public static void DockMadeCamera(MapRoomCameraDocking dock)
    {
        try
        {
            if (!dock)
            {
                return;
            }
            MapRoomCamera camera = dock.camera;
            if (!IsScannerRoomCamera(camera))
            {
                return;
            }
            MapRoomFunctionality room = RoomOf(dock);
            WatchCamera(camera, room);
            if (camera.TryGetComponent(out MapRoomCameraLogWatcher watcher))
            {
                watcher.Docked = dock.cameraDocked;
            }
            CameraLine($"dock of {NameOf(room)} in {BaseOf(dock)} has {NameOf(camera)}, made by this client{(dock.deserialized ? " from saved data" : "")}");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a dock's camera");
        }
    }

    public static void TookControl(MapRoomCamera camera, MapRoomScreen screen)
    {
        try
        {
            if (!IsScannerRoomCamera(camera))
            {
                return;
            }
            MapRoomFunctionality screenRoom = RoomOf(screen);
            string docked = camera.dockingPoint ? "from its dock" : $"out at {Position(camera.transform.position)}";
            CameraLine($"{LocalPlayerName()} took control of {NameOf(camera)} {docked}, from the screen of {NameOf(screenRoom)}, {Battery(camera)}. The other players are not told");
            WatchCamera(camera, null);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a camera taken");
        }
    }

    public static void LetGo(MapRoomCamera camera)
    {
        try
        {
            if (!IsScannerRoomCamera(camera))
            {
                return;
            }
            string where = camera.dockingPoint ? $"in a dock of {NameOf(RoomOf(camera.dockingPoint))}" : $"out at {Position(camera.transform.position)}";
            CameraLine($"{LocalPlayerName()} let go of {NameOf(camera)}, it is {where}, {Battery(camera)}");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a camera let go");
        }
    }

    public static void Docked(MapRoomCameraDocking dock, MapRoomCamera camera, bool docked)
    {
        try
        {
            if (!dock || !IsScannerRoomCamera(camera))
            {
                return;
            }
            MapRoomFunctionality room = RoomOf(dock);
            CameraLine($"{NameOf(camera)} {(docked ? "docked in" : "left")} a dock of {NameOf(room)} on this client");
            WatchCamera(camera, room);
            if (camera.TryGetComponent(out MapRoomCameraLogWatcher watcher))
            {
                watcher.Docked = docked;
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a dock change");
        }
    }

    public static void PickedUp(MapRoomCamera camera, bool fromDock)
    {
        try
        {
            if (!IsScannerRoomCamera(camera))
            {
                return;
            }
            CameraLine($"{LocalPlayerName()} picked up {NameOf(camera)}{(fromDock ? " from its dock" : " from the water")}. A camera without id gets a new one now and the server learns it; the other players keep their own copy in the dock");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a pickup");
        }
    }

    public static void Dropped(GameObject gameObject)
    {
        try
        {
            if (!gameObject || !gameObject.TryGetComponent(out MapRoomCamera camera) || !IsScannerRoomCamera(camera))
            {
                return;
            }
            CameraLine($"{LocalPlayerName()} dropped {NameOf(camera)} at {Position(camera.transform.position)}, sent to the server as a world item for everybody");
            WatchCamera(camera, null);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a drop");
        }
    }

    /// <summary>A camera that the server sent (one that a player picked up, dropped or crafted: those have an id and are items like any other).</summary>
    public static void CameraFromServer(GameObject gameObject, Nitrox.Model.Subnautica.DataStructures.GameLogic.Entity entity)
    {
        try
        {
            if (!gameObject || !gameObject.TryGetComponent(out MapRoomCamera camera) || !IsScannerRoomCamera(camera))
            {
                return;
            }
            string where = camera.gameObject.activeInHierarchy ? $"in the world at {Position(camera.transform.position)}" : $"in {entity.ParentId}";
            CameraLine($"{NameOf(camera)} arrived from the server as {entity.GetType().Name}, {where}");
            WatchCamera(camera, null);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{CAMERA_TAG} could not log a camera from the server");
        }
    }
}
