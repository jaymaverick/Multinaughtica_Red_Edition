using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// On the pilot's client, while the local player flies a dock camera: sends where it is a few times a second when it moved (<see cref="MapRoomCameraPose" />), so that the others' copies follow
/// (<see cref="ScannerRoomCameraFollower" />). Ends when the player lets go (<see cref="ScannerRoomCameraFlight.LetGo" />).
/// </summary>
public class ScannerRoomCameraPoseSender : MonoBehaviour
{
    private NitroxId roomId;
    private int dock;
    private float nextSend;
    private Vector3 lastPosition;
    private Quaternion lastRotation;
    private bool sentOnce;

    public void Begin(NitroxId room, int number)
    {
        roomId = room;
        dock = number;
        sentOnce = false;
        nextSend = 0f;
        enabled = true;
    }

    public void End()
    {
        enabled = false;
    }

    public void Update()
    {
        if (roomId == null || Time.unscaledTime < nextSend)
        {
            return;
        }
        nextSend = Time.unscaledTime + ScannerRoomCameraRules.POSE_INTERVAL_SECONDS;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        if (sentOnce && !ScannerRoomCameraRules.PoseChanged((position - lastPosition).magnitude, Quaternion.Angle(rotation, lastRotation)))
        {
            return;
        }
        sentOnce = true;
        lastPosition = position;
        lastRotation = rotation;
        NitroxServiceLocator.LocateService<IPacketSender>().Send(new MapRoomCameraPose(roomId, dock, position.ToDto(), rotation.ToDto()));
    }
}
