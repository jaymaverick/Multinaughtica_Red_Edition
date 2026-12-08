using System.Collections.Generic;
using Nitrox.Model.Configuration;
using Nitrox.Model.Core;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Model.Subnautica;

/// <summary>
/// The large storage (docs/coop/LARGE_STORAGE.md): 7 by 30 unless <c>storage.cfg</c> says otherwise, bad values are clamped or ignored and reported, and a grid higher than eight rows scrolls a whole row at a time.
/// </summary>
[TestClass]
public class StorageSizeRulesTest
{
    [TestMethod]
    public void TheDefaultIsSevenByThirty()
    {
        StorageSizeRules.Parse(null).Should().Be((7, 30));
        StorageSizeRules.Parse("").Should().Be((7, 30));
        StorageSizeRules.Parse(StorageSizeRules.DEFAULT_FILE_TEXT).Should().Be((7, 30));
    }

    [TestMethod]
    public void TheFileOverridesTheSize()
    {
        StorageSizeRules.Parse("# comment\n width = 6 \r\nHEIGHT=12\n").Should().Be((6, 12));
    }

    [TestMethod]
    public void OutOfRangeValuesAreClampedAndBadOnesIgnored()
    {
        List<string> messages = [];
        StorageSizeRules.Parse("Width=20\nHeight=0\n", messages).Should().Be((StorageSizeRules.MAX_WIDTH, StorageSizeRules.MIN_HEIGHT));
        messages.Should().HaveCount(2);

        messages.Clear();
        StorageSizeRules.Parse("Width=wide\nnonsense\nColour=blue\n", messages).Should().Be((7, 30));
        messages.Should().HaveCount(3);
    }

    [TestMethod]
    public void AGridOfEightRowsOrLessDoesNotScroll()
    {
        StorageSizeRules.VisibleRows(8).Should().Be(8);
        StorageSizeRules.VisibleRows(4).Should().Be(4);
        StorageSizeRules.MaxTopRow(8).Should().Be(0);
        StorageSizeRules.ScrollByWheel(0, -1f, 8).Should().Be(0);
        StorageSizeRules.ScrollbarSize(8).Should().Be(1f);
    }

    [TestMethod]
    public void ThirtyRowsScrollOneRowPerNotchBetweenTheTopAndRowTwentyTwo()
    {
        StorageSizeRules.VisibleRows(30).Should().Be(8);
        StorageSizeRules.MaxTopRow(30).Should().Be(22);
        StorageSizeRules.ScrollByWheel(0, -1f, 30).Should().Be(1);
        StorageSizeRules.ScrollByWheel(0, 1f, 30).Should().Be(0);
        StorageSizeRules.ScrollByWheel(22, -1f, 30).Should().Be(22);
        StorageSizeRules.ScrollByWheel(5, 0f, 30).Should().Be(5);
    }

    [TestMethod]
    public void TheScrollbarAndTheRowsMatch()
    {
        StorageSizeRules.ScrollbarValue(0, 30).Should().Be(0f);
        StorageSizeRules.ScrollbarValue(22, 30).Should().Be(1f);
        StorageSizeRules.ScrollbarValue(11, 30).Should().Be(0.5f);
        StorageSizeRules.TopRowFromScrollbar(0.5f, 30).Should().Be(11);
        StorageSizeRules.TopRowFromScrollbar(2f, 30).Should().Be(22);
        StorageSizeRules.TopRowFromScrollbar(float.NaN, 30).Should().Be(0);
        for (int row = 0; row <= 22; row++)
        {
            StorageSizeRules.TopRowFromScrollbar(StorageSizeRules.ScrollbarValue(row, 30), 30).Should().Be(row);
        }
        StorageSizeRules.ScrollbarSize(30).Should().BeApproximately(8f / 30f, 0.0001f);
    }

    [TestMethod]
    public void TheServerSizeIsKeptInsideTheLimits()
    {
        StorageSizeRules.Clamp(7, 30).Should().Be((7, 30));
        StorageSizeRules.Clamp(1, 1).Should().Be((1, 1));
        StorageSizeRules.Clamp(8, 100).Should().Be((8, 100));

        List<string> messages = [];
        StorageSizeRules.Clamp(12, 0, messages).Should().Be((8, 1));
        messages.Should().HaveCount(2);
        messages[0].Should().Contain("StorageWidth=12");
        messages[1].Should().Contain("StorageHeight=0");
    }

    [TestMethod]
    public void TheServerSendsItsSizeWithTheReservation()
    {
        Packet.InitSerializer();
        MultiplayerSessionReservation sent = new((SessionId)(ushort)3, storageWidth: 5, storageHeight: 40);

        MultiplayerSessionReservation received = (MultiplayerSessionReservation)Packet.Deserialize(sent.Serialize());

        received.StorageWidth.Should().Be(5);
        received.StorageHeight.Should().Be(40);
        received.ReservationState.Should().Be(MultiplayerSessionReservationState.RESERVED);
        new MultiplayerSessionReservation((SessionId)(ushort)4).StorageWidth.Should().Be(StorageSizeRules.DEFAULT_WIDTH, "a rejection carries the defaults");
        new MultiplayerSessionReservation((SessionId)(ushort)4).StorageHeight.Should().Be(StorageSizeRules.DEFAULT_HEIGHT);
    }

    [TestMethod]
    public void TheServerOptionsDefaultToSevenByThirty()
    {
        SubnauticaServerOptions options = new();
        options.StorageWidth.Should().Be(StorageSizeRules.DEFAULT_WIDTH);
        options.StorageHeight.Should().Be(StorageSizeRules.DEFAULT_HEIGHT);
    }
}
