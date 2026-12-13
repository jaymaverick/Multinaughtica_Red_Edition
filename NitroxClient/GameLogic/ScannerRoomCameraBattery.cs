namespace NitroxClient.GameLogic;

/// <summary>
/// A scanner room's cameras never run flat and take no damage (<see cref="KeepWhole" />) (shared cameras, step 3, Jay's call: the battery adds nothing to the game in co-op, and one shared charge would need one player to own it).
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

    /// <summary>
    /// A scanner room's camera takes no damage either (Jay's call, like the battery): every client has its own copy, so damage on one would never reach the others, and a camera could be gone on
    /// one screen only. Called with <see cref="KeepFull" />, every frame.
    /// </summary>
    public static void KeepWhole(MapRoomCamera camera)
    {
        if (camera && camera.TryGetComponent(out LiveMixin live) && !live.invincible)
        {
            live.invincible = true;
            ScannerRoomLog.CameraLine($"{ScannerRoomLog.NameOf(camera)} takes no damage on this client");
        }
    }
}
