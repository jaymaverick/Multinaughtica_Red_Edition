using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     The shared discs of the Pathfinder Tool on the server (docs/coop/PATHFINDER.md): a disc is kept only for a known Pathfinder Tool, inside the world and up to the limit of the tool; the server keeps the
///     books, passes every change on to the others with the sender's name, tells a player who joins, saves and loads the discs, and drops the discs of a destroyed tool.
/// </summary>
[TestClass]
public class PathfinderDiscChangedProcessorTest
{
    private RecordingPacketSender packetSender = null!;
    private EntityRegistry entityRegistry = null!;
    private PathfinderDiscRegistry registry = null!;
    private PathfinderDiscChangedProcessor processor = null!;
    private Player thrower = null!;
    private Player buddy = null!;
    private InventoryItemEntity reel = null!;
    private InventoryItemEntity knife = null!;

    [TestInitialize]
    public void Init()
    {
        packetSender = new RecordingPacketSender();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        registry = new PathfinderDiscRegistry(packetSender);
        processor = new PathfinderDiscChangedProcessor(registry, entityRegistry, NullLogger<PathfinderDiscChangedProcessor>.Instance);
        thrower = CreatePlayer(1);
        buddy = CreatePlayer(2);
        reel = AddItem("DiveReel");
        knife = AddItem("Knife");
    }

    private InventoryItemEntity AddItem(string tech)
    {
        InventoryItemEntity entity = new(new NitroxId(), tech.ToLowerInvariant(), new NitroxTechType(tech), null, new NitroxId(), []);
        entityRegistry.AddOrUpdate(entity);
        return entity;
    }

    private Task Throw(Player from, InventoryItemEntity on, NitroxId? discId = null, float x = -40f, float y = -12f, float z = 210f, float pushZ = 1f)
    {
        return processor.Process(new AuthProcessorContext(from, packetSender),
                                 new PathfinderDiscChanged(PathfinderDiscChange.Placed, on.Id, discId ?? new NitroxId(), new NitroxVector3(x, y, z), NitroxQuaternion.Identity, new NitroxVector3(0, 0, pushZ), false, "someone else"));
    }

    private Task Send(Player from, PathfinderDiscChange change, InventoryItemEntity on, NitroxId? discId = null, float x = 0f, float y = -20f, float z = 0f)
    {
        return processor.Process(new AuthProcessorContext(from, packetSender),
                                 new PathfinderDiscChanged(change, on.Id, discId ?? new NitroxId(), new NitroxVector3(x, y, z), NitroxQuaternion.Identity, NitroxVector3.Zero, false, string.Empty));
    }

    // ---- throwing

    [TestMethod]
    public async Task AThrownDiscIsKeptAndTheOthersAreToldWithTheSendersNameAndThePush()
    {
        NitroxId id = new();

        await Throw(thrower, reel, id);

        registry.Count(reel.Id).Should().Be(1);
        packetSender.SentToOthers.Should().ContainSingle();
        packetSender.SentToOthers[0].Excluded.Should().Be(thrower.SessionId, "the thrower has the disc already");
        PathfinderDiscChanged relayed = (PathfinderDiscChanged)packetSender.SentToOthers[0].Packet;
        relayed.Change.Should().Be(PathfinderDiscChange.Placed);
        relayed.DiscId.Should().Be(id);
        relayed.ReelId.Should().Be(reel.Id);
        relayed.ThrowDirection.Should().Be(new NitroxVector3(0, 0, 1), "the others replay the push");
        relayed.First.Should().BeTrue("the first disc of a tool has the start marker");
        relayed.PlayerName.Should().Be(thrower.Name, "the server stamps the sender");
    }

    [TestMethod]
    public async Task OnlyTheFirstDiscOfAToolIsFirst()
    {
        await Throw(thrower, reel);
        await Throw(thrower, reel);

        ((PathfinderDiscChanged)packetSender.SentToOthers[1].Packet).First.Should().BeFalse();
    }

