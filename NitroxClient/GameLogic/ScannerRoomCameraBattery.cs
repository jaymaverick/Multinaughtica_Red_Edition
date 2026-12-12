namespace NitroxClient.GameLogic;

/// <summary>
/// A scanner room's cameras never run flat (shared cameras, step 3, Jay's call: the battery adds nothing to the game in co-op, and one shared charge would need one player to own it).
/// Every frame, in place of the game's dock recharge (<c>MapRoomCamera.UpdateEnergyRecharge</c>, which draws on the base's power on every client), the battery is topped up for free, docked or
/// out, flown or not. The Scout Drone of the Cyclops keeps its own recharge (<see cref="MonoBehaviours.Cyclops.ScoutDrone.RechargeStep" />).
/// </summary>
public static class ScannerRoomCameraBattery
{
    public static void KeepFull(MapRoomCamera camera)
    {
        if (!camera)
        {
            return;
        }
        if (camera.chargingSound)
        {
            camera.chargingSound.Stop();
        }
        EnergyMixin mixin = camera.energyMixin;
        if (!mixin || mixin.capacity <= 0f || mixin.charge >= mixin.capacity)
        {
            return;
        }
        mixin.AddEnergy(mixin.capacity - mixin.charge);
    }
}
