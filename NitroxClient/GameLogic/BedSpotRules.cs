using System.Collections.Generic;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.GameLogic;

/// <summary>
///     Who may lie down in a bed that other players lie in already. Each game only knows its own bed use (vanilla <c>Bed.inUseMode</c> is local), so without this two players lie in one
///     place. A narrow bed has room for one player, a double bed for one on each side: a player gets in on the side he stands on (vanilla puts him on that side), so a side that is taken
///     is refused and he has to walk around to the free one. Plain values, no game types, so that it can be tested; <see cref="SleepManager" /> asks.
/// </summary>
public static class BedSpotRules
{
    public enum Answer
    {
        /// <summary>The place is free.</summary>
        FREE,

        /// <summary>A narrow bed, or both sides of a double bed, are taken.</summary>
        BED_TAKEN,

        /// <summary>The side of a double bed the player stands on is taken, the other is free.</summary>
        SIDE_TAKEN
    }

    /// <summary>The side of the bed a point is on, from its x in the space of the bed's entity.</summary>
    public static BedSide SideOf(float localX) => localX < 0f ? BedSide.LEFT : BedSide.RIGHT;

    /// <param name="narrowBed">The bed has room for one player.</param>
    /// <param name="takenSides">The sides the other players lie on, one entry per player.</param>
    /// <param name="side">The side the player who wants to lie down stands on.</param>
    public static Answer Check(bool narrowBed, IReadOnlyCollection<BedSide> takenSides, BedSide side)
    {
        if (takenSides.Count == 0)
        {
            return Answer.FREE;
        }

        if (narrowBed)
        {
            return Answer.BED_TAKEN;
        }

        bool leftTaken = false;
        bool rightTaken = false;
        foreach (BedSide taken in takenSides)
        {
            leftTaken |= taken == BedSide.LEFT;
            rightTaken |= taken == BedSide.RIGHT;
        }

        if (leftTaken && rightTaken)
        {
            return Answer.BED_TAKEN;
        }

        bool mineTaken = side == BedSide.LEFT ? leftTaken : rightTaken;
        return mineTaken ? Answer.SIDE_TAKEN : Answer.FREE;
    }
}
