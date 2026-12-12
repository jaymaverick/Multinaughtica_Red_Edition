using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

/// <summary>Shared scanner room cameras, step 2: one pilot per dock camera, poses passed on from the pilot only, and a pilot who disconnects leaves the camera where it was last seen.</summary>
[TestClass]
public class ScannerRoomCameraPilotsTest
{
    private static readonly SessionId first = (ushort)1;
    private static readonly SessionId second = (ushort)2;

    private RecordingPacketSender packetSender = null!;
    private EntityRegistry entityRegistry = null!;
    private ScannerRoomCameraPilots pilots = null!;
    private MapRoomEntity room = null!;
    private ScannerRoomCameraPilots.Camera dock0;
    private ScannerRoomCameraPilots.Camera dock1;

    [TestInitialize]
    public void Init()
    {
        packetSender = new RecordingPacketSender();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        pilots = new ScannerRoomCameraPilots(packetSender, entityRegistry, NullLogger<ScannerRoomCameraPilots>.Instance);
        room = new MapRoomEntity(new NitroxId(), new NitroxId(), new NitroxInt3(0, 0, 1));
        room.Metadata = new MapRoomMetadata(new NitroxTechType("Quartz"));
        entityRegistry.AddOrUpdate(room);
        dock0 = new ScannerRoomCameraPilots.Camera(room.Id, 0);
        dock1 = new ScannerRoomCameraPilots.Camera(room.Id, 1);
    }

    [TestMethod]
    public void TheFirstPlayerToTakeACameraFliesItAndTheSecondIsRefused()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _).Should().BeTrue();

        pilots.TryTake(dock0, second, "aquastasia", out ScannerRoomCameraPilots.Pilot holder, out _).Should().BeFalse();

        holder.Session.Should().Be(first);
        holder.Name.Should().Be("frankiess");
        pilots.TryTake(dock1, second, "aquastasia", out _, out _).Should().BeTrue("the other camera is free");
    }

    [TestMethod]
    public void TakingTheSameCameraAgainIsFine()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _).Should().BeTrue();
        pilots.TryTake(dock0, first, "frankiess", out _, out IReadOnlyList<ScannerRoomCameraPilots.Pilot> leftBehind).Should().BeTrue();
        leftBehind.Should().BeEmpty();
    }

    [TestMethod]
    public void APlayerFliesOneCameraAtATime()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _);

        pilots.TryTake(dock1, first, "frankiess", out _, out IReadOnlyList<ScannerRoomCameraPilots.Pilot> leftBehind).Should().BeTrue();

        leftBehind.Should().ContainSingle().Which.Camera.Should().Be(dock0);
        pilots.TryGetPilot(dock0, out _).Should().BeFalse();
    }

    [TestMethod]
    public void OnlyThePilotCanLetGoAndAfterwardsAnybodyCanFly()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _);

        pilots.Release(dock0, second, out _).Should().BeFalse();
        pilots.Release(dock0, first, out _).Should().BeTrue();

        pilots.TryTake(dock0, second, "aquastasia", out _, out _).Should().BeTrue();
    }

    [TestMethod]
    public void OnlyThePilotsPosesArePassedOn()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _);

        pilots.AcceptPose(dock0, first, new NitroxVector3(1, 2, 3), NitroxQuaternion.Identity).Should().BeTrue();
        pilots.AcceptPose(dock0, second, new NitroxVector3(1, 2, 3), NitroxQuaternion.Identity).Should().BeFalse();
        pilots.AcceptPose(dock1, first, new NitroxVector3(1, 2, 3), NitroxQuaternion.Identity).Should().BeFalse("nobody flies that one");
    }

    [TestMethod]
    public async Task APilotWhoDisconnectsLeavesTheCameraWhereItWasLastSeen()
    {
        pilots.TryTake(dock1, first, "frankiess", out _, out _);
        pilots.AcceptPose(dock1, first, new NitroxVector3(-733f, -106f, -31f), NitroxQuaternion.Identity, true);

        IReadOnlyList<(ScannerRoomCameraPilots.Pilot Pilot, (NitroxVector3 Position, NitroxQuaternion Rotation, bool LightsOn)? Pose)> released = pilots.ReleaseSession(first);

        released.Should().ContainSingle();
        released[0].Pose!.Value.Position.Should().Be(new NitroxVector3(-733f, -106f, -31f));
        released[0].Pose!.Value.LightsOn.Should().BeTrue("the lights stay as the pilot had them");
        pilots.Snapshot().Should().BeEmpty();
        await Task.CompletedTask;
    }

    [TestMethod]
    public void ADisconnectWithoutAPoseKeepsNoPlace()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _);

        pilots.ReleaseSession(first).Should().ContainSingle().Which.Pose.Should().BeNull();
        pilots.ReleaseSession(second).Should().BeEmpty();
    }

    [TestMethod]
    public void AJoinerIsToldWhoFliesWhat()
    {
        pilots.TryTake(dock0, first, "frankiess", out _, out _);
        pilots.TryTake(dock1, second, "aquastasia", out _, out _);

        pilots.Snapshot().Select(pilot => pilot.Name).Should().BeEquivalentTo(["frankiess", "aquastasia"]);
        MapRoomCameraPilot flown = ScannerRoomCameraPilots.Flown(pilots.Snapshot().Single(pilot => pilot.Session == second));
        flown.Message.Should().Be(MapRoomCameraPilotMessage.Flown);
        flown.Dock.Should().Be(1);
        flown.RoomId.Should().Be(room.Id);
    }

    private sealed class RecordingPacketSender : IPacketSender
    {
        public List<Packet> Sent { get; } = [];

        public ValueTask SendPacketAsync<T>(T packet, SessionId sessionId) where T : Packet
        {
            Sent.Add(packet);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendPacketToAllAsync<T>(T packet) where T : Packet
        {
            Sent.Add(packet);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendPacketToOthersAsync<T>(T packet, SessionId excludedSessionId) where T : Packet
        {
            Sent.Add(packet);
            return ValueTask.CompletedTask;
        }
    }
}
