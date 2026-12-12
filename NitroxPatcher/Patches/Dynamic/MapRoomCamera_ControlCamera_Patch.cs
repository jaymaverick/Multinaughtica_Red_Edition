using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// <c>[Cameras]</c>: a player takes control of a scanner room's camera from the room's screen (logged, see <see cref="ScannerRoomLog" />). A dock camera is claimed on the server and its flight is
/// sent to the others (<see cref="ScannerRoomCameraFlight" />). The Scout Drone of the Cyclops is left out.
/// </summary>
public sealed partial class MapRoomCamera_ControlCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.ControlCamera(default));

    public static void Postfix(MapRoomCamera __instance, MapRoomScreen __0)
    {
        // the screen by its position: the name of the game's parameter is not relied on
        ScannerRoomLog.TookControl(__instance, __0);
        // shared cameras: a dock camera is claimed on the server and its flight is sent to the others
        ScannerRoomCameraFlight.TookControl(__instance);
    }
}
