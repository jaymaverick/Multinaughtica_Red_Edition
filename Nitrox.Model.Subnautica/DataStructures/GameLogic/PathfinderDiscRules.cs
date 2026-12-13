using System;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
/// The limits and the checks of the shared discs of the Pathfinder Tool (the game's <c>DiveReel</c>, docs/coop/PATHFINDER.md), used by the server, which enforces them, and by the client, which stays inside
/// them. Pure numbers, so that they are tested.
/// </summary>
public static class PathfinderDiscRules
{
    /// <summary>The name of the Pathfinder Tool's tech type in the game.</summary>
    public const string TECH_TYPE_NAME = "DiveReel";

    /// <summary>The most discs one tool has out at a time (the game's <c>DiveReel.maxNodes</c>); one more is refused.</summary>
    public const int MAX_DISCS_PER_REEL = 20;

    /// <summary>
    /// Seconds after a throw that the thrower's client reports where the disc came to rest. A disc is thrown with a push and drifts a few metres before it stops; the others replay the push at once and are
    /// moved to the resting place then, which is also the place the server keeps.
    /// </summary>
    public const float SETTLE_SECONDS = 4f;

    /// <summary>The push the game gives a thrown disc (<c>DiveReel.CreateNewNode</c>: <c>forward * 800</c>).</summary>
    public const float THROW_FORCE = 800f;

    /// <summary>Seconds between two blinks of the discs (the game's <c>DiveReel.blinkDelay</c>).</summary>
    public const float BLINK_SECONDS = 5f;

    public static bool IsPathfinder(string? techTypeName) => string.Equals(techTypeName, TECH_TYPE_NAME, StringComparison.Ordinal);

    /// <summary>A place in the world (the same bounds as the marks of the Cyclops navigator).</summary>
    public static bool IsValidPosition(float x, float y, float z) => CyclopsNavRules.IsValidPosition(x, y, z);

    /// <summary>The direction of a throw: a unit vector, or zero for a disc that is placed without a push (a joining player is sent the discs that are out that way).</summary>
    public static bool IsValidThrow(float x, float y, float z)
    {
        if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z))
        {
            return false;
        }
        float lengthSquared = x * x + y * y + z * z;
        return lengthSquared == 0f || Math.Abs(lengthSquared - 1f) < 0.05f;
    }

    // net472 has no float.IsFinite
    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
