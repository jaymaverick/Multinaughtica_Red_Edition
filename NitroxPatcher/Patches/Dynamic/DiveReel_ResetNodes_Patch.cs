using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The local player takes the discs of the Pathfinder Tool back (holds the alt tool key): the discs go on every screen, and the server forgets them (docs/coop/PATHFINDER.md).
/// </summary>
public sealed partial class DiveReel_ResetNodes_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DiveReel t) => t.ResetNodes());

    public static void Prefix(DiveReel __instance)
    {
        if (__instance.TryGetIdOrWarn(out NitroxId reelId))
        {
            PathfinderDiscs.OnLocalClear(__instance, reelId);
        }
    }
}
