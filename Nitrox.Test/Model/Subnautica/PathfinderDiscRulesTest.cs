using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica;

/// <summary>The checks of the shared Pathfinder discs (docs/coop/PATHFINDER.md): which tool is a Pathfinder Tool, and which push of a throw is one the game makes.</summary>
[TestClass]
public class PathfinderDiscRulesTest
{
    [TestMethod]
    public void OnlyTheDiveReelIsAPathfinderTool()
    {
        PathfinderDiscRules.IsPathfinder("DiveReel").Should().BeTrue();
        PathfinderDiscRules.IsPathfinder("divereel").Should().BeFalse();
        PathfinderDiscRules.IsPathfinder("Knife").Should().BeFalse();
        PathfinderDiscRules.IsPathfinder(null).Should().BeFalse();
    }

    [TestMethod]
    [DataRow(0f, 0f, 1f, true)]
    [DataRow(0.6f, 0f, 0.8f, true)]
    [DataRow(0f, 0f, 0f, true)]
    [DataRow(0f, 0f, 2f, false)]
    [DataRow(0f, 0f, 0.5f, false)]
    [DataRow(float.NaN, 0f, 1f, false)]
    [DataRow(float.PositiveInfinity, 0f, 0f, false)]
    public void APushIsAUnitVectorOrNone(float x, float y, float z, bool valid)
    {
        PathfinderDiscRules.IsValidThrow(x, y, z).Should().Be(valid);
    }

    [TestMethod]
    public void APlaceIsInTheWorld()
    {
        PathfinderDiscRules.IsValidPosition(-40f, -12f, 210f).Should().BeTrue();
        PathfinderDiscRules.IsValidPosition(0f, -5000f, 0f).Should().BeFalse();
        PathfinderDiscRules.IsValidPosition(float.NaN, 0f, 0f).Should().BeFalse();
    }
}
