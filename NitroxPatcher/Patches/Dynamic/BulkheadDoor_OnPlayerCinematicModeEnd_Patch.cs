using System.Reflection;
using NitroxClient.GameLogic.Bases;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Sends the bulkhead door that the local player used if it only changed at the end of the animation (see <see cref="BulkheadDoorSync"/>).
/// </summary>
public sealed partial class BulkheadDoor_OnPlayerCinematicModeEnd_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BulkheadDoor t) => t.OnPlayerCinematicModeEnd());

    public static void Postfix(BulkheadDoor __instance)
    {
        BulkheadDoorSync.SendIfChanged(__instance);
    }
}
