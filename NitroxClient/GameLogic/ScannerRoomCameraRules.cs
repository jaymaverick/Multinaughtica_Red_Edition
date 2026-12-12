using System;
using System.Collections.Generic;
using System.Linq;

namespace NitroxClient.GameLogic;

/// <summary>
/// What happens to the cameras of a scanner room's docks (<see cref="ScannerRoomCameras" />). Plain data, no game types.
/// </summary>
public static class ScannerRoomCameraRules
{
    /// <summary>
    /// A camera without a Nitrox id is this player's own copy of a dock camera (every client makes its own): taken into the inventory it would get an id and become a real item while
    /// the other players keep theirs. A camera with an id is an item the server knows (crafted, or picked up and dropped before) and can be picked up as any item.
    /// </summary>
    public static bool MayBePickedUp(bool cameraHasNitroxId)
    {
        return cameraHasNitroxId;
    }

    /// <summary>
    /// After its room went away: a local camera that is still out of a dock has nowhere to go back to and exists on this client only, so it goes too. A camera with an id is an item the
    /// server keeps and stays; a camera in a dock goes with its dock anyway.
    /// </summary>
    public static bool ShouldRemoveWithRoom(bool cameraHasNitroxId, bool cameraIsDocked)
    {
        return !cameraHasNitroxId && !cameraIsDocked;
    }

    /// <summary>
    /// Positions closer than this (in metres, in the room's frame) count as equal when the docks are ordered: two clients build the same room, but a float can differ in its last digits.
    /// </summary>
    public const float DOCK_ORDER_STEP = 0.1f;

    /// <summary>
    /// The order of a room's docks that every client agrees on (the dock numbers of <c>MapRoomMetadata.CameraState</c>): by their position in the room's own frame, x first, then z, then y,
    /// each rounded to <see cref="DOCK_ORDER_STEP" />. Returns the indices of <paramref name="localPositions" /> in that order.
    /// </summary>
    public static List<int> OrderDocks(IReadOnlyList<(float X, float Y, float Z)> localPositions)
    {
        static long Step(float value) => (long)Math.Round(value / DOCK_ORDER_STEP);

        return Enumerable.Range(0, localPositions.Count)
                         .OrderBy(index => Step(localPositions[index].X))
                         .ThenBy(index => Step(localPositions[index].Z))
                         .ThenBy(index => Step(localPositions[index].Y))
                         .ThenBy(index => index)
                         .ToList();
    }

    /// <summary>
    /// Where another player left a dock camera is put on this client's copy, unless this player is flying that copy right now (their own let-go will tell the others where it ends up).
    /// </summary>
    public static bool ShouldPutReceivedState(bool controlledHere)
    {
        return !controlledHere;
    }

    /// <summary>How often the pilot's client sends where a dock camera is (at most; nothing is sent while it stands still).</summary>
    public const float POSE_INTERVAL_SECONDS = 0.1f;

    /// <summary>Smaller moves than these (metres, degrees) are not sent.</summary>
    public const float POSE_MIN_DISTANCE = 0.02f;

    public const float POSE_MIN_ANGLE = 0.5f;

    /// <summary>A camera that sits still is still sent this often (its last pose and lights must arrive).</summary>
    public const float POSE_RESEND_SECONDS = 1f;

    /// <summary>How fast a copy closes the gap to the pilot's camera (per second): about a pose interval behind.</summary>
    public const float FOLLOW_RATE = 12f;

    public static bool PoseChanged(float distanceMoved, float degreesTurned)
    {
        return distanceMoved >= POSE_MIN_DISTANCE || degreesTurned >= POSE_MIN_ANGLE;
    }

    /// <summary>The share of the remaining gap a copy closes in a frame of <paramref name="deltaTime" /> seconds (0 to 1, the same speed at any frame rate).</summary>
    public static float FollowBlend(float deltaTime)
    {
        if (deltaTime <= 0f)
        {
            return 0f;
        }
        return 1f - (float)Math.Exp(-FOLLOW_RATE * deltaTime);
    }

    /// <summary>A dock camera that somebody flies can be flown by that player only (asked of a camera that has a pilot).</summary>
    public static bool MayFly(bool flownByThisPlayer)
    {
        return flownByThisPlayer;
    }
}

