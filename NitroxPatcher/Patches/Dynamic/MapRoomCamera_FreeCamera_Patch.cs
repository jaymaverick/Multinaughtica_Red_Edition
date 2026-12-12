using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Log only (<c>[Cameras]</c>): a player lets go of a scanner room's camera (exit key, out of range, no power, the camera destroyed). Logged only when the camera was really controlled, where it was
/// left (see <see cref="ScannerRoomLog" />). The Scout Drone of the Cyclops is left out.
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
        }
    }
}
