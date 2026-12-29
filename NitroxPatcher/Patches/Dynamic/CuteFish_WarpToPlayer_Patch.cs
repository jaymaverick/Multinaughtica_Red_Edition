using System.Reflection;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// A Cuddlefish that was told to stay does not warp to the player.
/// </summary>
public sealed partial class CuteFish_WarpToPlayer_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CuteFish t) => t.WarpToPlayer());

    public static bool Prefix(CuteFish __instance)
    {
        return __instance.followingPlayer;
    }
}
