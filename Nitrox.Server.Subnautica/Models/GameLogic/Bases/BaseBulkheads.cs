using System.IO;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
///     Keeps the bulkhead doors of a base in its stored faces (<c>BaseData.Faces</c>), where the game keeps them: a face with a bulkhead is either <c>BulkheadClosed</c> or
///     <c>BulkheadOpened</c>. A player who joins gets the doors with the base, and a piece that is built or deconstructed replaces them with what the builder has.
/// </summary>
internal static class BaseBulkheads
{
    /// <summary><c>Base.FaceType.BulkheadClosed</c></summary>
    public const byte CLOSED = 7;

    /// <summary><c>Base.FaceType.BulkheadOpened</c></summary>
    public const byte OPENED = 8;

    /// <summary>The number of <c>Base.Direction</c>s: a cell has this many faces, one after the other.</summary>
    public const int FACES_PER_CELL = 6;

    /// <summary>
    ///     Stores the state of a door. Only a face that is a bulkhead already is changed, so a door that this layout does not have can never damage the base.
    /// </summary>
    public static bool TrySetOpened(BaseData baseData, BulkheadDoorMetadata door, out string reason)
    {
        if (door.Face is not { } face)
        {
            reason = "it does not say which door it is";
            return false;
        }
        if (baseData?.Faces == null)
        {
            reason = "the base has no stored faces";
            return false;
        }

        NitroxInt3 shape = baseData.BaseShape;
        int x = face.Cell.X + baseData.Anchor.X;
        int y = face.Cell.Y + baseData.Anchor.Y;
        int z = face.Cell.Z + baseData.Anchor.Z;
        if (x < 0 || y < 0 || z < 0 || x >= shape.X || y >= shape.Y || z >= shape.Z || face.Direction is < 0 or >= FACES_PER_CELL)
        {
            reason = "it is outside the stored base";
            return false;
        }

        try
        {
            byte[] faces = BaseCellGrid.Decompress(baseData.Faces, baseData.PreCompressionSize * FACES_PER_CELL);
            // Same order as the cells, see BaseCellGrid
            int index = ((z * shape.Y + y) * shape.X + x) * FACES_PER_CELL + face.Direction;
            if (index >= faces.Length || faces[index] is not (CLOSED or OPENED))
            {
                reason = $"the stored base has no bulkhead there (face type {(index < faces.Length ? faces[index].ToString() : "none")})";
                return false;
            }

            faces[index] = door.Opened ? OPENED : CLOSED;
            baseData.Faces = BaseCellGrid.Compress(faces);
            reason = null;
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            reason = $"the stored faces could not be read ({exception.GetType().Name})";
            return false;
        }
    }
}
