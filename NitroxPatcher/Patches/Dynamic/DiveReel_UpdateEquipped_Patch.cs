using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// While the local player holds a Pathfinder Tool, the tool takes over the discs of it that this client only knows as copies (after a join, or when the tool was used by another player before), so that it
/// counts them, blinks them and takes them back like its own (docs/coop/PATHFINDER.md). Runs before the game's check of the alt tool key, so the discs are the tool's when the key is read.
/// </summary>
public sealed partial class DiveReel_UpdateEquipped_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DiveReel t) => t.UpdateEquipped(default, default));

    public static void Prefix(DiveReel __instance)
    {
        if (__instance.usingPlayer)
        {
            PathfinderDiscs.AdoptIfPending(__instance);
        }
    }
}
