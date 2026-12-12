using System;
using System.Collections.Generic;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Put on a scanner room's camera by <see cref="ScannerRoomLog.WatchCamera" />, only for the <c>[Cameras]</c> log: the camera destroyed on this client, and a camera left out in the water when
/// its room goes away (it has no dock any more). It changes nothing in the game.
/// </summary>
public class MapRoomCameraLogWatcher : MonoBehaviour
{
    private static readonly HashSet<MapRoomCameraLogWatcher> watchers = [];

    private MapRoomCamera mapRoomCamera;
    private MapRoomFunctionality homeRoom;
    private string homeRoomName = "no known room";
    private string cameraName = "a camera";

    /// <summary>
    /// Whether the camera was in a dock when last seen. Kept here because a dock that is destroyed lets go of its camera before the camera itself goes, so the camera's own
    /// <c>dockingPoint</c> said "out of its dock" for every camera of a deconstructed room (live test of 2026-12-12).
    /// </summary>
    public bool Docked { get; set; }

    private void Awake()
    {
        mapRoomCamera = GetComponent<MapRoomCamera>();
        cameraName = ScannerRoomLog.NameOf(mapRoomCamera);
        watchers.Add(this);
    }

    /// <summary>The room whose dock made the camera or last held it.</summary>
    public void SetHomeRoom(MapRoomFunctionality room)
    {
        homeRoom = room;
        homeRoomName = ScannerRoomLog.NameOf(room);
        if (mapRoomCamera)
        {
            cameraName = ScannerRoomLog.NameOf(mapRoomCamera);
        }
    }

    private void OnDestroy()
    {
        watchers.Remove(this);
        try
        {
            if (mapRoomCamera)
            {
                cameraName = ScannerRoomLog.NameOf(mapRoomCamera);
            }
            if (ScannerRoomLog.Leaving)
            {
                return;
            }
            bool docked = Docked || (mapRoomCamera && mapRoomCamera.dockingPoint);
            ScannerRoomLog.CameraLine($"{cameraName} of {homeRoomName} destroyed on this client, it was {(docked ? "in a dock" : "out of its dock")}");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not log a destroyed camera");
        }
    }

    /// <summary>The cameras that are still alive and whose home is this room (its docks made them or last held them).</summary>
    public static List<MapRoomCamera> CamerasOf(MapRoomFunctionality room)
    {
        List<MapRoomCamera> cameras = [];
        foreach (MapRoomCameraLogWatcher watcher in watchers)
        {
            if (ReferenceEquals(watcher.homeRoom, room) && watcher.mapRoomCamera)
            {
                cameras.Add(watcher.mapRoomCamera);
            }
        }
        return cameras;
    }

    /// <summary>Called when a room goes away on this client: its cameras that are out of their dock stay in the water, with no dock to go back to.</summary>
    public static void ReportCamerasLeftBehind(MapRoomFunctionality room, string roomName)
    {
        foreach (MapRoomCameraLogWatcher watcher in watchers)
        {
            if (!ReferenceEquals(watcher.homeRoom, room) || !watcher.mapRoomCamera || watcher.mapRoomCamera.dockingPoint)
            {
                continue;
            }
            watcher.homeRoomName = $"{roomName} (removed)";
            watcher.Docked = false;
            ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(watcher.mapRoomCamera)} of {roomName} was out of its dock when the room went away: it stays at {ScannerRoomLog.Position(watcher.mapRoomCamera.transform.position)} with no dock");
        }
    }
}
