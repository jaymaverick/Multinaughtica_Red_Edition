using System.IO;
using System.IO.Compression;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>
///     The cells of a base as the server stores them (<c>BaseData.Cells</c>), readable without the game: which cell of the base's grid holds a piece. Plain data, no game types.
/// </summary>
/// <remarks>
///     <para>
///         The client stores <c>Base.cells</c> (one <c>Base.CellType</c> byte per cell of the grid, at least <c>Base.baseShape</c> cells) with a zero-run encoding and Deflate
///         (<c>BaseSerializationHelper.CompressData</c>), <see cref="Decompress" /> undoes both.
///     </para>
///     <para>
///         Two orders of the cells, both read from a real save (2026-12-12, a base of 7 x 2 x 14 cells with two moonpools, a multipurpose room, an observatory, corridors and
///         foundations, flooded): the grid of the cell types runs X fastest, then Y, then Z (<see cref="CellIndex" />; with this order every footprint was whole: a moonpool 4 x 3, the
///         room 3 x 3, the foundations 2 x 2, a scanner room 3 x 3 in a second base); the water of <c>BaseFloodSim</c> (<c>BaseFloodMetadata.FlatValueGrid</c>) runs Z fastest, then
///         Y, then X (<see cref="WaterIndexToCell" />; with this order all 43 wet cells were in rooms, with any other order 24 to 30 of them were in empty cells). The three cracks
///         of that base (<c>BaseLeakEntity.RelativeCell</c>, the cell minus <c>Base.anchor</c>) were each on the first cell of a piece (the moonpool, two foundations).
///     </para>
/// </remarks>
public sealed class BaseCellGrid
{
    /// <summary>
    ///     <c>Base.CellType.Empty</c>: no piece in that cell.
    /// </summary>
    public const byte EMPTY = 0;

    private readonly byte[] cells;

    public NitroxInt3 Shape { get; }
    public NitroxInt3 Anchor { get; }
    public int Size => Shape.X * Shape.Y * Shape.Z;

    public BaseCellGrid(NitroxInt3 shape, NitroxInt3 anchor, byte[] cells)
    {
        Shape = shape;
        Anchor = anchor;
        this.cells = cells;
    }

    /// <summary>
    ///     Reads the stored cells of a base. False when they cannot be read: no cells, a shape without cells, or data that does not decode to one byte per cell of the shape.
    /// </summary>
    public static bool TryCreate(NitroxInt3 shape, NitroxInt3 anchor, byte[] compressedCells, int preCompressionSize, out BaseCellGrid grid, out string reason)
    {
        grid = null;
        if (compressedCells == null)
        {
            reason = "it has no stored cells";
            return false;
        }
        if (shape.X <= 0 || shape.Y <= 0 || shape.Z <= 0)
        {
            reason = $"its shape {shape.X} x {shape.Y} x {shape.Z} has no cells";
            return false;
        }
        int size = shape.X * shape.Y * shape.Z;
        // The arrays of a base can be longer than its shape (seen in a save: a 3 x 1 x 4 base with 24 stored cells, the last 12 zeros): the cells of the shape are the first ones
        if (preCompressionSize < size)
        {
            reason = $"its {preCompressionSize} stored cells do not fit its shape of {size} cells";
            return false;
        }

        try
        {
            grid = new BaseCellGrid(shape, anchor, Decompress(compressedCells, preCompressionSize));
            reason = null;
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException or IOException)
        {
            reason = $"its stored cells could not be read ({exception.GetType().Name})";
            return false;
        }
    }

    /// <summary>
    ///     The cell type at a cell of the grid, <see cref="EMPTY" /> outside the grid.
    /// </summary>
    public byte GetCellType(int x, int y, int z)
    {
        if (x < 0 || y < 0 || z < 0 || x >= Shape.X || y >= Shape.Y || z >= Shape.Z)
        {
            return EMPTY;
        }
        return cells[CellIndex(x, y, z)];
    }

    /// <summary>
    ///     A piece is in the cell of a crack (<c>BaseLeakEntity.RelativeCell</c>, which is relative to the anchor of the base).
    /// </summary>
    public bool HasPieceAtRelativeCell(NitroxInt3 relativeCell)
    {
        return GetCellType(relativeCell.X + Anchor.X, relativeCell.Y + Anchor.Y, relativeCell.Z + Anchor.Z) != EMPTY;
    }

    /// <summary>
    ///     A piece is in the cell of a value of the stored water (<c>BaseFloodMetadata.FlatValueGrid</c>, which has one value per cell of the grid).
    /// </summary>
    public bool HasPieceAtWaterIndex(int waterIndex)
    {
        if (waterIndex < 0 || waterIndex >= Size)
        {
            return false;
        }
        (int x, int y, int z) = WaterIndexToCell(waterIndex);
        return GetCellType(x, y, z) != EMPTY;
    }

    /// <summary>
    ///     The index of a cell in <c>Base.cells</c>: X fastest, then Y, then Z.
    /// </summary>
    public int CellIndex(int x, int y, int z)
    {
        return (z * Shape.Y + y) * Shape.X + x;
    }

