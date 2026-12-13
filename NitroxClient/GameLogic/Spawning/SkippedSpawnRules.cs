namespace NitroxClient.GameLogic.Spawning;

/// <summary>
/// What the client does about a world entity whose spawn was skipped because its cell was not awake (<see cref="WorldEntitySpawner" />).
/// </summary>
/// <remarks>
/// A skip is only harmless when the server sends the cell again: it does that when the client reports the cell as loaded (<c>CellVisibilityChanged</c>), and the client only
/// reports a cell that it does not list as loaded already (<see cref="Terrain" />). A cell that went to sleep through <c>EntityCell.SleepAsync</c> was taken off that list, so
/// its next wake asks again and the skipped entity comes back with the whole cell. A cell that is not awake but still on the list never asks again: the server keeps it as
/// loaded, the next wake reports nothing, and the skipped entity is missing on this client until the cell goes through a full sleep and wake.
/// The play session of 2026-12-13 hit this with Lifepod 4: the root of the pod (a level 2 cell at the surface above the Crash Zone) was skipped on one client in the states
/// <c>QueuedForAwake</c> and <c>IsAsleep</c>, never came again, and that player swam through the pod that the other player saw and looted.
/// </remarks>
internal static class SkippedSpawnRules
{
    public const string STATE_QUEUED_FOR_AWAKE = "QueuedForAwake";
    public const string STATE_IS_ASLEEP = "IsAsleep";

    /// <summary>
    /// Whether the cell has to be taken off the client's list of loaded cells (and reported as unloaded to the server) so that its next wake asks the server for it again.
    /// </summary>
    /// <param name="cellState">The state of the cell when the spawn was skipped (the name of <c>EntityCell.State</c>, or <see cref="SkippedSpawnTracker.STATE_NO_CELL" />)</param>
    /// <param name="listedAsLoaded">The client still lists the cell as loaded (<see cref="Terrain" />), so the server does too</param>
    /// <returns>
    /// True for a cell that is waiting to wake, asleep, or gone while it is still listed. False when it is not listed (its next wake asks again by itself) and for a cell that
    /// is in the middle of waking or sleeping: its wake reported it already, and taking it off the list there could leave it never reported again.
    /// </returns>
    public static bool MustAskAgain(string cellState, bool listedAsLoaded)
    {
        if (!listedAsLoaded)
        {
            return false;
        }

        return cellState is STATE_QUEUED_FOR_AWAKE or STATE_IS_ASLEEP or SkippedSpawnTracker.STATE_NO_CELL;
    }
}
