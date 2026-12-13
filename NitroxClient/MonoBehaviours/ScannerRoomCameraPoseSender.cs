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
    private bool lastLightsOn;
    private float lastSentAt;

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
        if (roomId == null)
        {
            return;
        }
        // also kept full here while flown, in case the game skips its recharge step for a camera out of its dock
        ScannerRoomCameraBattery.KeepFull(GetComponent<MapRoomCamera>());
        if (Time.unscaledTime < nextSend)
        {
            return;
        }
        nextSend = Time.unscaledTime + ScannerRoomCameraRules.POSE_INTERVAL_SECONDS;
        Vector3 position = transform.position;
        Quaternion rotation = transform.rotation;
        bool lightsOn = LightsOn();
        // sent when it moved or its lights changed, and now and then while it sits still: the packet may be lost, and the last one must arrive
        bool due = !sentOnce || lightsOn != lastLightsOn || Time.unscaledTime - lastSentAt >= ScannerRoomCameraRules.POSE_RESEND_SECONDS;
        if (!due && !ScannerRoomCameraRules.PoseChanged((position - lastPosition).magnitude, Quaternion.Angle(rotation, lastRotation)))
        {
            return;
        }
        sentOnce = true;
        lastPosition = position;
        lastRotation = rotation;
        lastLightsOn = lightsOn;
        lastSentAt = Time.unscaledTime;
        NitroxServiceLocator.LocateService<IPacketSender>().Send(new MapRoomCameraPose(roomId, dock, position.ToDto(), rotation.ToDto(), lightsOn));
    }

    private bool LightsOn()
    {
        return TryGetComponent(out MapRoomCamera camera) && camera.lightsParent && camera.lightsParent.activeSelf;
    }
}
