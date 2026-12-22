using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Tells the other players when the local player starts and stops playing with a Cuddlefish, so that it stays in place meanwhile (<see cref="CuteFishPlayHold" />).
/// </summary>
public sealed partial class CuteFishHandTarget_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CuteFishHandTarget t) => t.Update());

    public static void Postfix(CuteFishHandTarget __instance)
    {
        CuteFishPlayHold.UpdatePlayedHere(__instance);
    }
}
