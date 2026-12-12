using System;
using System.Collections;
using System.Collections.Generic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.GameLogic;

/// <summary>
/// The cameras that the docks of a scanner room make are each player's own (every client makes its own two per room, without ids, see <see cref="MapRoomCameraBatteries" />): a player flies
/// their own copy and the others don't see it. Two things made that go wrong, and both are stopped here (the rules are in <see cref="ScannerRoomCameraRules" />):
/// <list type="bullet">
/// <item>Taking such a camera into the inventory gave it an id and made it a real item on the server, while every other player still had their own camera in that dock: a third camera,
/// saved for good once it was dropped (live test of 2026-12-12). A local camera cannot be picked up any more; it can still be flown out of its dock. A camera that has an id (crafted, or one
/// that was picked up before this change) stays an item and can be picked up as before.</item>
/// <item>A local camera that was out of its dock when its room went away (deconstructed, moved) stayed in the water with no dock, on that client only. It is removed with its room.</item>
/// </list>
/// The Scout Drone of the Cyclops is the same game camera and is left alone.
/// </summary>
public static class ScannerRoomCameras
{
    /// <summary>
    /// A local camera of a dock cannot be taken into the inventory. Called whenever the camera is made, docked, undocked or let go, so that nothing in the game can turn it back on unseen.
    /// </summary>
    public static void KeepLocal(MapRoomCamera camera)
    {
        try
        {
            if (!ScannerRoomLog.IsScannerRoomCamera(camera))
            {
                return;
            }
            Pickupable pickupable = camera.GetComponent<Pickupable>();
            if (!pickupable)
            {
                return;
            }
            bool allowed = ScannerRoomCameraRules.MayBePickedUp(camera.TryGetNitroxId(out _));
            if (pickupable.isPickupable != allowed)
            {
                pickupable.isPickupable = allowed;
                if (!allowed)
                {
                    ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} can't be taken into an inventory: it is this player's own copy of a dock camera");
                }
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not keep a camera local");
        }
    }

    /// <summary>
    /// A room went away on this client: its local cameras that are out of their dock are removed a frame later (the docks take the cameras that are in them with them; a camera that is
    /// still there after the frame has no dock). Nothing is done when the player is leaving the server or the game: everything goes then.
    /// </summary>
    public static void RemoveStrays(IReadOnlyList<MapRoomCamera> cameras, string roomName)
    {
        if (cameras.Count == 0 || ScannerRoomLog.Leaving)
        {
            return;
        }
        try
        {
            CoroutineHost.StartCoroutine(RemoveStraysNextFrame(cameras, roomName));
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not remove the cameras of {roomName}");
        }
    }

    private static IEnumerator RemoveStraysNextFrame(IReadOnlyList<MapRoomCamera> cameras, string roomName)
    {
        yield return null;
        foreach (MapRoomCamera camera in cameras)
        {
            RemoveStray(camera, roomName);
        }
    }

    private static void RemoveStray(MapRoomCamera camera, string roomName)
    {
        try
        {
            if (ScannerRoomLog.Leaving || !camera)
            {
                return;
            }
            bool hasId = camera.TryGetNitroxId(out _);
            if (!ScannerRoomCameraRules.ShouldRemoveWithRoom(hasId, camera.dockingPoint))
            {
                return;
            }
            string cameraName = ScannerRoomLog.NameOf(camera);
            if (camera.IsControlled())
            {
                camera.FreeCamera(true);
            }
            ScannerRoomLog.CameraLine($"{cameraName} removed: it was out of its dock when {roomName} went away");
            UnityEngine.Object.Destroy(camera.gameObject);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.CAMERA_TAG} could not remove a camera of {roomName}");
        }
    }
}
