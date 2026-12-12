using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Helper;
using static Nitrox.Server.Subnautica.Models.GameLogic.Bases.BaseLeftoverRules;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

[TestClass]
public class BaseLeftoverRulesTest
{
    // A small base of 4 x 2 x 3 cells, the anchor at (1, 1, 1) like a base whose first piece is not in the corner of its grid
    private static readonly NitroxInt3 shape = new(4, 2, 3);
    private static readonly NitroxInt3 anchor = new(1, 1, 1);

    private const byte ROOM = 1;
    private const byte OCCUPIED = 3;
    private const byte CORRIDOR = 4;

    private static int CellIndex(int x, int y, int z) => (z * shape.Y + y) * shape.X + x;
    private static int WaterIndex(int x, int y, int z) => (x * shape.Y + y) * shape.Z + z;

    private static byte[] Cells(params (int X, int Y, int Z, byte Type)[] pieces)
    {
        byte[] cells = new byte[shape.X * shape.Y * shape.Z];
        foreach ((int x, int y, int z, byte type) in pieces)
        {
            cells[CellIndex(x, y, z)] = type;
        }
        return cells;
    }

    private static BaseCellGrid Grid(byte[] cells)
    {
        // Compressed the way the client stores them, so this also checks that the server reads what the client writes
        BaseCellGrid.TryCreate(shape, anchor, BaseSerializationHelper.CompressBytes(cells), cells.Length, out BaseCellGrid grid, out string reason).Should().BeTrue(reason);
        return grid;
    }

    private static NitroxInt3 Relative(int x, int y, int z) => new(x - anchor.X, y - anchor.Y, z - anchor.Z);

    [TestMethod]
    public void TheServerReadsTheCellsTheClientCompressed()
    {
        byte[] cells = Cells((0, 0, 0, ROOM), (1, 0, 0, OCCUPIED), (3, 1, 2, CORRIDOR));

        BaseCellGrid.Decompress(BaseSerializationHelper.CompressBytes(cells), cells.Length).Should().Equal(cells);
    }

    [TestMethod]
    public void CellTypesAreReadXFastestThenYThenZ()
    {
        BaseCellGrid grid = Grid(Cells((3, 0, 0, ROOM), (0, 1, 0, CORRIDOR), (0, 0, 2, OCCUPIED)));

        grid.GetCellType(3, 0, 0).Should().Be(ROOM);
        grid.GetCellType(0, 1, 0).Should().Be(CORRIDOR);
        grid.GetCellType(0, 0, 2).Should().Be(OCCUPIED);
        grid.GetCellType(0, 0, 0).Should().Be(BaseCellGrid.EMPTY);
    }

    [TestMethod]
    public void WaterIsReadZFastestThenYThenX()
    {
        BaseCellGrid grid = Grid(Cells());

        grid.WaterIndexToCell(WaterIndex(3, 1, 2)).Should().Be((3, 1, 2));
        grid.WaterIndexToCell(WaterIndex(1, 0, 2)).Should().Be((1, 0, 2));
        grid.WaterIndexToCell(1).Should().Be((0, 0, 1));
    }

    [TestMethod]
    public void ACrackOnAPieceIsKept()
    {
        BaseCellGrid grid = Grid(Cells((2, 1, 1, ROOM)));

        IsLeftoverCrack(grid, Relative(2, 1, 1)).Should().BeFalse();
    }

    [TestMethod]
    public void ACrackWhosePieceWasDeconstructedIsALeftover()
    {
        BaseCellGrid grid = Grid(Cells((2, 1, 1, ROOM)));

        IsLeftoverCrack(grid, Relative(0, 0, 0)).Should().BeTrue();
    }

    [TestMethod]
    public void ACrackOutsideTheGridIsALeftover()
    {
        BaseCellGrid grid = Grid(Cells((2, 1, 1, ROOM)));

        IsLeftoverCrack(grid, new NitroxInt3(-5, 0, 0)).Should().BeTrue();
        IsLeftoverCrack(grid, new NitroxInt3(10, 0, 0)).Should().BeTrue();
    }

