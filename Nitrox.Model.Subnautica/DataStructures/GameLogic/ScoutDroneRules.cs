using System;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
/// The pure rules of the Cyclops scout drone (docs/coop/VEHICLE_UPGRADES.md, feature group 3, station 4): the thrust that makes it a multiple of the Seamoth, the static and the black fade of a weak signal and the leash
/// past the range, and the clock of a flight (the drone is launched for a set time and the next one waits for a cooldown). The drone itself is the game's camera drone (<c>MapRoomCamera</c>); these are the numbers that the mod changes about it. The numbers of the game that they build on are read from its code
/// and from the drone's prefab (see the design note scout_drone_design.md).
/// </summary>
public static class ScoutDroneRules
{
    /// <summary>How long the client waits for the server to answer a launch before it gives up, seconds (the server waits for the simulator's payment up to <see cref="PAY_TIMEOUT_MILLISECONDS" />).</summary>
    public const float REQUEST_TIMEOUT_SECONDS = 5f;

    /// <summary>How long the server waits for the simulator to pay a launch, ms; a launch that is not paid by then is given up and the console is free again.</summary>
    public const long PAY_TIMEOUT_MILLISECONDS = 4000L;

    /// <summary>
    /// How long past its time the server lets a drone fly before it ends it itself, ms: the pilot's client ends it on time and says so; this is for a client that does not (it froze, or its clock runs slow), and it is
    /// generous enough that the network's delay never ends a flight before the pilot's own client does.
    /// </summary>
    public const long SERVER_GRACE_MILLISECONDS = 3000L;

    /// <summary>The countdown on the drone's HUD turns into a warning this many seconds before the drone self-destructs.</summary>
    public const float WARNING_SECONDS = 10f;

    /// <summary>The pilot sends where the drone is this often while it moves or its lights change, seconds.</summary>
    public const float POSE_INTERVAL_SECONDS = 0.1f;

    /// <summary>A drone that sits still is still sent this often, seconds (its last place and lights must arrive: the pose travels unreliably).</summary>
    public const float POSE_RESEND_SECONDS = 1f;

    /// <summary>The game's thrust of the camera drone, m/s squared, in <c>MapRoomCamera.FixedUpdate</c> (a literal there).</summary>
    public const float VANILLA_THRUST = 20f;

    /// <summary>The forward top speed of a Seamoth in this build, m/s (measured: the design notes (not part of this repository)). The speed factor of the drone is a multiple of it.</summary>
    public const float SEAMOTH_TOP_SPEED = 11f;

    /// <summary>How far past the range the picture goes black, as a fraction of the range.</summary>
    public const float BLACK_SPAN = 0.1f;

    /// <summary>The most that the black fade covers the picture (the game's own cap).</summary>
    public const float MAX_BLACK = 0.99f;

    /// <summary>The drone needs at least this much room in the denominator of the thrust formula (a drag of 50 per second at 50 steps per second would divide by zero).</summary>
    private const float MIN_DAMPING = 0.05f;

    /// <summary>
    /// The thrust (m/s squared, added with the acceleration force mode every physics step) that makes the drone's top speed <paramref name="speedFactor" /> times the Seamoth's. A body that is pushed by an
    /// acceleration a every step and slowed by the rigidbody's drag d settles where the push of a step equals what the drag takes: v = a (1 - d dt) / d, so a = v d / (1 - d dt).
    /// </summary>
    public static float ThrustAcceleration(float speedFactor, float drag, float fixedDeltaTime)
    {
        if (!IsNumber(speedFactor) || !IsNumber(drag) || !IsNumber(fixedDeltaTime) || speedFactor <= 0f || drag <= 0f || fixedDeltaTime <= 0f)
        {
            return VANILLA_THRUST;
        }
        float damping = Math.Max(MIN_DAMPING, 1f - drag * fixedDeltaTime);
        return speedFactor * SEAMOTH_TOP_SPEED * drag / damping;
    }

    /// <summary>
    /// How much static covers the picture (0 to 1): none up to <paramref name="staticStart" /> of the range, then rising evenly to full at the range. The game's own effect takes this number as it is (it
    /// has its distance and 250 m hard coded; the mod puts its own in after the game's).
    /// </summary>
    public static float Noise(float distance, float range, float staticStart)
    {
        if (!IsNumber(distance) || !IsNumber(range) || range <= 0f)
        {
            return 0f;
        }
        float start = range * Math.Min(0.99f, Math.Max(0f, IsNumber(staticStart) ? staticStart : 0f));
        float span = Math.Max(range - start, 1f);
        return Clamp01((distance - start) / span);
    }

