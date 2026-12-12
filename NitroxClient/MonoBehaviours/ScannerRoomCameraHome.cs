using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// The dock that made this camera (<c>MapRoomCameraDocking.Start</c>): a dock camera is known by its room and dock (<see cref="NitroxClient.GameLogic.ScannerRoomCameraSync" />), also while it is
/// out of the dock, when the game no longer links it to the dock.
/// </summary>
public class ScannerRoomCameraHome : MonoBehaviour
{
    private static readonly HashSet<ScannerRoomCameraHome> all = [];

    public MapRoomCameraDocking Dock { get; private set; }

    public MapRoomCamera Camera { get; private set; }

    /// <summary>Marks <paramref name="camera" /> as the camera that <paramref name="dock" /> made.</summary>
    public static void Mark(MapRoomCamera camera, MapRoomCameraDocking dock)
    {
        if (!camera || !dock)
        {
            return;
        }
        ScannerRoomCameraHome home = camera.gameObject.EnsureComponent<ScannerRoomCameraHome>();
        home.Dock = dock;
        home.Camera = camera;
        all.Add(home);
    }

    public void OnDestroy()
    {
        all.Remove(this);
    }

    /// <summary>The camera that <paramref name="dock" /> made, wherever it is now (null when there is none).</summary>
    public static MapRoomCamera CameraOf(MapRoomCameraDocking dock)
    {
        if (!dock)
        {
            return null;
        }
        if (dock.camera && dock.camera.TryGetComponent(out ScannerRoomCameraHome docked) && docked.Dock == dock)
        {
            return dock.camera;
        }
        foreach (ScannerRoomCameraHome home in all)
        {
            if (home && home.Dock == dock && home.Camera)
            {
                return home.Camera;
            }
        }
        return null;
    }
}
