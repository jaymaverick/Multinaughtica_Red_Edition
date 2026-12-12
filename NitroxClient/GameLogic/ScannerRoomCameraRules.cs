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
}
