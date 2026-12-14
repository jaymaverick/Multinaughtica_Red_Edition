using System.Reflection;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// A vehicle that bumps into a Biter, Bleeder or Blighter (<see cref="SmallCreatureVehicleRules" />) takes no impact damage from it. In single player such a bump does nothing worth noting, but in
/// co-op the copy of a fish that another player simulates is pushed to where that player's fish is: a swarm that goes for a player on a Seamoth's rider bar is pushed into the hull again and
/// again, and the impacts wore an empty Seamoth down until it exploded (no bite was involved: the hit had no creature as its dealer). The fish itself still takes the impact as in vanilla:
/// only the vehicle's own share is dropped (<see cref="LiveMixin_TakeDamage_Patch" /> reads <see cref="ShieldedVehicle" />).
/// </summary>
public sealed partial class DealDamageOnImpact_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DealDamageOnImpact t) => t.OnCollisionEnter(default));

    /// <summary>The live mixin of the vehicle whose impact with a small fish is being handled, for the duration of the call.</summary>
    public static LiveMixin ShieldedVehicle { get; private set; }

    public static void Prefix(DealDamageOnImpact __instance, object[] __args, out LiveMixin __state)
    {
        __state = ShieldedVehicle;
        if (__args is not { Length: >= 1 } || __args[0] is not Collision collision || !collision.gameObject || !__instance.GetComponent<Vehicle>())
        {
            return;
        }

        Creature creature = collision.gameObject.GetComponentInParent<Creature>();
        if (creature && SmallCreatureVehicleRules.CannotHurtVehicles(CraftData.GetTechType(creature.gameObject)))
        {
            ShieldedVehicle = __instance.GetComponent<LiveMixin>();
        }
    }

    public static void Finalizer(LiveMixin __state)
    {
        ShieldedVehicle = __state;
    }
}
