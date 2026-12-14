using System.Collections.Generic;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.GameLogic;

/// <summary>
///     Who may lie down in a bed that others lie in (<see cref="BedSpotRules" />): one player in a narrow bed, one on each side of a double bed.
/// </summary>
[TestClass]
public class BedSpotRulesTest
{
    [TestMethod]
    public void AnEmptyBedIsFree()
    {
        BedSpotRules.Check(true, new List<BedSide>(), BedSide.LEFT).Should().Be(BedSpotRules.Answer.FREE);
        BedSpotRules.Check(false, new List<BedSide>(), BedSide.RIGHT).Should().Be(BedSpotRules.Answer.FREE);
    }

    [TestMethod]
    public void ANarrowBedHoldsOnePlayer()
    {
        BedSpotRules.Check(true, [BedSide.LEFT], BedSide.LEFT).Should().Be(BedSpotRules.Answer.BED_TAKEN);
        BedSpotRules.Check(true, [BedSide.LEFT], BedSide.RIGHT).Should().Be(BedSpotRules.Answer.BED_TAKEN);
    }

    [TestMethod]
    public void ADoubleBedHoldsOnePlayerOnEachSide()
    {
        BedSpotRules.Check(false, [BedSide.LEFT], BedSide.RIGHT).Should().Be(BedSpotRules.Answer.FREE);
        BedSpotRules.Check(false, [BedSide.RIGHT], BedSide.LEFT).Should().Be(BedSpotRules.Answer.FREE);
        BedSpotRules.Check(false, [BedSide.RIGHT], BedSide.RIGHT).Should().Be(BedSpotRules.Answer.SIDE_TAKEN);
        BedSpotRules.Check(false, [BedSide.LEFT, BedSide.RIGHT], BedSide.LEFT).Should().Be(BedSpotRules.Answer.BED_TAKEN);
    }

    [TestMethod]
    public void TheSideIsTheSignOfTheLocalX()
    {
        BedSpotRules.SideOf(-0.4f).Should().Be(BedSide.LEFT);
        BedSpotRules.SideOf(0.4f).Should().Be(BedSide.RIGHT);
    }
}
