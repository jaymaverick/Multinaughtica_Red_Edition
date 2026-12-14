using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.VehicleUpgrades;
using NitroxClient.MonoBehaviours.Vehicles;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Vehicle_OnPilotModeBegin_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Vehicle t) => t.OnPilotModeBegin());

    public static void Prefix(Vehicle __instance)
    {
        Resolve<Vehicles>().BroadcastOnPilotModeChanged(__instance.gameObject, true);
        // Somebody on this client got into a vehicle that it tows (the tower's own player included, who keeps the lock): the tow is over
        VehicleTows.OnPilotEntered(__instance);
    }

    public static void Postfix(Vehicle __instance)
    {
        // The local player got in: a Bleeder that hangs on them lets go, it would bite the vehicle otherwise
        if (Player.main && Player.main.GetVehicle() == __instance)
        {
            BleederClaims.DetachAllFrom(Player.main);
        }

        // Only the local pilot's own getting in calls this (the copies of other players are put in by RemotePlayer.SetVehicle): [Prawn] log of where the pilot and the view are
        if (__instance is Exosuit exosuit)
        {
            PrawnSeatWatch.WatchLocal(exosuit);
        }
    }
}