    [TestMethod]
    public async Task TheSameDiscAgainChangesNothingAndIsNotPassedOnTwice()
    {
        NitroxId id = new();
        await Throw(thrower, reel, id);
        packetSender.SentToOthers.Clear();

        await Throw(thrower, reel, id);

        registry.Count(reel.Id).Should().Be(1);
        packetSender.SentToOthers.Should().BeEmpty();
    }

    [TestMethod]
    public async Task ADiscForSomethingThatIsNotAPathfinderToolIsIgnored()
    {
        await Throw(thrower, knife);
        await processor.Process(new AuthProcessorContext(thrower, packetSender),
                                new PathfinderDiscChanged(PathfinderDiscChange.Placed, new NitroxId(), new NitroxId(), new NitroxVector3(0, -5, 0), NitroxQuaternion.Identity, NitroxVector3.Zero, false, string.Empty));

        registry.TotalCount.Should().Be(0);
        packetSender.SentToOthers.Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(float.NaN, -10f, 0f, 1f)]
    [DataRow(9000f, -10f, 0f, 1f)]
    [DataRow(0f, -10f, 0f, 5f)]
    public async Task ADiscOutsideTheWorldOrWithAStrangePushIsRefused(float x, float y, float z, float pushZ)
    {
        await Throw(thrower, reel, null, x, y, z, pushZ);

        registry.Count(reel.Id).Should().Be(0);
        packetSender.SentToOthers.Should().BeEmpty();
    }

    [TestMethod]
    public async Task AToolKeepsAtMostTheLimit()
    {
        for (int i = 0; i < PathfinderDiscRules.MAX_DISCS_PER_REEL; i++)
        {
            await Throw(thrower, reel);
        }
        packetSender.SentToOthers.Clear();

        await Throw(buddy, reel);

        registry.Count(reel.Id).Should().Be(PathfinderDiscRules.MAX_DISCS_PER_REEL);
        packetSender.SentToOthers.Should().BeEmpty();
    }

    // ---- resting place and reset

    [TestMethod]
    public async Task WhereADiscComesToRestIsKeptAndPassedOn()
    {
        NitroxId id = new();
        await Throw(thrower, reel, id);
        packetSender.SentToOthers.Clear();

        await Send(thrower, PathfinderDiscChange.Settled, reel, id, 5f, -30f, 7f);

        registry.DiscsOf(reel.Id).Single().Position.Should().Be(new NitroxVector3(5f, -30f, 7f));
        PathfinderDiscChanged relayed = (PathfinderDiscChanged)packetSender.SentToOthers.Single().Packet;
        relayed.Change.Should().Be(PathfinderDiscChange.Settled);
        relayed.Position.Should().Be(new NitroxVector3(5f, -30f, 7f));
    }

    [TestMethod]
    public async Task ARestingPlaceForADiscThatWasTakenBackIsIgnored()
    {
        NitroxId id = new();
        await Throw(thrower, reel, id);
        await Send(thrower, PathfinderDiscChange.Cleared, reel);
        packetSender.SentToOthers.Clear();

        await Send(thrower, PathfinderDiscChange.Settled, reel, id);

        registry.TotalCount.Should().Be(0);
        packetSender.SentToOthers.Should().BeEmpty();
    }

    [TestMethod]
    public async Task TakingTheDiscsBackClearsTheToolAndTellsTheOthers()
    {
        await Throw(thrower, reel);
        await Throw(thrower, reel);
        packetSender.SentToOthers.Clear();

        await Send(buddy, PathfinderDiscChange.Cleared, reel);

        registry.Count(reel.Id).Should().Be(0);
        PathfinderDiscChanged relayed = (PathfinderDiscChanged)packetSender.SentToOthers.Single().Packet;
        relayed.Change.Should().Be(PathfinderDiscChange.Cleared);
        relayed.PlayerName.Should().Be(buddy.Name, "whoever holds the tool can take its discs back");
        packetSender.SentToOthers[0].Excluded.Should().Be(buddy.SessionId);
    }

