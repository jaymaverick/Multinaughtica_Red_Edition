using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Serialization;

namespace Nitrox.Model.Subnautica;

[TestClass]
public class ScannerRoomAndExtinguisherMetadataTest
{
    [TestMethod]
    public void WhatAScannerRoomScansForTravelsInAPacket()
    {
        Packet.InitSerializer();
        EntityMetadataUpdate packet = new(new NitroxId(), new MapRoomMetadata(new NitroxTechType("Quartz")));

        EntityMetadataUpdate received = (EntityMetadataUpdate)Packet.Deserialize(packet.Serialize());

        received.NewValue.Should().BeOfType<MapRoomMetadata>().Which.TypeToScan.Should().Be(new NitroxTechType("Quartz"));
    }

    [TestMethod]
    public void TheFuelOfAnExtinguisherTravelsInAPacket()
    {
        Packet.InitSerializer();
        EntityMetadataUpdate packet = new(new NitroxId(), new FireExtinguisherMetadata(37.5f));

        EntityMetadataUpdate received = (EntityMetadataUpdate)Packet.Deserialize(packet.Serialize());

        received.NewValue.Should().BeOfType<FireExtinguisherMetadata>().Which.Fuel.Should().Be(37.5f);
    }

    [TestMethod]
    public void BothAreKeptInTheSave()
    {
        ServerJsonSerializer serializer = new(NullLogger<ServerJsonSerializer>.Instance);

        EntityMetadataHolder scanner = RoundTrip(serializer, new MapRoomMetadata(new NitroxTechType("Magnetite")));
        EntityMetadataHolder extinguisher = RoundTrip(serializer, new FireExtinguisherMetadata(12.25f));

        scanner.Metadata.Should().BeOfType<MapRoomMetadata>().Which.TypeToScan.Should().Be(new NitroxTechType("Magnetite"));
        extinguisher.Metadata.Should().BeOfType<FireExtinguisherMetadata>().Which.Fuel.Should().Be(12.25f);
    }

    private static MapRoomMetadata WithTwoCameras() => new(new NitroxTechType("Quartz"),
                                                           [
                                                               new MapRoomMetadata.CameraState(0, true, NitroxVector3.Zero, NitroxQuaternion.Identity),
                                                               new MapRoomMetadata.CameraState(1, false, new NitroxVector3(-733f, -106f, -31f), new NitroxQuaternion(0f, 0.5f, 0f, 0.5f), true)
                                                           ]);

    [TestMethod]
    public void WhereTheDockCamerasAreTravelsWithTheRoom()
    {
        Packet.InitSerializer();
        EntityMetadataUpdate packet = new(new NitroxId(), WithTwoCameras());

        EntityMetadataUpdate received = (EntityMetadataUpdate)Packet.Deserialize(packet.Serialize());

        received.NewValue.Should().BeOfType<MapRoomMetadata>().Which.Cameras.Should().BeEquivalentTo(WithTwoCameras().Cameras);
    }

    [TestMethod]
    public void ACameraMovedTravelsInAPacket()
    {
        Packet.InitSerializer();
        NitroxId roomId = new();
        MapRoomMetadata.CameraState state = new(1, false, new NitroxVector3(-733f, -106f, -31f), new NitroxQuaternion(0f, 0.5f, 0f, 0.5f), true);

        MapRoomCameraMoved received = (MapRoomCameraMoved)Packet.Deserialize(new MapRoomCameraMoved(roomId, state).Serialize());

        received.RoomId.Should().Be(roomId);
        received.State.Should().BeEquivalentTo(state);
    }

    [TestMethod]
    public void WhereTheDockCamerasAreIsKeptInTheSave()
    {
        ServerJsonSerializer serializer = new(NullLogger<ServerJsonSerializer>.Instance);

        EntityMetadataHolder scanner = RoundTrip(serializer, WithTwoCameras());

        MapRoomMetadata loaded = scanner.Metadata.Should().BeOfType<MapRoomMetadata>().Which;
        loaded.TypeToScan.Should().Be(new NitroxTechType("Quartz"));
        loaded.Cameras.Should().BeEquivalentTo(WithTwoCameras().Cameras);
    }

    [TestMethod]
    public void TheSameDockKeepsOnlyItsLastState()
    {
        MapRoomMetadata.CameraState back = new(1, true, NitroxVector3.Zero, NitroxQuaternion.Identity);

        MapRoomMetadata updated = MapRoomMetadata.WithCamera(WithTwoCameras(), back);

        updated.TypeToScan.Should().Be(new NitroxTechType("Quartz"));
        updated.Cameras.Should().HaveCount(2);
        updated.Cameras[1].Should().BeEquivalentTo(back);
        MapRoomMetadata.WithCamera(null, back).Cameras.Should().ContainSingle();
    }

    private static EntityMetadataHolder RoundTrip(ServerJsonSerializer serializer, EntityMetadata metadata)
    {
        using MemoryStream stream = new();
        serializer.Serialize(stream, new EntityMetadataHolder { Metadata = metadata });
        stream.Flush();
        return serializer.Deserialize<EntityMetadataHolder>(new MemoryStream(stream.ToArray()));
    }

    public class EntityMetadataHolder
    {
        public EntityMetadata Metadata { get; set; }
    }
}
