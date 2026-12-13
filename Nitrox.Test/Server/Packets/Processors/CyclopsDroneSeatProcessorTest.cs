using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     The launches of the Scout Drone on the server (feature group 3, station 4): a player aboard asks, the server checks the seat and the cooldown and asks the Cyclops' simulator to pay; only a paid launch flies, and
///     everybody is told with its time. One drone per Cyclops, one per player; it ends when the pilot leaves the console, when its time is up (the pilot's client says so, or the server itself after a grace), when the pilot
///     leaves the Cyclops, dies or disconnects, or when the Cyclops is destroyed, and a drone that flew starts the cooldown of its Cyclops. A joiner is told of the drones that fly and the cooldowns.
/// </summary>
[TestClass]
public class CyclopsDroneSeatProcessorTest
{
    private RecordingPacketSender packetSender = null!;
    private EntityRegistry entityRegistry = null!;
    private SimulationOwnershipData ownership = null!;
    private SubnauticaServerOptions serverOptions = null!;
    private CyclopsDroneArbiter arbiter = null!;
    private CyclopsDroneSeatProcessor processor = null!;
    private Player alice = null!;
    private Player bob = null!;
    private Player simulator = null!;
    private VehicleEntity cyclops = null!;
    private VehicleEntity secondCyclops = null!;
    private VehicleEntity seamoth = null!;
    private long clock;

    [TestInitialize]
    public void Init()
    {
        packetSender = new RecordingPacketSender();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        ownership = new SimulationOwnershipData();
        serverOptions = new SubnauticaServerOptions();
        clock = 1_000_000;
        arbiter = new CyclopsDroneArbiter(packetSender) { Clock = () => clock };
        processor = new CyclopsDroneSeatProcessor(arbiter, ownership, entityRegistry, Options.Create(serverOptions), NullLogger<CyclopsDroneSeatProcessor>.Instance);
        cyclops = AddVehicle("Cyclops");
        secondCyclops = AddVehicle("Cyclops");
        seamoth = AddVehicle("Seamoth");
        alice = CreatePlayer(1, cyclops.Id);
        bob = CreatePlayer(2, cyclops.Id);
        simulator = CreatePlayer(3, cyclops.Id);
        ownership.TryToAcquire(cyclops.Id, simulator, SimulationLockType.EXCLUSIVE);
        ownership.TryToAcquire(secondCyclops.Id, simulator, SimulationLockType.EXCLUSIVE);
    }

