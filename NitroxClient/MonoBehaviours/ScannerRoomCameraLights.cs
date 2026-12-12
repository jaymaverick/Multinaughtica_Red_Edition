using NitroxClient.GameLogic;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Turns the lights of this client's copy of a dock camera on or off, the way the game does for the player who controls it (shared cameras, step 2).
/// Lights are left alone while this player controls the camera: the game owns them then.
/// </summary>
public static class ScannerRoomCameraLights
{
    public static void Set(MapRoomCamera camera, bool on, string why)
    {
        if (!camera || !camera.lightsParent || camera.IsControlled())
        {
            return;
        }
        if (camera.lightsParent.activeSelf == on)
        {
            return;
        }
        camera.lightsParent.SetActive(on);
        ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} lights {(on ? "on" : "off")} on this client: {why}");
    }
}
