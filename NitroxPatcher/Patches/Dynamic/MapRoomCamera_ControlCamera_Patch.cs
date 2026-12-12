using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Log only (<c>[Cameras]</c>): a player takes control of a scanner room's camera from the room's screen. Nothing about it is sent: the other players keep their own copy of the camera where it was
/// (see <see cref="ScannerRoomLog" />). The Scout Drone of the Cyclops is left out.
/// </summary>
public sealed partial class MapRoomCamera_ControlCamera_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.ControlCamera(default));

    public static void Postfix(MapRoomCamera __instance, MapRoomScreen __0)
    {
        // the screen by its position: the name of the game's parameter is not relied on
        ScannerRoomLog.TookControl(__instance, __0);
    }
}
