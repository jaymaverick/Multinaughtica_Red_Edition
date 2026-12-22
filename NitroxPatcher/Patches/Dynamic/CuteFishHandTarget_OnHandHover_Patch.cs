using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// The game shows two commands on a Cuddlefish and handles the follow/stay button in the same method. Only the player whose game simulates the fish can make it follow or stay (its AI does
/// not run for the others), so the others only get the prompt to play with it, which works for everybody: the click for it is handled in <see cref="CuteFishHandTarget.OnHandClick" />.
/// </summary>
public sealed partial class CuteFishHandTarget_OnHandHover_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CuteFishHandTarget t) => t.OnHandHover(default));

    public static bool Prefix(CuteFishHandTarget __instance)
    {
        // A fish which is not synced belongs to the local player
        if (!__instance.cuteFish || !__instance.cuteFish.TryGetNitroxId(out NitroxId id) || Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            return true;
        }

        if (__instance.AllowedToInteract())
        {
            HandReticle.main.SetText(HandReticle.TextType.Hand, CuteFishHandTarget.playWithFishHandText, true, GameInput.Button.LeftHand);
            HandReticle.main.SetText(HandReticle.TextType.HandSubscript, string.Empty, false, GameInput.Button.None);
            HandReticle.main.SetIcon(HandReticle.IconType.Hand);
        }
        return false;
    }
}
