using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
/// The tags and the small checks of the server's scanner room log. <c>[ScannerRoom]</c>: the room (a <c>MapRoomEntity</c>) added, moved to another cell, removed, its scan target changed.
/// <c>[Cameras]</c>: a packet about a scanner room's camera. The cameras in the docks are not entities (every client makes its own, see the client's <c>ScannerRoomLog</c>): the server only
/// hears of a camera once a player picks it up, drops it or destroys it. The Scout Drone of the Cyclops has its own TechType and is not counted here.
/// </summary>
internal static class ScannerRoomLogRules
{
    public const string ROOM_TAG = "[ScannerRoom]";
    public const string CAMERA_TAG = "[Cameras]";
    public const string CAMERA_TECH_TYPE = "MapRoomCamera";

    public static bool IsScannerRoomCamera(Entity? entity)
    {
        return entity?.TechType?.Name == CAMERA_TECH_TYPE;
    }

    public static string TargetOf(EntityMetadata? metadata)
    {
        return metadata is MapRoomMetadata { TypeToScan: not null } roomMetadata ? roomMetadata.TypeToScan.Name : "None";
    }
}
