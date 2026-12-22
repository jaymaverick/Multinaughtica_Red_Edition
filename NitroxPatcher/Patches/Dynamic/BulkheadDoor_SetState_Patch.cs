using System.Reflection;
using NitroxClient.GameLogic.Bases;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Sends a bulkhead door that the local player opened or closed as soon as its state changes (see <see cref="BulkheadDoorSync"/>).
/// </summary>
public sealed partial class BulkheadDoor_SetState_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BulkheadDoor t) => t.SetState(default(bool)));

    public static void Postfix(BulkheadDoor __instance)
    {
        BulkheadDoorSync.SendIfChanged(__instance);
    }
}
