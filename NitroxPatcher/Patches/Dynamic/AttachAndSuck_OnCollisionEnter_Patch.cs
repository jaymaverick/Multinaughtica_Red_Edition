using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.VehicleUpgrades;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// K18, Bleeder: the contact that starts a Bleeder's attack is a physics callback that runs on the copy of the Bleeder of every client. Vanilla decides whether the contact is
/// valid (target free, 4 s since the last attack, player not in a sub or a walkable interior, attackable); when it accepted a new target, the local player asks for the exclusive
/// simulation lock of the Bleeder so that the attack, which only runs on the client that simulates the creature, runs here (<see cref="BleederClaims" />).
/// A player on a Seamoth's rider bar is a child of the Seamoth and counts as inside it: vanilla's contact check does not know the rider bar and took a Bleeder that bumped into the hull
/// as a contact with the rider, and the attached Bleeder's attack then wore the Seamoth down until it exploded. The same happened to a player piloting a Seamoth: the copy of a Bleeder that
/// another player simulates is pushed into the hull and took the pilot as its target, and its bites (5 every second, without a dealer) went to the vehicle. No contact is accepted while the local
/// player rides, pilots a vehicle or is inside a sub, and a contact with a remote player's body is undone at once (the remote player's own client handles it).
/// </summary>
public sealed partial class AttachAndSuck_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((AttachAndSuck t) => t.OnCollisionEnter(default));

    public static bool Prefix(AttachAndSuck __instance, out BleederAttachTarget __state)
    {
        __state = __instance.currentTarget;
        Player player = Player.main;
        return !RiderBars.IsLocalRiding && !(player && (player.GetVehicle() || player.IsInSub()));
    }

    public static void Postfix(AttachAndSuck __instance, BleederAttachTarget __state)
    {
        // Vanilla refused the contact (or it was the target we already have)
        if (!__instance.currentTarget || __instance.currentTarget == __state)
        {
            return;
        }

        // Only the local player is a Bleeder's target on this client: a remote player's body is a copy of the player's (with its own attach target), and a Bleeder that took hold of it
        // here attacked whatever that body hangs in. A rider's body is a child of the Seamoth, and the attack wore the Seamoth down (5 every second) until it exploded. The remote player's
        // own client decides about a contact with them.
        Player owner = __instance.currentTarget.GetComponentInParent<Player>();
        if (!Player.main || owner != Player.main)
        {
            Log.Info($"[Bleeder] {__instance.name} took hold of {__instance.currentTarget.name}, which is not the local player: let go");
            __instance.SetDetached();
            return;
        }

        // A Bleeder the server does not know (a local-only spawn) keeps the vanilla behaviour: nobody else could simulate it
        if (__instance.TryGetNitroxId(out NitroxId id))
        {
            BleederClaims.Claim(__instance, id);
        }
    }
}