    /// <summary>How black the picture is (0 to <see cref="MAX_BLACK" />): nothing up to the range, then fading to black over <see cref="BLACK_SPAN" /> of the range.</summary>
    public static float Fader(float distance, float range)
    {
        if (!IsNumber(distance) || !IsNumber(range) || range <= 0f)
        {
            return 0f;
        }
        float span = Math.Max(range * BLACK_SPAN, 1f);
        return Math.Min(MAX_BLACK, Math.Max(0f, (distance - range) / span));
    }

    /// <summary>Whether the drone is past its range (the signal is lost: the controls only let it come back).</summary>
    public static bool IsPastRange(float distance, float range)
    {
        return IsNumber(distance) && IsNumber(range) && range > 0f && distance > range;
    }

    /// <summary>
    /// The leash: the direction the operator wants to go (world space, at most unit length) with the part that points away from home taken out once the drone is past its range. Home is the unit vector
    /// (<paramref name="ux" />, <paramref name="uy" />, <paramref name="uz" />) from the dock to the drone. Inside the range nothing changes. A direction that leads back or sideways is kept whole.
    /// </summary>
    public static (float X, float Y, float Z) Leash(float distance, float range, float ux, float uy, float uz, float wx, float wy, float wz)
    {
        if (!IsPastRange(distance, range))
        {
            return (wx, wy, wz);
        }
        float outward = wx * ux + wy * uy + wz * uz;
        return outward <= 0f ? (wx, wy, wz) : (wx - outward * ux, wy - outward * uy, wz - outward * uz);
    }

    /// <summary>The time a flight has, in ms of the server's clock, from the lifetime in seconds (at least one second; a lifetime that is no number is the default).</summary>
    public static long LifetimeMilliseconds(float lifetimeSeconds, float defaultSeconds)
    {
        float seconds = IsNumber(lifetimeSeconds) && lifetimeSeconds > 0f ? lifetimeSeconds : defaultSeconds;
        return (long)(Math.Max(1f, seconds) * 1000f);
    }

    /// <summary>The cooldown in ms of the server's clock (none for zero, a negative number or one that is no number).</summary>
    public static long CooldownMilliseconds(float cooldownSeconds)
    {
        return IsNumber(cooldownSeconds) && cooldownSeconds > 0f ? (long)(cooldownSeconds * 1000f) : 0L;
    }

    /// <summary>Seconds left until <paramref name="untilMilliseconds" /> (never below zero).</summary>
    public static float SecondsLeft(long untilMilliseconds, long nowMilliseconds)
    {
        return untilMilliseconds > nowMilliseconds ? (untilMilliseconds - nowMilliseconds) / 1000f : 0f;
    }

    /// <summary>The server ends a flight itself once its time and the grace (<see cref="SERVER_GRACE_MILLISECONDS" />) have passed.</summary>
    public static bool IsOverdue(long endsAtMilliseconds, long nowMilliseconds)
    {
        return nowMilliseconds - endsAtMilliseconds > SERVER_GRACE_MILLISECONDS;
    }

    /// <summary>What the countdown on the HUD reads: whole seconds, rounded up, so that it shows 1 in the last second and 0 never while the drone still flies.</summary>
    public static int CountdownSeconds(float secondsLeft)
    {
        return IsNumber(secondsLeft) && secondsLeft > 0f ? (int)Math.Ceiling(secondsLeft) : 0;
    }

    /// <summary>
    /// What a launch costs as a share of a full Cyclops, in whole percent as the helm shows its power: rounded to the nearest, and at least 1 when it costs anything, so a launch never reads as free.
    /// -1 when the Cyclops' capacity is not known (no cells).
    /// </summary>
    public static int LaunchPercent(float cost, float maxPower)
    {
        if (!IsNumber(cost) || cost <= 0f)
        {
            return 0;
        }
        if (!IsNumber(maxPower) || maxPower <= 0f)
        {
            return -1;
        }
        return Math.Max(1, (int)Math.Round(100.0 * cost / maxPower, MidpointRounding.AwayFromZero));
    }

    /// <summary>Whether a Cyclops with this much power can pay a launch (creative mode or no cost: always).</summary>
    public static bool CanPayLaunch(float cost, float power, bool requiresPower)
    {
        return !requiresPower || !IsNumber(cost) || cost <= 0f || (IsNumber(power) && power >= cost);
    }

    private static float Clamp01(float value) => Math.Min(1f, Math.Max(0f, value));

    private static bool IsNumber(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
