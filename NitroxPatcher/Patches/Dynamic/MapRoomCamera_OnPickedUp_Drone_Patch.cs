using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>A camera drone that a player picks up: the scanner room log says from where (a Scout Drone of a Cyclops cannot be picked up: it is nobody's item).</summary>
public sealed partial class MapRoomCamera_OnPickedUp_Drone_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.OnPickedUp(default));

    public static void Prefix(MapRoomCamera __instance, out bool __state)
    {
        // the game's own OnPickedUp undocks the camera; whether it was in a dock is read before
        __state = __instance.dockingPoint;
    }

    public static void Postfix(MapRoomCamera __instance, bool __state)
    {
        ScannerRoomLog.PickedUp(__instance, __state);
    }
}