    [TestMethod]
    public void WaterInsideThePiecesIsLeftAsItIs()
    {
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM), (2, 1, 1, OCCUPIED)));
        float[] water = new float[grid.Size];
        water[WaterIndex(1, 1, 1)] = 1.5f;
        water[WaterIndex(2, 1, 1)] = 1.5f;

        CleanWater(grid, water, out float[] cleaned, out int wetCells, out int clearedCells).Should().Be(WaterCleanResult.Unchanged);
        cleaned.Should().BeSameAs(water);
        wetCells.Should().Be(2);
        clearedCells.Should().Be(0);
    }

    [TestMethod]
    public void TheWaterOfADeconstructedRoomIsCleared()
    {
        // Three wet cells in the rooms that stay, one in the cell of a room that is gone
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM), (2, 1, 1, OCCUPIED), (3, 1, 1, CORRIDOR)));
        float[] water = new float[grid.Size];
        water[WaterIndex(1, 1, 1)] = 1.5f;
        water[WaterIndex(2, 1, 1)] = 1.2f;
        water[WaterIndex(3, 1, 1)] = 0.8f;
        water[WaterIndex(1, 1, 2)] = 1.5f;

        CleanWater(grid, water, out float[] cleaned, out int wetCells, out int clearedCells).Should().Be(WaterCleanResult.Cleaned);
        wetCells.Should().Be(4);
        clearedCells.Should().Be(1);
        cleaned[WaterIndex(1, 1, 2)].Should().Be(0f);
        cleaned[WaterIndex(1, 1, 1)].Should().Be(1.5f);
        cleaned[WaterIndex(2, 1, 1)].Should().Be(1.2f);
        cleaned[WaterIndex(3, 1, 1)].Should().Be(0.8f);
        // The stored grid is not changed in place: the caller decides to keep the new one
        water[WaterIndex(1, 1, 2)].Should().Be(1.5f);
    }

    [TestMethod]
    public void WaterThatMostlyLiesOutsideThePiecesIsCleanedToo()
    {
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM)));
        float[] water = new float[grid.Size];
        water[WaterIndex(1, 1, 1)] = 1.5f;
        water[WaterIndex(0, 0, 0)] = 1.5f;
        water[WaterIndex(3, 0, 2)] = 1.5f;

        // A removed room takes most of the water of a small base with it (9 of 12 wet cells in a test), and 1 wet cell of 1 without a piece never drains
        CleanWater(grid, water, out float[] cleaned, out int wetCells, out int clearedCells).Should().Be(WaterCleanResult.Cleaned);
        wetCells.Should().Be(3);
        clearedCells.Should().Be(2);
        cleaned[WaterIndex(1, 1, 1)].Should().Be(1.5f);
        cleaned[WaterIndex(0, 0, 0)].Should().Be(0f);
        cleaned[WaterIndex(3, 0, 2)].Should().Be(0f);
    }

    [TestMethod]
    public void WaterOfAnotherLayoutIsLeftAsItIs()
    {
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM)));
        float[] water = new float[grid.Size + 4];
        water[0] = 1.5f;

        CleanWater(grid, water, out float[] cleaned, out _, out _).Should().Be(WaterCleanResult.OtherLayout);
        cleaned.Should().BeSameAs(water);
    }

    [TestMethod]
    public void TinyRemaindersDoNotCountAsWater()
    {
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM)));
        float[] water = new float[grid.Size];
        water[WaterIndex(0, 0, 0)] = WET_LEVEL / 2f;

        CleanWater(grid, water, out _, out int wetCells, out int clearedCells).Should().Be(WaterCleanResult.Unchanged);
        wetCells.Should().Be(0);
        clearedCells.Should().Be(0);
    }

    [TestMethod]
    public void NoWaterIsNothingToClean()
    {
        BaseCellGrid grid = Grid(Cells((1, 1, 1, ROOM)));

        CleanWater(grid, null, out float[] cleaned, out _, out _).Should().Be(WaterCleanResult.Unchanged);
        cleaned.Should().BeNull();
    }

    [TestMethod]
    public void CellArraysLongerThanTheShapeAreRead()
    {
        // A base keeps longer arrays than its shape (seen in a save: a 3 x 1 x 4 base with 24 stored cells, the last 12 zeros)
        byte[] cells = Cells((2, 1, 1, ROOM));
        byte[] longer = new byte[cells.Length * 2];
        cells.CopyTo(longer, 0);

        BaseCellGrid.TryCreate(shape, anchor, BaseSerializationHelper.CompressBytes(longer), longer.Length, out BaseCellGrid grid, out string reason).Should().BeTrue(reason);
        grid.Size.Should().Be(cells.Length);
        grid.GetCellType(2, 1, 1).Should().Be(ROOM);
        IsLeftoverCrack(grid, Relative(2, 1, 1)).Should().BeFalse();
    }

    [TestMethod]
    public void CellsThatDoNotFitTheShapeAreNotRead()
    {
        byte[] cells = Cells((1, 1, 1, ROOM));

        BaseCellGrid.TryCreate(shape, anchor, BaseSerializationHelper.CompressBytes(cells), cells.Length - 1, out _, out string sizeReason).Should().BeFalse();
        sizeReason.Should().Contain("do not fit");
        BaseCellGrid.TryCreate(shape, anchor, null, cells.Length, out _, out _).Should().BeFalse();
        BaseCellGrid.TryCreate(new NitroxInt3(0, 2, 3), anchor, BaseSerializationHelper.CompressBytes(cells), 0, out _, out _).Should().BeFalse();
        BaseCellGrid.TryCreate(shape, anchor, [1, 2, 3], cells.Length, out _, out _).Should().BeFalse();
    }
}
