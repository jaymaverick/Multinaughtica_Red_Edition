using System;

namespace NitroxClient.GameLogic.VehicleUpgrades;

/// <summary>What the players aboard a tower hear about the health of the vehicle it tows (<see cref="TowDamageWatch" />).</summary>
public enum TowDamageAlert
{
    None,

    /// <summary>The towed vehicle lost health (a creature, crush depth, the terrain...). Said again only after <see cref="TowDamageWatch.HIT_COOLDOWN_SECONDS" />.</summary>
    Hit,

    /// <summary>The towed vehicle's hull fell to half or below.</summary>
    Half,

    /// <summary>The towed vehicle's hull fell to a quarter or below.</summary>
    Quarter
}

/// <summary>
/// Watches the health of a towed vehicle and says when the players aboard the tower should hear about it (docs/coop/VEHICLE_UPGRADES.md, tow hooks). Nobody sits in a towed vehicle, so nobody hears its own
/// damage alarm: without this a towed Seamoth can be eaten by bone sharks 50 m behind the helm of a Cyclops without anybody noticing. It speaks on events only, never as a running alarm: the first hit
/// (then quiet for <see cref="HIT_COOLDOWN_SECONDS" />), and once each when the hull falls to half and to a quarter (again only after a repair lifts it above the mark). Free of game types so that it can be tested.
/// </summary>
public sealed class TowDamageWatch
{
    /// <summary>Seconds after an alert before a further hit is announced (the marks at half and a quarter are always announced).</summary>
    public const float HIT_COOLDOWN_SECONDS = 20f;

    public const float HALF = 0.5f;
    public const float QUARTER = 0.25f;

    /// <summary>How far above a mark the hull has to be repaired before the mark is announced again.</summary>
    public const float REARM_MARGIN = 0.05f;

    /// <summary>A smaller loss (as a fraction of the full hull) is not a hit: rounding of a synced health.</summary>
    public const float MIN_LOSS = 0.001f;

    private float lastFraction = float.NaN;
    private float lastAlertAt = float.NegativeInfinity;
    private bool halfSaid;
    private bool quarterSaid;

    /// <summary>
    /// The health of the towed vehicle now, as a fraction of its full hull, at <paramref name="now" /> seconds. The first reading is the start: it announces nothing, and a vehicle hooked already below a mark is
    /// not told about that mark again.
    /// </summary>
    public TowDamageAlert Update(float healthFraction, float now)
    {
        if (float.IsNaN(healthFraction))
        {
            return TowDamageAlert.None;
        }
        if (float.IsNaN(lastFraction))
        {
            lastFraction = healthFraction;
            halfSaid = healthFraction <= HALF;
            quarterSaid = healthFraction <= QUARTER;
            return TowDamageAlert.None;
        }

        float previous = lastFraction;
        lastFraction = healthFraction;
        if (healthFraction > HALF + REARM_MARGIN)
        {
            halfSaid = false;
        }
        if (healthFraction > QUARTER + REARM_MARGIN)
        {
            quarterSaid = false;
        }
        if (!(previous - healthFraction >= MIN_LOSS))
        {
            return TowDamageAlert.None;
        }

        if (!quarterSaid && healthFraction <= QUARTER)
        {
            quarterSaid = true;
            halfSaid = true;
            lastAlertAt = now;
            return TowDamageAlert.Quarter;
        }
        if (!halfSaid && healthFraction <= HALF)
        {
            halfSaid = true;
            lastAlertAt = now;
            return TowDamageAlert.Half;
        }
        if (now - lastAlertAt >= HIT_COOLDOWN_SECONDS)
        {
            lastAlertAt = now;
            return TowDamageAlert.Hit;
        }
        return TowDamageAlert.None;
    }

    /// <summary>Whole percent of the full hull, rounded up so that a vehicle that is still alive never reads 0%, and clamped to 0..100.</summary>
    public static int Percent(float health, float maxHealth)
    {
        if (!(maxHealth > 0f) || !(health > 0f))
        {
            return 0;
        }
        return Math.Min(100, (int)Math.Ceiling(health / maxHealth * 100f - 0.0001f));
    }

    /// <summary>The line on the screen for an alert about the towed vehicle <paramref name="vehicleName" />; null for none.</summary>
    public static string Text(TowDamageAlert alert, string vehicleName)
    {
        string name = string.IsNullOrEmpty(vehicleName) ? "vehicle" : vehicleName;
        return alert switch
        {
            TowDamageAlert.Hit => $"Tow hook: the towed {name} is taking damage!",
            TowDamageAlert.Half => $"Tow hook: the towed {name} is at 50% hull!",
            TowDamageAlert.Quarter => $"Tow hook: the towed {name} is at 25% hull!",
            _ => null
        };
    }
}
