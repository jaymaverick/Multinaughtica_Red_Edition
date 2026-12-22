using System.IO;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Serialization;
using NitroxClient.GameLogic.Helper;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

[TestClass]
public class BaseBulkheadsTest
{
    private const byte SOLID = 1;
    private const int EAST = 2;

    // The arrays of a base can be longer than its shape
    private const int STORED_CELLS = 30;
    private static readonly NitroxInt3 shape = new(4, 2, 3);
    private static readonly NitroxInt3 anchor = new(1, 1, 1);

    private static int FaceIndex(int x, int y, int z, int direction) => ((z * shape.Y + y) * shape.X + x) * 6 + direction;

    private static BulkheadDoorMetadata Door(int x, int y, int z, int direction, bool opened) =>
        new(opened, new NitroxBaseFace(new NitroxInt3(x - anchor.X, y - anchor.Y, z - anchor.Z), direction));

    private static byte[] Faces()
    {
        byte[] faces = new byte[STORED_CELLS * 6];
        faces[FaceIndex(0, 0, 0, EAST)] = BaseBulkheads.CLOSED;
        faces[FaceIndex(2, 1, 2, EAST)] = BaseBulkheads.CLOSED;
        faces[FaceIndex(3, 1, 2, EAST)] = SOLID;
        return faces;
    }

    private static BaseData Base(byte[] faces) => new() { BaseShape = shape, Anchor = anchor, PreCompressionSize = STORED_CELLS, Faces = BaseSerializationHelper.CompressBytes(faces) };

    private static byte[] ReadLikeTheClient(BaseData baseData) => BaseSerializationHelper.DecompressBytes(baseData.Faces, STORED_CELLS * 6);

    [TestMethod]
    public void OnlyTheDoorThatWasOpenedChanges()
    {
        BaseData baseData = Base(Faces());
        byte[] expected = Faces();
        expected[FaceIndex(2, 1, 2, EAST)] = BaseBulkheads.OPENED;

        BaseBulkheads.TrySetOpened(baseData, Door(2, 1, 2, EAST, true), out string reason).Should().BeTrue(reason);

        ReadLikeTheClient(baseData).Should().Equal(expected);
    }

    [TestMethod]
    public void ADoorThatIsOpenedAndClosedAgainLeavesTheBaseAsItWas()
    {
        BaseData baseData = Base(Faces());

        BaseBulkheads.TrySetOpened(baseData, Door(0, 0, 0, EAST, true), out _).Should().BeTrue();
        BaseBulkheads.TrySetOpened(baseData, Door(0, 0, 0, EAST, false), out _).Should().BeTrue();

        ReadLikeTheClient(baseData).Should().Equal(Faces());
    }

    [TestMethod]
    [DataRow(3, 1, 2, EAST, DisplayName = "a wall")]
    [DataRow(1, 0, 0, EAST, DisplayName = "nothing")]
    [DataRow(4, 0, 0, EAST, DisplayName = "outside the shape")]
    [DataRow(-1, 0, 0, EAST, DisplayName = "before the shape")]
    [DataRow(0, 0, 0, 6, DisplayName = "no direction")]
    public void AFaceWithoutABulkheadIsNotTouched(int x, int y, int z, int direction)
    {
        BaseData baseData = Base(Faces());

        BaseBulkheads.TrySetOpened(baseData, Door(x, y, z, direction, true), out string reason).Should().BeFalse();

        reason.Should().NotBeNullOrEmpty();
        ReadLikeTheClient(baseData).Should().Equal(Faces());
    }

    [TestMethod]
    public void ADoorWithoutAFaceOrABaseWithoutFacesIsRefused()
    {
        BaseBulkheads.TrySetOpened(Base(Faces()), new BulkheadDoorMetadata(true), out _).Should().BeFalse();
        BaseBulkheads.TrySetOpened(null, Door(0, 0, 0, EAST, true), out _).Should().BeFalse();
        BaseBulkheads.TrySetOpened(new BaseData(), Door(0, 0, 0, EAST, true), out _).Should().BeFalse();
    }

    [TestMethod]
    public void LongRunsOfZerosAreWrittenTheWayTheClientReadsThem()
    {
        byte[] values = new byte[ushort.MaxValue + 100];
        values[^3] = BaseBulkheads.OPENED;

        BaseSerializationHelper.DecompressBytes(BaseCellGrid.Compress(values), values.Length).Should().Equal(values);
    }

    [TestMethod]
    public void TheDoorTravelsInAPacket()
    {
        Packet.InitSerializer();
        foreach (BulkheadDoorMetadata door in new[] { Door(2, 1, 2, EAST, true), new BulkheadDoorMetadata(true) })
        {
            EntityMetadataUpdate received = (EntityMetadataUpdate)Packet.Deserialize(new EntityMetadataUpdate(new NitroxId(), door).Serialize());

            BulkheadDoorMetadata receivedDoor = received.NewValue.Should().BeOfType<BulkheadDoorMetadata>().Subject;
            receivedDoor.Opened.Should().BeTrue();
            receivedDoor.Face.Should().Be(door.Face);
        }
    }

    [TestMethod]
    public void ASaveFromBeforeTheDoorsWereToldApartStillLoads()
    {
        ServerJsonSerializer serializer = new(NullLogger<ServerJsonSerializer>.Instance);
        using MemoryStream stream = new();
        serializer.Serialize(stream, new Holder { Metadata = new BulkheadDoorMetadata(true) });
        string json = System.Text.Encoding.UTF8.GetString(stream.ToArray());
        string oldJson = System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"Face\":\\s*null", "");
        oldJson.Should().NotContain("Face");

        Holder loaded = serializer.Deserialize<Holder>(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(oldJson)));

        BulkheadDoorMetadata door = loaded.Metadata.Should().BeOfType<BulkheadDoorMetadata>().Subject;
        door.Opened.Should().BeTrue();
        door.Face.Should().BeNull();
    }

    public class Holder
    {
        public EntityMetadata Metadata { get; set; }
    }
}
