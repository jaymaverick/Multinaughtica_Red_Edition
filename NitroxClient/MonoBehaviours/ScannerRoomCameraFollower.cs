using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// On every client but the pilot's, while another player flies a dock camera: moves this client's copy smoothly to where the pilot has it (<see cref="ScannerRoomCameraFlight.PoseReceived" />).
/// The copy is taken out of its dock first and held by this component (its body does not move by itself meanwhile). Stops when the pilot lets go; where the camera was left then comes as a let-go
/// (<see cref="ScannerRoomCameraSync" />).
/// </summary>
public class ScannerRoomCameraFollower : MonoBehaviour
{
    private MapRoomCamera mapRoomCamera;
    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private bool hasTarget;
    private bool bodyWasKinematic;
    private bool holdingBody;
    private bool stopped;

    public void Follow(Vector3 position, Quaternion rotation, bool lightsOn)
    {
        // stopped this frame (Destroy waits for the end of the frame): a late pose must not light it again
        if (stopped)
        {
            return;
        }
        if (!mapRoomCamera)
        {
            mapRoomCamera = GetComponent<MapRoomCamera>();
        }
        if (!hasTarget)
        {
            TakeOutOfDock();
            HoldBody();
            // the first pose is where it is now: no slide across the map from where this copy was
            transform.SetPositionAndRotation(position, rotation);
        }
        targetPosition = position;
        targetRotation = rotation;
        hasTarget = true;
        // as the pilot has them
        SetLights(lightsOn, lightsOn ? "the pilot has them on" : "the pilot has them off");
    }

    public void Stop()
    {
        if (holdingBody && mapRoomCamera && mapRoomCamera.rigidBody)
        {
            mapRoomCamera.rigidBody.isKinematic = bodyWasKinematic;
        }
        holdingBody = false;
        hasTarget = false;
        stopped = true;
        // the lights stay as the pilot left them (the game does the same on the pilot's screen); the let-go that follows says so too
        Destroy(this);
    }

    public void Update()
    {
        if (!hasTarget)
        {
            return;
        }
        float blend = ScannerRoomCameraRules.FollowBlend(Time.deltaTime);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPosition, blend), Quaternion.Slerp(transform.rotation, targetRotation, blend));
    }

    private void TakeOutOfDock()
    {
        if (mapRoomCamera && mapRoomCamera.TryGetComponent(out ScannerRoomCameraHome home) && home.Dock && mapRoomCamera.dockingPoint == home.Dock && home.Dock.cameraDocked)
        {
            home.Dock.UndockCamera();
            ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(mapRoomCamera)} left its dock on this client: another player flies it");
        }
    }

    /// <summary>
    /// The game lights a camera only on the screen of the player who controls it (ControlCamera turns them on, and the pilot can switch them). A camera another player flies shows the pilot's lights.
    /// The lights are never turned off while this player controls the camera (it took over a camera it was following).
    /// </summary>
    private void SetLights(bool on, string why)
    {
        if (mapRoomCamera && mapRoomCamera.lightsParent)
        {
            ScannerRoomCameraLights.Set(mapRoomCamera, on, why);
        }
    }

    private void HoldBody()
    {
        if (!mapRoomCamera || !mapRoomCamera.rigidBody || holdingBody)
        {
            return;
        }
        bodyWasKinematic = mapRoomCamera.rigidBody.isKinematic;
        mapRoomCamera.rigidBody.isKinematic = true;
        holdingBody = true;
    }
}
