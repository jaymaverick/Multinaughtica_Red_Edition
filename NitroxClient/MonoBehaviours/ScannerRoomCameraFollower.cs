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

    public void Follow(Vector3 position, Quaternion rotation)
    {
        if (!mapRoomCamera)
        {
            mapRoomCamera = GetComponent<MapRoomCamera>();
        }
        if (!hasTarget)
        {
            TakeOutOfDock();
            HoldBody();
            SetLights(true);
            // the first pose is where it is now: no slide across the map from where this copy was
            transform.SetPositionAndRotation(position, rotation);
        }
        targetPosition = position;
        targetRotation = rotation;
        hasTarget = true;
    }

    public void Stop()
    {
        if (holdingBody && mapRoomCamera && mapRoomCamera.rigidBody)
        {
            mapRoomCamera.rigidBody.isKinematic = bodyWasKinematic;
        }
        holdingBody = false;
        hasTarget = false;
        SetLights(false);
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
    /// The game lights a camera only on the screen of the player who controls it (ControlCamera turns them on, FreeCamera off). Do the same for a camera another player flies.
    /// </summary>
    private void SetLights(bool on)
    {
        if (mapRoomCamera && mapRoomCamera.lightsParent)
        {
            mapRoomCamera.lightsParent.SetActive(on);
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
