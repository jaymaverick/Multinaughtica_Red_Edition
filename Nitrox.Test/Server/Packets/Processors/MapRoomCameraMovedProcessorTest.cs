using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Bases;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     Shared scanner room cameras, step 1: where a player left a dock camera is stored in the room's metadata (saved, and sent with the room to whoever joins) and passed on to the others;
///     a report of the room's scan target does not undo it.
/// </summary>
[TestClass]
public class MapRoomCameraMovedProcessorTest
{
    private RecordingPacketSender packetSender = null!;
    private EntityRegistry entityRegistry = null!;
    private MapRoomCameraMovedProcessor processor = null!;
    private ScannerRoomCameraPilots pilots = null!;
    private Player pilot = null!;
    private MapRoomEntity room = null!;

    [TestInitialize]
    public void Init()
    {
        packetSender = new RecordingPacketSender();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        pilots = new ScannerRoomCameraPilots(packetSender, entityRegistry, NullLogger<ScannerRoomCameraPilots>.Instance);
        processor = new MapRoomCameraMovedProcessor(entityRegistry, pilots, NullLogger<MapRoomCameraMovedProcessor>.Instance);
        pilot = CreatePlayer(1);
        room = new MapRoomEntity(new NitroxId(), new NitroxId(), new NitroxInt3(0, 0, 1));
        room.Metadata = new MapRoomMetadata(new NitroxTechType("StalkerTooth"));
        entityRegistry.AddOrUpdate(room);
    }

    private static MapRoomMetadata.CameraState Out(int dock, float x = -733f) => new(dock, false, new NitroxVector3(x, -106f, -31f), NitroxQuaternion.Identity);

    private static MapRoomMetadata.CameraState InDock(int dock) => new(dock, true, NitroxVector3.Zero, NitroxQuaternion.Identity);

    private Task Send(NitroxId roomId, MapRoomMetadata.CameraState state) => processor.Process(new AuthProcessorContext(pilot, packetSender), new MapRoomCameraMoved(roomId, state));

    private MapRoomMetadata Stored => (MapRoomMetadata)room.Metadata;

    [TestMethod]
    public async Task ACameraLeftOutIsStoredWithTheRoomAndPassedOnToTheOthers()
    {
        await Send(room.Id, Out(1));

        Stored.Cameras.Should().ContainSingle().Which.Should().BeEquivalentTo(Out(1));
        Stored.TypeToScan.Should().Be(new NitroxTechType("StalkerTooth"), "the scan target stays");
        packetSender.SentToOthers.Should().ContainSingle();
        packetSender.SentToOthers[0].Excluded.Should().Be(pilot.SessionId, "the pilot's own copy is there already");
    }

    [TestMethod]
    public async Task TheLastStateOfADockReplacesItsEarlierOneAndLeavesTheOtherDock()
    {
        await Send(room.Id, Out(0, -700f));
        await Send(room.Id, Out(1));
        await Send(room.Id, InDock(0));

        Stored.Cameras.Should().HaveCount(2);
        Stored.Cameras[0].Should().BeEquivalentTo(InDock(0));
        Stored.Cameras[1].Should().BeEquivalentTo(Out(1));
    }

    [TestMethod]
    public async Task AnUnknownRoomOrDockIsIgnored()
    {
        await Send(new NitroxId(), Out(0));
        await Send(room.Id, Out(MapRoomMetadata.MAX_DOCKS));
        await Send(room.Id, Out(-1));

        Stored.Cameras.Should().BeEmpty();
        packetSender.SentToOthers.Should().BeEmpty();
    }

    [TestMethod]
    public async Task ARoomWithoutMetadataGetsSome()
    {
        room.Metadata = null;

        await Send(room.Id, Out(0));

        Stored.Cameras.Should().ContainSingle();
    }

    [TestMethod]
    public async Task AReportOfTheScanTargetKeepsTheCameras()
    {
        await Send(room.Id, Out(1));

        // what a client's metadata extractor sends: the scan target and no cameras
        MapRoomMetadata kept = MapRoomMetadata.KeepCameras(Stored, new MapRoomMetadata(new NitroxTechType("Quartz")));

        kept.TypeToScan.Should().Be(new NitroxTechType("Quartz"));
        kept.Cameras.Should().ContainSingle().Which.Should().BeEquivalentTo(Out(1));
    }

    [TestMethod]
    public async Task ALetGoFromAPlayerWhoIsNotThePilotIsIgnored()
    {
        Player other = CreatePlayer(2);
        pilots.TryTake(new ScannerRoomCameraPilots.Camera(room.Id, 1), other.SessionId, other.Name, out _, out _).Should().BeTrue();

        await Send(room.Id, Out(1));

        Stored.Cameras.Should().BeEmpty("the other player flies that camera, theirs is the say on where it is");
        packetSender.SentToOthers.Should().BeEmpty();
    }

    private static Player CreatePlayer(ushort sessionId)
    {
        return new Player(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
                          new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
                          new Dictionary<string, PingInstancePreference>(), [], false, true);
    }

    private sealed class RecordingPacketSender : IPacketSender
    {
        public List<(Packet Packet, SessionId Excluded)> SentToOthers { get; } = [];

        public ValueTask SendPacketAsync<T>(T packet, SessionId sessionId) where T : Packet => ValueTask.CompletedTask;

        public ValueTask SendPacketToAllAsync<T>(T packet) where T : Packet => ValueTask.CompletedTask;

        public ValueTask SendPacketToOthersAsync<T>(T packet, SessionId excludedSessionId) where T : Packet
        {
            SentToOthers.Add((packet, excludedSessionId));
            return ValueTask.CompletedTask;
        }
    }
}
