using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// No camera drone draws power in co-op: the game's dock recharge takes a tenth of the battery from the base's (or the Cyclops') power relay every frame, on every client, which would drain each client's copy of the
/// relay. A scanner room's camera and a Cyclops' Scout Drone are kept full instead (<see cref="ScannerRoomCameraBattery.KeepFull" />): they never run flat, and they take no damage
/// (<see cref="ScannerRoomCameraBattery.KeepWhole" />).
/// </summary>
public sealed partial class MapRoomCamera_UpdateEnergyRecharge_Drone_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MapRoomCamera t) => t.UpdateEnergyRecharge());

    public static bool Prefix(MapRoomCamera __instance)
    {
        ScannerRoomCameraBattery.KeepFull(__instance);
        ScannerRoomCameraBattery.KeepWhole(__instance);
        return false;
    }
}
