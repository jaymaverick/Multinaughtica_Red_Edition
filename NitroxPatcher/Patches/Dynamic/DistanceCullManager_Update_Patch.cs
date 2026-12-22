using System;
using System.Linq;
using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The manager goes through a fixed list of lights and effects of a place (seen in the Quarantine Enforcement Platform) and shows or hides them by distance. When one of them was destroyed, it threw a
/// NullReferenceException every frame from then on: the log filled up and the rest of the list was not handled any more. The destroyed entries are taken out of the list.
/// </summary>
public sealed partial class DistanceCullManager_Update_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DistanceCullManager t) => t.Update());

    public static Exception Finalizer(DistanceCullManager __instance, Exception __exception)
    {
        if (__exception is not NullReferenceException)
        {
            return __exception;
        }

        DistanceCull[] entries = __instance.distCull ?? [];
        DistanceCull[] alive = entries.Where(entry => entry).ToArray();
        if (alive.Length < entries.Length)
        {
            Log.Info($"[DistanceCull] {__instance.name}: {entries.Length - alive.Length} of {entries.Length} entries were destroyed, taken out of its list");
            __instance.distCull = alive;
            __instance.currentIndex = 0;
        }
        else
        {
            // Not the entries: go on with the next one, and say once what there is to know about the cause
            __instance.currentIndex = entries.Length > 0 ? (__instance.currentIndex + 1) % entries.Length : 0;
            Log.WarnOnce($"[DistanceCull] {__instance.name} fails for another reason than destroyed entries: {entries.Length} entries, camera {(__instance.cameraRoot ? "set" : "missing")}, main camera {(SNCameraRoot.main ? "there" : "missing")}");
        }
        return null;
    }
}
