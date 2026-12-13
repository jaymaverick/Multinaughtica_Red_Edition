using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>A camera that leaves the dock of a scanner room: the scanner room log says so, and the player's own copy of a dock camera stays out of the inventory (a Scout Drone never docks).</summary>
public sealed partial class MapRoomCameraDocking_UndockCamera_Drone_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCameraDocking t) => t.UndockCamera());

    public static void Prefix(MapRoomCameraDocking __instance, out MapRoomCamera __state)
    {
        __state = __instance.camera;
    }

    public static void Postfix(MapRoomCameraDocking __instance, MapRoomCamera __state)
    {
        if (__state)
        {
            ScannerRoomLog.Docked(__instance, __state, false);
            ScannerRoomCameras.KeepLocal(__state);
        }
    }
}
