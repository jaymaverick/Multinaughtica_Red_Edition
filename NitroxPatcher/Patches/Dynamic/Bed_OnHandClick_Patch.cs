using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A bed that other players lie in already: a narrow bed is refused, a double bed only on the side that is taken (the player walks around and gets in on the free side). Each game
///     only knows its own use of a bed, so without this two players lie in the same place.
/// </summary>
public sealed partial class Bed_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((Bed t) => t.OnHandClick(default(GUIHand)));

    // The instance is taken as a MonoBehaviour: if Bed inherits OnHandClick instead of overriding it, the patched method is shared with other hand targets, which are left alone
    public static bool Prefix(MonoBehaviour __instance)
    {
        return __instance is not Bed bed || Resolve<SleepManager>().TryUseBed(bed);
    }
}
