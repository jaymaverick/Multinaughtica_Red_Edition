using System.Reflection;
using NitroxClient.GameLogic.VehicleUpgrades;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// A tower and the vehicle it tows do not damage each other when they bump (<see cref="VehicleTows.AreTowPartners" />): neither the damage dealt to the other nor the hull's own share of the impact. Every
/// other collision is the game's own. The impact sound of such a bump is skipped with it.
/// </summary>
public sealed partial class DealDamageOnImpact_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DealDamageOnImpact t) => t.OnCollisionEnter(default));

    public static bool Prefix(DealDamageOnImpact __instance, Collision __0)
    {
        return !VehicleTows.AreTowPartners(__instance.gameObject, __0);
    }
}
