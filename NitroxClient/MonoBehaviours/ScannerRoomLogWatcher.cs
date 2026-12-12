using System;
using System.Collections;
using System.Collections.Generic;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Put on a scanner room by <see cref="ScannerRoomLog.WatchRoom" />, only for the <c>[ScannerRoom]</c> log: a summary a few seconds after the room appeared on this client (its screen, its
/// target, its docks and their cameras), its screen going off or on (which is what the room's power does), and the room going away. When the room goes away it also has its local
/// cameras that are out in the water removed (<see cref="ScannerRoomCameras.RemoveStrays" />).
/// </summary>
public class ScannerRoomLogWatcher : MonoBehaviour
{
    private const float SUMMARY_DELAY_SECONDS = 3f;

    private MapRoomFunctionality room;
    private string roomName = "an unknown room";
    private string baseName = "no base";
    private bool screenKnown;
    private bool screenOn;

    private void Awake()
    {
        room = GetComponent<MapRoomFunctionality>();
        Remember();
    }

    /// <summary>The names are kept while the room exists: a destroyed room has no id to read.</summary>
    private void Remember()
    {
        if (room)
        {
            roomName = ScannerRoomLog.NameOf(room);
            baseName = ScannerRoomLog.BaseOf(room);
        }
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(SUMMARY_DELAY_SECONDS);
        LogSummary();
    }

    private void LogSummary()
    {
        try
        {
            if (!room)
            {
                return;
            }
            Remember();
            List<MapRoomCameraDocking> docks = ScannerRoomLog.DocksOf(room);
            int withCamera = 0;
            foreach (MapRoomCameraDocking dock in docks)
            {
                if (dock.cameraDocked && dock.camera)
                {
                    withCamera++;
                }
            }
            bool screen = room.screenRoot && room.screenRoot.activeSelf;
            ScannerRoomLog.RoomLine($"{roomName} in {baseName} on this client: screen {(screen ? "on" : "off")}, scanning for {room.typeToScan}, {docks.Count} docks, {withCamera} with a camera in it");
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.ROOM_TAG} could not write the summary of a room");
        }
    }

    private void Update()
    {
        if (!room || !room.screenRoot)
        {
            return;
        }
        bool on = room.screenRoot.activeSelf;
        if (!screenKnown)
        {
            screenKnown = true;
            screenOn = on;
            return;
        }
        if (on == screenOn)
        {
            return;
        }
        screenOn = on;
        Remember();
        ScannerRoomLog.RoomLine($"{roomName} screen turned {(on ? "on (the room has power)" : "off (no power, or the room is going away)")} on this client");
    }

    private void OnDestroy()
    {
        if (ScannerRoomLog.Leaving)
        {
            return;
        }
        try
        {
            ScannerRoomLog.RoomLine($"{roomName} in {baseName} removed from this client");
            MapRoomCameraLogWatcher.ReportCamerasLeftBehind(room, roomName);
            // its local cameras that are out in the water have no dock to go back to (ScannerRoomCameras)
            ScannerRoomCameras.RemoveStrays(MapRoomCameraLogWatcher.CamerasOf(room), roomName);
        }
        catch (Exception exception)
        {
            Log.Error(exception, $"{ScannerRoomLog.ROOM_TAG} could not log a removed room");
        }
    }
}
