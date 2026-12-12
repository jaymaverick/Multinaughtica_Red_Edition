using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Test.Client.Communication;

namespace NitroxClient.Communication;

[TestClass]
public class JoinPacketGateTest
{
    private static SubRootChanged SubRootPacket() => new((ushort)1, Optional.Of(new NitroxId()));

    private static FMODStudioEmitterPacket SoundPacket() => new(new NitroxId(), "event:/sub/base/door_open", true, true);

    [TestMethod]
    public void WorldPacketBeforeTheSnapshotIsDropped()
    {
        JoinPacketGate gate = new();

        gate.Admit(SubRootPacket(), false).Should().Be(JoinPacketGate.Decision.Dropped);

        gate.OnSnapshotReceived();
        gate.TakeDeferred().Should().BeEmpty();
    }

    [TestMethod]
    public void WorldPacketDuringTheSyncIsKeptInOrder()
    {
        JoinPacketGate gate = new();
        gate.OnSnapshotReceived();
        SubRootChanged first = SubRootPacket();
        SubRootChanged second = SubRootPacket();

        gate.Admit(first, false).Should().Be(JoinPacketGate.Decision.Deferred);
        gate.Admit(second, false).Should().Be(JoinPacketGate.Decision.Deferred);

        gate.ReplayPending.Should().BeTrue();
        gate.TakeDeferred().Should().Equal(first, second);
        gate.ReplayPending.Should().BeFalse();
        gate.TakeDeferred().Should().BeEmpty();
    }

    [TestMethod]
    public void EffectPacketIsDroppedDuringTheWholeJoin()
    {
        JoinPacketGate gate = new();

        gate.Admit(SoundPacket(), false).Should().Be(JoinPacketGate.Decision.Dropped);
        gate.OnSnapshotReceived();
        gate.Admit(SoundPacket(), false).Should().Be(JoinPacketGate.Decision.Dropped);
        gate.TakeDeferred().Should().BeEmpty();
    }

    [TestMethod]
    public void OtherPacketsGoThroughAtOnce()
    {
        JoinPacketGate gate = new();
        Packet packet = new TestNonActionPacket((ushort)1);

        gate.Admit(packet, false).Should().Be(JoinPacketGate.Decision.Process);
        gate.OnSnapshotReceived();
        gate.Admit(packet, false).Should().Be(JoinPacketGate.Decision.Process);
        gate.DeferredCount.Should().Be(0);
    }

    [TestMethod]
    public void EveryPacketIsProcessedOnceTheJoinIsCompleted()
    {
        JoinPacketGate gate = new();
        gate.OnSnapshotReceived();
        gate.TakeDeferred();

        gate.Admit(SubRootPacket(), true).Should().Be(JoinPacketGate.Decision.Process);
        gate.Admit(SoundPacket(), true).Should().Be(JoinPacketGate.Decision.Process);
    }

    [TestMethod]
    public void QueueKeepsTheNewestPacketsPastTheLimit()
    {
        JoinPacketGate gate = new();
        gate.OnSnapshotReceived();
        SubRootChanged oldest = SubRootPacket();
        gate.Admit(oldest, false);
        for (int i = 0; i < JoinPacketGate.MAX_DEFERRED; i++)
        {
            gate.Admit(SubRootPacket(), false);
        }

        List<Packet> packets = gate.TakeDeferred();
        packets.Should().HaveCount(JoinPacketGate.MAX_DEFERRED);
        packets.Should().NotContain(oldest);
    }

    [TestMethod]
    public void ResetForgetsAnEarlierJoin()
    {
        JoinPacketGate gate = new();
        gate.OnSnapshotReceived();
        gate.Admit(SubRootPacket(), false);

        gate.Reset();

        gate.SnapshotReceived.Should().BeFalse();
        gate.ReplayPending.Should().BeFalse();
        gate.DeferredCount.Should().Be(0);
        gate.Admit(SubRootPacket(), false).Should().Be(JoinPacketGate.Decision.Dropped);
    }
}