    /// <summary>
    ///     The cell of an index of the water grid: Z fastest, then Y, then X.
    /// </summary>
    public (int X, int Y, int Z) WaterIndexToCell(int waterIndex)
    {
        int z = waterIndex % Shape.Z;
        int y = waterIndex / Shape.Z % Shape.Y;
        int x = waterIndex / (Shape.Z * Shape.Y);
        return (x, y, z);
    }

    /// <summary>
    ///     Same encoding as <c>BaseSerializationHelper.CompressBytes</c> of the client, see <see cref="Decompress" />.
    /// </summary>
    public static byte[] Compress(byte[] values)
    {
        using MemoryStream output = new();
        using (DeflateStream stream = new(output, CompressionLevel.Optimal))
        using (BinaryWriter writer = new(stream))
        {
            ushort zeroCounter = 0;
            foreach (byte value in values)
            {
                if (value == 0 && zeroCounter != ushort.MaxValue)
                {
                    zeroCounter++;
                    continue;
                }
                writer.Write(zeroCounter);
                writer.Write(value);
                zeroCounter = 0;
            }
            if (zeroCounter != 0)
            {
                writer.Write(zeroCounter);
            }
        }
        return output.ToArray();
    }

    /// <summary>
    ///     Undoes <c>BaseSerializationHelper.CompressBytes</c> of the client: Deflate, then alternating runs of zeros (a 16 bit count) and single values.
    /// </summary>
    public static byte[] Decompress(byte[] compressed, int size)
    {
        using MemoryStream input = new(compressed);
        using DeflateStream stream = new(input, CompressionMode.Decompress);
        using BinaryReader reader = new(stream);
        byte[] result = new byte[size];

        int i = 0;
        bool zeroPart = true;
        while (i < size)
        {
            if (zeroPart)
            {
                ushort zeroLength = reader.ReadUInt16();
                if (i + zeroLength > size)
                {
                    throw new InvalidDataException($"A run of {zeroLength} zeros at {i} goes beyond the {size} cells");
                }
                i += zeroLength;
            }
            else
            {
                result[i] = reader.ReadByte();
                i++;
            }
            zeroPart = !zeroPart;
        }

        return result;
    }
}

/// <summary>
///     Which stored cracks and water of a base belong to no piece any more (a room was deconstructed, the layout changed) and are dropped by the server. Plain data, no game types.
/// </summary>
/// <remarks>
///     The server keeps every crack (<c>BaseLeakEntity</c>) until a repair reaches it and the water of every cell (<c>BaseFloodMetadata</c>) as the player who simulates the base sent
///     it. Nothing removed either when the piece under it was deconstructed: a later piece in the same cell got the old crack back at the next join or resync. Only what lies in a cell
///     with no piece at all is dropped, and the water only when the base's layout and its water agree for the most part (see <see cref="CleanWater" />).
/// </remarks>
public static class BaseLeftoverRules
{
    /// <summary>
    ///     Water at or below this level is no water (the simulation leaves tiny remainders while it drains).
    /// </summary>
    public const float WET_LEVEL = 0.01f;

    public static bool IsLeftoverCrack(BaseCellGrid grid, NitroxInt3 relativeCell)
    {
        return !grid.HasPieceAtRelativeCell(relativeCell);
    }

    public enum WaterCleanResult
    {
        /// <summary>No water, or none outside the pieces: nothing to change.</summary>
        Unchanged,
        /// <summary>Water outside the pieces was set to 0 (the returned grid).</summary>
        Cleaned,
        /// <summary>The water grid has another size than the base: it belongs to another layout, clients ignore it already, it is left as it is.</summary>
        OtherLayout
    }

    /// <summary>
    ///     Sets the water of the cells without a piece to 0. Returns a new grid only for <see cref="WaterCleanResult.Cleaned" />, otherwise the given one.
    /// </summary>
    /// <param name="wetCells">The cells with water before the cleaning.</param>
    /// <param name="clearedCells">The cells whose water was set to 0.</param>
    public static WaterCleanResult CleanWater(BaseCellGrid grid, float[] water, out float[] cleaned, out int wetCells, out int clearedCells)
    {
        cleaned = water;
        wetCells = 0;
        clearedCells = 0;
        if (water == null)
        {
            return WaterCleanResult.Unchanged;
        }
        if (water.Length != grid.Size)
        {
            return WaterCleanResult.OtherLayout;
        }

        for (int i = 0; i < water.Length; i++)
        {
            if (water[i] > WET_LEVEL)
            {
                wetCells++;
                if (!grid.HasPieceAtWaterIndex(i))
                {
                    clearedCells++;
                }
            }
        }

        if (clearedCells == 0)
        {
            return WaterCleanResult.Unchanged;
        }
        // Water is cleaned however much of it lies outside the pieces: a removed room holds most of the water of a small base, and water in a cell without a piece can never drain
        // (a base kept 1.00 of water in an empty cell until a corridor was built there). The cell orders were checked against real saves (every wet cell of a flooded base in a piece).
        cleaned = (float[])water.Clone();
        for (int i = 0; i < cleaned.Length; i++)
        {
            if (cleaned[i] != 0f && !grid.HasPieceAtWaterIndex(i))
            {
                cleaned[i] = 0f;
            }
        }
        return WaterCleanResult.Cleaned;
    }
}
