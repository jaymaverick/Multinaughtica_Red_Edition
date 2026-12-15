using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;
using Nitrox.Model.DataStructures;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Cancels <see cref="AttackCyclops.OnCollisionEnter"/> on players not simulating the creature.
/// Replaces the bad cyclops detection to also find out about remote players in the collisioned cyclops.
/// </summary>
public sealed partial class AttackCyclops_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((AttackCyclops t) => t.OnCollisionEnter(default));

    public static bool Prefix(AttackCyclops __instance)
    {
        return !__instance.TryGetNitroxId(out NitroxId creatureId) ||
               Resolve<SimulationOwnership>().HasAnyLockType(creatureId);
    }

    /*
     * REPLACE:
     * if (Player.main != null && Player.main.currentSub != null && Player.main.currentSub.isCyclops && Player.main.currentSub.gameObject == collision.gameObject)
     * {
     *     if (this.isActive)
     * BY:
     * if (AttackCyclops_OnCollisionEnter_Patch.ShouldCollisionAnnoyCreature(collision))
     * {
     *     if (this.isActive)
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).Advance(1)
                                            .RemoveInstructions(19)
                                            .InsertAndAdvance([
                                                new CodeInstruction(OpCodes.Ldarg_1),
                                                new CodeInstruction(OpCodes.Call, Reflect.Method(() => ShouldCollisionAnnoyCreature(default)))
                                            ]).InstructionEnumeration();
    }

    /// <summary>Logs a ram into a Cyclops with players aboard for the threat indicator (<see cref="ThreatIndicatorLog" />), on the client that simulates the creature.</summary>
    public static void Postfix(AttackCyclops __instance, Collision __0, bool __runOriginal)
    {
        if (__runOriginal && __0 != null && __0.gameObject && ShouldCollisionAnnoyCreature(__0))
        {
            ThreatIndicatorLog.OnRam(__instance, __0.gameObject);
        }
    }

    public static bool ShouldCollisionAnnoyCreature(Collision collision)
    {
        return AttackCyclops_UpdateAggression_Patch.IsTargetAValidInhabitedCyclops(collision.gameObject);
    }
}
