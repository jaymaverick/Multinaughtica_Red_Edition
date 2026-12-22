using System.Reflection;
using NitroxClient.GameLogic.Bases;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Marks the bulkhead door that the local player uses: only its changes are sent to the others (see <see cref="BulkheadDoorSync"/>).
/// </summary>
public sealed partial class BulkheadDoor_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((BulkheadDoor t) => t.OnHandClick(default(GUIHand)));

    public static void Prefix(BulkheadDoor __instance)
    {
        BulkheadDoorSync.BeforeClick(__instance);
    }

    public static void Postfix(BulkheadDoor __instance)
    {
        BulkheadDoorSync.SendIfChanged(__instance);
    }
}
