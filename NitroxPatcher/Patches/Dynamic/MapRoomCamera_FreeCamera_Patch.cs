using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// <c>[Cameras]</c>: a player lets go of a scanner room's camera (exit key, out of range, no power, the camera destroyed). Logged only when the camera was really controlled, where it was
/// left (see <see cref="ScannerRoomLog" />). The Scout Drone of the Cyclops is left out.
/// Where a dock camera was left is sent to the others (<see cref="ScannerRoomCameraSync.Report" />).
/// Also makes sure that a local dock camera that was let go cannot be taken into an inventory (<see cref="ScannerRoomCameras.KeepLocal" />).
/// </summary>
public sealed partial class MapRoomCamera_FreeCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.FreeCamera(default));

    public static void Prefix(MapRoomCamera __instance, out bool __state)
    {
        __state = __instance && __instance.IsControlled();
    }

    public static void Postfix(MapRoomCamera __instance, bool __state)
    {
        if (__state)
        {
            ScannerRoomLog.LetGo(__instance);
            // shared cameras: nobody flies it any more
            ScannerRoomCameraFlight.LetGo(__instance);
            // shared cameras: where the player left a dock camera (out, or back in its dock) goes to the server and the other players
            ScannerRoomCameraSync.Report(__instance);
        }
        // the player's own copy of a dock camera stays out of the inventory (ScannerRoomCameras)
        ScannerRoomCameras.KeepLocal(__instance);
    }
}