    [TestMethod]
    public async Task TakingBackAToolWithoutDiscsTellsNobody()
    {
        await Send(thrower, PathfinderDiscChange.Cleared, reel);

        packetSender.SentToOthers.Should().BeEmpty();
    }

    // ---- joining, saving, destroying

    [TestMethod]
    public async Task APlayerWhoJoinsIsSentTheDiscsInOrderWithoutAPush()
    {
        NitroxId first = new();
        NitroxId second = new();
        await Throw(thrower, reel, first);
        await Throw(thrower, reel, second);
        await Send(thrower, PathfinderDiscChange.Settled, reel, second, 1f, -2f, 3f);

        await registry.SendSnapshotAsync(buddy.SessionId);

        List<PathfinderDiscChanged> sent = packetSender.Sent.Where(entry => entry.SessionId == buddy.SessionId).Select(entry => (PathfinderDiscChanged)entry.Packet).ToList();
        sent.Select(packet => packet.DiscId).Should().Equal(first, second);
        sent.Should().OnlyContain(packet => packet.Change == PathfinderDiscChange.Placed && packet.ThrowDirection == NitroxVector3.Zero);
        sent[0].First.Should().BeTrue();
        sent[1].First.Should().BeFalse();
        sent[1].Position.Should().Be(new NitroxVector3(1f, -2f, 3f), "the joining player sees the disc where it rests");
    }

    [TestMethod]
    public async Task TheDiscsAreSavedAndLoadedInOrderAndThoseOfAToolThatIsGoneAreDropped()
    {
        NitroxId first = new();
        NitroxId second = new();
        await Throw(thrower, reel, first);
        await Throw(thrower, reel, second);
        List<PathfinderDiscData> saved = registry.ToSaveData();
        saved.Add(new PathfinderDiscData { ReelId = new NitroxId(), DiscId = new NitroxId(), Position = new NitroxVector3(0, -5, 0), PlacedBy = "gone" });

        PathfinderDiscRegistry loaded = new(packetSender);
        int count = loaded.Load(saved, id => id.Equals(reel.Id));

        count.Should().Be(2);
        loaded.DiscsOf(reel.Id).Select(disc => disc.Id).Should().Equal(first, second);
        loaded.DiscsOf(reel.Id)[0].PlacedBy.Should().Be(thrower.Name);
    }

    [TestMethod]
    public void AWorldWithoutDiscsLoadsNone()
    {
        registry.Load(null, _ => true).Should().Be(0);
        registry.TotalCount.Should().Be(0);
    }

    [TestMethod]
    public async Task TheDiscsOfADestroyedToolAreGoneForEverybody()
    {
        await Throw(thrower, reel);

        await registry.EntityDestroyedAsync(reel.Id);
        await registry.EntityDestroyedAsync(knife.Id);

        registry.TotalCount.Should().Be(0);
        PathfinderDiscChanged told = (PathfinderDiscChanged)packetSender.SentToAll.Single();
        told.Change.Should().Be(PathfinderDiscChange.Cleared);
        told.ReelId.Should().Be(reel.Id);
    }

    private static Player CreatePlayer(ushort sessionId)
    {
        return new Player(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
                          new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
                          new Dictionary<string, PingInstancePreference>(), [], false, true);
    }

    private sealed class RecordingPacketSender : IPacketSender
    {
        public List<(Packet Packet, SessionId SessionId)> Sent { get; } = [];
        public List<(Packet Packet, SessionId Excluded)> SentToOthers { get; } = [];
        public List<Packet> SentToAll { get; } = [];

        public ValueTask SendPacketAsync<T>(T packet, SessionId sessionId) where T : Packet
        {
            Sent.Add((packet, sessionId));
            return ValueTask.CompletedTask;
        }

        public ValueTask SendPacketToAllAsync<T>(T packet) where T : Packet
        {
            SentToAll.Add(packet);
            return ValueTask.CompletedTask;
        }

        public ValueTask SendPacketToOthersAsync<T>(T packet, SessionId excludedSessionId) where T : Packet
        {
            SentToOthers.Add((packet, excludedSessionId));
            return ValueTask.CompletedTask;
        }
    }
}