    private VehicleEntity AddVehicle(string tech)
    {
        VehicleEntity entity = new(new NitroxId(), 0f, new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), tech.ToLowerInvariant(), true, new NitroxId(), new NitroxTechType(tech), null);
        entityRegistry.AddOrUpdate(entity);
        return entity;
    }

    private Task Send(Player from, CyclopsDroneSeat packet) => processor.Process(new AuthProcessorContext(from, packetSender), packet);

    private CyclopsDroneSeat LastToAll() => (CyclopsDroneSeat)packetSender.SentToAll[^1];

    private CyclopsDroneSeat LastTo(Player player) => (CyclopsDroneSeat)packetSender.Sent.Last(sent => sent.SessionId == player.SessionId).Packet;

    private Task Pay(Player pilot, NitroxId cyclopsId, CyclopsDroneSeatReason answer = CyclopsDroneSeatReason.None, Player? from = null) =>
        Send(from ?? simulator, new CyclopsDroneSeat(CyclopsDroneSeatMessage.Paid, cyclopsId, pilot.SessionId, string.Empty, answer));

    /// <summary>The player asks and the simulator pays: the drone flies.</summary>
    private async Task Launch(Player pilot, NitroxId? cyclopsId = null)
    {
        await Send(pilot, CyclopsDroneSeat.Take(cyclopsId ?? cyclops.Id));
        await Pay(pilot, cyclopsId ?? cyclops.Id);
    }

    // ---- the launch

    [TestMethod]
    public async Task ALaunchIsPaidByTheSimulatorFirstAndThenEverybodyIsToldWithItsTime()
    {
        // the packet claims to be Bob with another name: the server uses the connection
        await Send(alice, new CyclopsDroneSeat(CyclopsDroneSeatMessage.Take, cyclops.Id, bob.SessionId, "Mallory", CyclopsDroneSeatReason.None));

        packetSender.SentToAll.Should().BeEmpty("nothing flies before it is paid");
        CyclopsDroneSeat ask = LastTo(simulator);
        ask.Message.Should().Be(CyclopsDroneSeatMessage.Pay);
        ask.SessionId.Should().Be(alice.SessionId, "the simulator is told whose launch it pays");
        arbiter.IsOperator(alice.SessionId, cyclops.Id).Should().BeTrue("the seat is held while it is paid");
        arbiter.IsFlying(alice.SessionId, cyclops.Id).Should().BeFalse();

        await Pay(alice, cyclops.Id);

        packetSender.SentToAll.Should().ContainSingle();
        CyclopsDroneSeat told = LastToAll();
        told.Message.Should().Be(CyclopsDroneSeatMessage.Seated);
        told.SessionId.Should().Be(alice.SessionId);
        told.PlayerName.Should().Be(alice.Name);
        told.Seconds.Should().Be(serverOptions.DroneLifetimeSeconds);
        arbiter.IsFlying(alice.SessionId, cyclops.Id).Should().BeTrue();
    }

    [TestMethod]
    public async Task TheDefaultsAreFiftyEnergyNinetySecondsAndAMinuteOfCooldown()
    {
        serverOptions.DroneLaunchEnergy.Should().Be(50f);
        serverOptions.DroneLifetimeSeconds.Should().Be(90f);
        serverOptions.DroneCooldownSeconds.Should().Be(60f);
        await Task.CompletedTask;
    }

    [TestMethod]
    public async Task ALaunchTheSimulatorCannotPayIsGivenUpAndThePilotIsToldWhy()
    {
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));
        await Pay(alice, cyclops.Id, CyclopsDroneSeatReason.NoPower);

        packetSender.SentToAll.Should().BeEmpty();
        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.NoPower);
        arbiter.Count.Should().Be(0);
        arbiter.CooldownLeft(cyclops.Id).Should().Be(0f, "a launch that never flew starts no cooldown");
    }

    [TestMethod]
    public async Task OnlyTheSimulatorThatWasAskedCanPayAndOnlyOnce()
    {
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));

        await Pay(alice, cyclops.Id, from: bob);
        await Pay(alice, cyclops.Id, from: alice);
        packetSender.SentToAll.Should().BeEmpty("only the client that was asked pays");

        await Pay(alice, cyclops.Id);
        await Pay(alice, cyclops.Id);
        packetSender.SentToAll.Should().ContainSingle("a second answer changes nothing");
    }

    [TestMethod]
    public async Task APaymentThatComesTooLateIsDroppedAndTheServerGivesTheLaunchUp()
    {
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));
        clock += ScoutDroneRules.PAY_TIMEOUT_MILLISECONDS + 1;

        await arbiter.SweepAsync();
        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.NoAnswer);
        arbiter.Count.Should().Be(0);

        await Pay(alice, cyclops.Id);
        packetSender.SentToAll.Should().BeEmpty();
    }

    [TestMethod]
    public async Task NobodySimulatingTheCyclopsMeansNoLaunch()
    {
        ownership.RevokeIfOwner(cyclops.Id, simulator);

        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));

        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.NoSimulator);
        arbiter.Count.Should().Be(0);
    }

    [TestMethod]
    public async Task ASecondPlayerIsDeniedAndToldWhoFlies()
    {
        await Launch(alice);
        packetSender.Sent.Clear();

        await Send(bob, CyclopsDroneSeat.Take(cyclops.Id));

        CyclopsDroneSeat denied = LastTo(bob);
        denied.Message.Should().Be(CyclopsDroneSeatMessage.Denied);
        denied.Reason.Should().Be(CyclopsDroneSeatReason.Occupied);
        denied.SessionId.Should().Be(alice.SessionId, "the pilot");
        denied.PlayerName.Should().Be(alice.Name);
    }

    [TestMethod]
    public async Task ThePilotWhoAsksAgainIsToldAgainAloneWithTheTimeLeft()
    {
        await Launch(alice);
        clock += 30_000;
        packetSender.SentToAll.Clear();

        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));

        packetSender.SentToAll.Should().BeEmpty("a client that asks in a loop cannot make the server send packets to everybody");
        LastTo(alice).Message.Should().Be(CyclopsDroneSeatMessage.Seated);
        LastTo(alice).Seconds.Should().BeApproximately(60f, 0.01f);
    }

    [TestMethod]
    public async Task APlayerFliesOneDroneAtATime()
    {
        await Launch(alice);
        alice.SubRootId = Optional.Of(secondCyclops.Id);

        await Send(alice, CyclopsDroneSeat.Take(secondCyclops.Id));

        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.SeatedElsewhere);
    }

    [TestMethod]
    public async Task OnlyAPlayerAboardTheCyclopsCanLaunch()
    {
        Player outside = CreatePlayer(5, null);
        await Send(outside, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(outside).Reason.Should().Be(CyclopsDroneSeatReason.NotAboard);

        Player elsewhere = CreatePlayer(6, secondCyclops.Id);
        await Send(elsewhere, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(elsewhere).Reason.Should().Be(CyclopsDroneSeatReason.NotAboard);
        arbiter.Count.Should().Be(0);
    }

    [TestMethod]
    public async Task OnlyALiveCyclopsWithTheUpgradesOnHasADroneBay()
    {
        Player inSeamoth = CreatePlayer(5, seamoth.Id);
        await Send(inSeamoth, CyclopsDroneSeat.Take(seamoth.Id));
        LastTo(inSeamoth).Reason.Should().Be(CyclopsDroneSeatReason.Unavailable);

        cyclops.Metadata = new CyclopsMetadata(false, false, false, false, 0, 100, true);
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.Unavailable);

        cyclops.Metadata = null;
        serverOptions.VehicleUpgrades = false;
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(alice).Reason.Should().Be(CyclopsDroneSeatReason.Unavailable);
        arbiter.Count.Should().Be(0);
    }

    // ---- the end and the cooldown

    [TestMethod]
    public async Task ThePilotEndsTheDroneEverybodyIsToldAndTheCooldownStarts()
    {
        await Launch(alice);
        packetSender.SentToAll.Clear();

        await Send(bob, CyclopsDroneSeat.Leave(cyclops.Id));
        packetSender.SentToAll.Should().BeEmpty("only the pilot ends the drone");

        await Send(alice, CyclopsDroneSeat.Leave(cyclops.Id, CyclopsDroneSeatReason.TimeUp));
        CyclopsDroneSeat told = LastToAll();
        told.Message.Should().Be(CyclopsDroneSeatMessage.Released);
        told.Reason.Should().Be(CyclopsDroneSeatReason.TimeUp);
        told.Seconds.Should().Be(serverOptions.DroneCooldownSeconds);
        arbiter.Count.Should().Be(0);

        await Send(bob, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(bob).Reason.Should().Be(CyclopsDroneSeatReason.Cooldown);
        LastTo(bob).Seconds.Should().BeApproximately(serverOptions.DroneCooldownSeconds, 0.01f);

        clock += (long)(serverOptions.DroneCooldownSeconds * 1000f);
        await Send(bob, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(simulator).Message.Should().Be(CyclopsDroneSeatMessage.Pay, "the cooldown is over");
    }

    private Task ReportPower(bool powered, Player? from = null) =>
        Send(from ?? simulator, new CyclopsDroneSeat(CyclopsDroneSeatMessage.Power, cyclops.Id, default, string.Empty, powered ? CyclopsDroneSeatReason.None : CyclopsDroneSeatReason.NoPower));

    [TestMethod]
    public async Task TheWaitFreezesWithoutPowerAndGoesOnWhenThePowerIsBack()
    {
        await Launch(alice);
        await Send(alice, CyclopsDroneSeat.Leave(cyclops.Id));
        clock += 20_000;
        packetSender.SentToAll.Clear();

        await ReportPower(false);
        CyclopsDroneSeat frozen = LastToAll();
        frozen.Message.Should().Be(CyclopsDroneSeatMessage.Cooldown);
        frozen.Reason.Should().Be(CyclopsDroneSeatReason.NoPower, "everybody is told that the wait is frozen");
        frozen.Seconds.Should().BeApproximately(serverOptions.DroneCooldownSeconds - 20f, 0.01f);

        clock += 300_000;
        arbiter.CooldownLeft(cyclops.Id).Should().BeApproximately(serverOptions.DroneCooldownSeconds - 20f, 0.01f, "a frozen wait does not run");
        await Send(bob, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(bob).Message.Should().Be(CyclopsDroneSeatMessage.Denied);
        LastTo(bob).Reason.Should().Be(CyclopsDroneSeatReason.NoPower);

        await ReportPower(false);
        packetSender.SentToAll.Should().ContainSingle("the same report again changes nothing");

        await ReportPower(true);
        CyclopsDroneSeat running = LastToAll();
        running.Reason.Should().Be(CyclopsDroneSeatReason.Cooldown);
        running.Seconds.Should().BeApproximately(serverOptions.DroneCooldownSeconds - 20f, 0.01f, "the wait goes on from where it stopped");

        clock += (long)((serverOptions.DroneCooldownSeconds - 20f) * 1000f);
        await Send(bob, CyclopsDroneSeat.Take(cyclops.Id));
        LastTo(simulator).Message.Should().Be(CyclopsDroneSeatMessage.Pay, "the wait is over");
    }

    [TestMethod]
    public async Task AWaitThatStartsWithoutPowerStartsFrozen()
    {
        await Launch(alice);
        await ReportPower(false);
        packetSender.SentToAll.Clear();

        await Send(alice, CyclopsDroneSeat.Leave(cyclops.Id));

        packetSender.SentToAll.Should().HaveCount(2);
        ((CyclopsDroneSeat)packetSender.SentToAll[0]).Message.Should().Be(CyclopsDroneSeatMessage.Released);
        CyclopsDroneSeat frozen = LastToAll();
        frozen.Message.Should().Be(CyclopsDroneSeatMessage.Cooldown);
        frozen.Reason.Should().Be(CyclopsDroneSeatReason.NoPower);
        clock += 600_000;
        arbiter.CooldownLeft(cyclops.Id).Should().BeApproximately(serverOptions.DroneCooldownSeconds, 0.01f);
        arbiter.IsCooldownFrozen(cyclops.Id).Should().BeTrue();
    }

    [TestMethod]
    public async Task OnlyTheSimulatorIsHeardOnThePower()
    {
        await Launch(alice);
        await Send(alice, CyclopsDroneSeat.Leave(cyclops.Id));
        packetSender.SentToAll.Clear();

        await ReportPower(false, alice);

        packetSender.SentToAll.Should().BeEmpty();
        arbiter.IsCooldownFrozen(cyclops.Id).Should().BeFalse();
    }

    [TestMethod]
    public async Task ThePilotIsToldWhatTheLaunchCostAndWhatIsLeft()
    {
        await Send(alice, CyclopsDroneSeat.Take(cyclops.Id));
        await Send(simulator, new CyclopsDroneSeat(CyclopsDroneSeatMessage.Paid, cyclops.Id, alice.SessionId, string.Empty, CyclopsDroneSeatReason.None, 0f, 4.2f, 37f));

        CyclopsDroneSeat told = LastToAll();
        told.Message.Should().Be(CyclopsDroneSeatMessage.Seated);
        told.PowerUsedPercent.Should().Be(4.2f);
        told.PowerLeftPercent.Should().Be(37f);
    }

    [TestMethod]
    public async Task TheCooldownIsPerCyclops()
    {
        await Launch(alice);
        await Send(alice, CyclopsDroneSeat.Leave(cyclops.Id));
        Player onSecond = CreatePlayer(7, secondCyclops.Id);

        await Launch(onSecond, secondCyclops.Id);

        arbiter.IsFlying(onSecond.SessionId, secondCyclops.Id).Should().BeTrue();
    }

    [TestMethod]
    public async Task TheServerEndsADroneWhosePilotNeverSaysItsTimeIsUp()
    {
        await Launch(alice);
        packetSender.SentToAll.Clear();

        clock += (long)(serverOptions.DroneLifetimeSeconds * 1000f) + ScoutDroneRules.SERVER_GRACE_MILLISECONDS;
        await arbiter.SweepAsync();
        packetSender.SentToAll.Should().BeEmpty("the grace is not over yet");
        arbiter.IsFlying(alice.SessionId, cyclops.Id).Should().BeTrue();

        clock += 1;
        arbiter.IsFlying(alice.SessionId, cyclops.Id).Should().BeFalse("a pose of a drone past its time is not passed on");
        await arbiter.SweepAsync();
        LastToAll().Reason.Should().Be(CyclopsDroneSeatReason.TimeUp);
        arbiter.Count.Should().Be(0);
        arbiter.CooldownLeft(cyclops.Id).Should().BeGreaterThan(0f);
    }

    [TestMethod]
    public async Task AClientCannotSendTheServersOwnMessages()
    {
        foreach (CyclopsDroneSeatMessage message in new[] { CyclopsDroneSeatMessage.Seated, CyclopsDroneSeatMessage.Released, CyclopsDroneSeatMessage.Denied, CyclopsDroneSeatMessage.Pay, CyclopsDroneSeatMessage.Cooldown, CyclopsDroneSeatMessage.Unknown })
        {
            await Send(alice, new CyclopsDroneSeat(message, cyclops.Id, alice.SessionId, alice.Name, CyclopsDroneSeatReason.None, 999f));
        }

        packetSender.SentToAll.Should().BeEmpty();
        packetSender.Sent.Should().BeEmpty();
        arbiter.Count.Should().Be(0);
    }

    [TestMethod]
    public async Task TheDroneEndsWhenThePilotDisconnectsAndTheOthersAreTold()
    {
        await Launch(alice);
        packetSender.SentToAll.Clear();

        await arbiter.OnEventAsync(new ISessionCleaner.Args(new SessionManager.Session(alice.SessionId, new IPEndPoint(IPAddress.Loopback, 1)), 1));

        arbiter.Count.Should().Be(0);
        packetSender.SentToOthers.Should().ContainSingle().Which.Excluded.Should().Be(alice.SessionId, "the departed player is not told");
        CyclopsDroneSeat told = (CyclopsDroneSeat)packetSender.SentToOthers[0].Packet;
        told.Message.Should().Be(CyclopsDroneSeatMessage.Released);
        told.Reason.Should().Be(CyclopsDroneSeatReason.Disconnected);
        told.PlayerName.Should().Be(alice.Name);
    }

    [TestMethod]
    public async Task TheDroneEndsWhenThePilotDiesLeavesTheCyclopsOrTheCyclopsIsDestroyed()
    {
        await Launch(alice);
        await arbiter.BroadcastEndedAsync(arbiter.ReleaseSession(alice.SessionId), CyclopsDroneSeatReason.Died);
        LastToAll().Reason.Should().Be(CyclopsDroneSeatReason.Died);
        arbiter.Count.Should().Be(0);
        arbiter.ReleaseSession(alice.SessionId).Should().BeEmpty("nothing to release twice");

        clock += 120_000;
        await Launch(alice);
        arbiter.PlayerMoved(alice.SessionId, Optional.Of(cyclops.Id)).Should().BeEmpty("still in the Cyclops");
        await arbiter.BroadcastEndedAsync(arbiter.PlayerMoved(alice.SessionId, Optional.Empty), CyclopsDroneSeatReason.LeftCyclops);
        LastToAll().Reason.Should().Be(CyclopsDroneSeatReason.LeftCyclops);
        arbiter.Count.Should().Be(0);

        clock += 120_000;
        await Launch(bob);
        await arbiter.BroadcastEndedAsync(arbiter.CyclopsGone(cyclops.Id), CyclopsDroneSeatReason.CyclopsDestroyed);
        LastToAll().Reason.Should().Be(CyclopsDroneSeatReason.CyclopsDestroyed);
        LastToAll().SessionId.Should().Be(bob.SessionId);
        arbiter.Count.Should().Be(0);
        arbiter.CooldownLeft(cyclops.Id).Should().Be(0f, "a destroyed Cyclops keeps no cooldown");
    }

    [TestMethod]
    public async Task APlayerWhoJoinsIsToldOfTheDronesThatFlyAndTheCooldowns()
    {
        await Launch(alice);
        Player onSecond = CreatePlayer(7, secondCyclops.Id);
        await Launch(onSecond, secondCyclops.Id);
        await Send(onSecond, CyclopsDroneSeat.Leave(secondCyclops.Id));
        clock += 10_000;
        packetSender.Sent.Clear();
        SessionId joiner = (ushort)9;

        await arbiter.SendSnapshotAsync(joiner);

        packetSender.Sent.Should().HaveCount(2).And.OnlyContain(sent => sent.SessionId == joiner);
        List<CyclopsDroneSeat> told = packetSender.Sent.Select(sent => (CyclopsDroneSeat)sent.Packet).ToList();
        CyclopsDroneSeat flying = told.Single(seat => seat.Message == CyclopsDroneSeatMessage.Seated);
        flying.CyclopsId.Should().Be(cyclops.Id);
        flying.PlayerName.Should().Be(alice.Name);
        flying.Seconds.Should().BeApproximately(serverOptions.DroneLifetimeSeconds - 10f, 0.01f);
        CyclopsDroneSeat cooling = told.Single(seat => seat.Message == CyclopsDroneSeatMessage.Cooldown);
        cooling.CyclopsId.Should().Be(secondCyclops.Id);
        cooling.Seconds.Should().BeApproximately(serverOptions.DroneCooldownSeconds - 10f, 0.01f);
    }

    [TestMethod]
    public void TheArbiterRefusesASessionThatIsNoPlayer()
    {
        arbiter.TrySit(cyclops.Id, default, "Nobody", out _).Should().Be(CyclopsDroneArbiter.SitResult.NotAPlayer);
        arbiter.Count.Should().Be(0);
    }

    [TestMethod]
    public void TheSeatAndPosePacketsSurviveTheSerializer()
    {
        Packet.InitSerializer();
        CyclopsDroneSeat packet = new(CyclopsDroneSeatMessage.Released, new NitroxId(), (SessionId)(ushort)4, "Alice", CyclopsDroneSeatReason.TimeUp, 60f, 4.2f, 37f);

        CyclopsDroneSeat received = (CyclopsDroneSeat)Packet.Deserialize(packet.Serialize());

        received.Should().BeEquivalentTo(packet);
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Take, new NitroxId(), default, null!, CyclopsDroneSeatReason.None).PlayerName.Should().BeEmpty("a name is never null");
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, new NitroxId(), default, "A", CyclopsDroneSeatReason.None, float.NaN).Seconds.Should().Be(0f);
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, new NitroxId(), default, "A", CyclopsDroneSeatReason.None, -4f).Seconds.Should().Be(0f);
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, new NitroxId(), default, "A", CyclopsDroneSeatReason.None).PowerLeftPercent.Should().Be(-1f, "not known unless the payer says");
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Paid, new NitroxId(), default, "A", CyclopsDroneSeatReason.None, 0f, float.NaN, 250f).PowerUsedPercent.Should().Be(-1f);
        new CyclopsDroneSeat(CyclopsDroneSeatMessage.Paid, new NitroxId(), default, "A", CyclopsDroneSeatReason.None, 0f, float.NaN, 250f).PowerLeftPercent.Should().Be(100f);

        CyclopsDronePose pose = new(new NitroxId(), new NitroxVector3(1f, -20f, 3f), NitroxQuaternion.Identity, true);
        CyclopsDronePose poseReceived = (CyclopsDronePose)Packet.Deserialize(pose.Serialize());
        poseReceived.Should().BeEquivalentTo(pose);
    }

    private static Player CreatePlayer(ushort sessionId, NitroxId? subRoot)
    {
        return new Player(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), subRoot == null ? Optional.Empty : Optional.Of(subRoot), Perms.PLAYER,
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
