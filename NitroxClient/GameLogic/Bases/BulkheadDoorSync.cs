using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic.Bases;

/// <summary>
///     Sends the bulkhead door that the local player opens or closes and applies the doors of the others.
/// </summary>
/// <remarks>
///     The doors of a base have no id of their own, only the whole base has one. So an update says which door it is about (<see cref="BulkheadDoorMetadata.Face" />).
///     The game keeps the state of a door in the faces of the base and makes the doors again from them whenever a piece is built. Only what the local player clicked is sent: the doors that
///     are made again also go through <see cref="BulkheadDoor.SetState" />, and so do the doors of the other players.
/// </remarks>
public static class BulkheadDoorSync
{
    /// <summary>The door that the local player clicked last. It changes with the click or during the animation that the click starts.</summary>
    private static BulkheadDoor clickedDoor;

    /// <summary>The state of <see cref="clickedDoor" /> that the others know.</summary>
    private static bool sharedState;

    public static void BeforeClick(BulkheadDoor door)
    {
        clickedDoor = door;
        sharedState = door.opened;
    }

    public static void SendIfChanged(BulkheadDoor door)
    {
        if (!clickedDoor || door != clickedDoor || door.opened == sharedState)
        {
            return;
        }
        sharedState = door.opened;

        NitroxId id;
        NitroxBaseFace? face = null;
        if (door.TryGetComponentInParent(out Base @base, true))
        {
            if (!@base.TryGetNitroxId(out id) || !TryGetRelativeFace(door, @base, out NitroxBaseFace doorFace))
            {
                Log.Warn($"[{nameof(BulkheadDoorSync)}] Found no id or no face for {door.name} of {@base.name}, the other players don't get its state");
                return;
            }
            face = doorFace;
        }
        else if (door.TryGetComponentInParent(out NitroxEntity entity, true))
        {
            id = entity.Id;
        }
        else
        {
            Log.Warn($"[{nameof(BulkheadDoorSync)}] {door.name} is not part of anything with an id, the other players don't get its state");
            return;
        }

        Log.Info($"[{nameof(BulkheadDoorSync)}] {(door.opened ? "opened" : "closed")} door {face} of {id}, sent to the others");
        NitroxServiceLocator.LocateService<Entities>().BroadcastMetadataUpdate(id, new BulkheadDoorMetadata(door.opened, face));
    }

    /// <summary>
    ///     Sets the door of <paramref name="base" /> on <paramref name="relativeFace" />. False if the base has no such door.
    /// </summary>
    public static bool TryApply(Base @base, NitroxBaseFace relativeFace, bool open)
    {
        bool found = false;
        foreach (BulkheadDoor door in @base.GetComponentsInChildren<BulkheadDoor>(true))
        {
            // A ghost under the base is a Base of its own, with its own cells
            if (door.TryGetComponentInParent(out Base doorBase, true) && doorBase == @base &&
                TryGetRelativeFace(door, @base, out NitroxBaseFace doorFace) && doorFace == relativeFace)
            {
                Apply(door, open);
                found = true;

                // SetState shows the door. The base has to know too, or its next rebuild brings the old state back and water flows as before
                Base.Face face = door.GetComponentInParent<BaseDeconstructable>(true).face.Value;
                if (@base.GetFace(face) != (open ? Base.FaceType.BulkheadOpened : Base.FaceType.BulkheadClosed))
                {
                    door.NotifyStateChange();
                }
            }
        }
        return found;
    }

    public static void Apply(BulkheadDoor door, bool open)
    {
        if (door == clickedDoor)
        {
            sharedState = open;
        }
        door.SetState(open);
    }

    /// <summary>
    ///     The face of a door, with the cell relative to the anchor of the base: the cells are numbered from the corner of the base, which moves when the base grows.
    /// </summary>
    private static bool TryGetRelativeFace(BulkheadDoor door, Base @base, out NitroxBaseFace relativeFace)
    {
        if (!door.TryGetComponentInParent(out BaseDeconstructable deconstructable, true) || !deconstructable.face.HasValue)
        {
            relativeFace = default;
            return false;
        }

        Base.Face face = deconstructable.face.Value;
        relativeFace = new Base.Face(face.cell - @base.GetAnchor(), face.direction).ToDto();
        return true;
    }
}
