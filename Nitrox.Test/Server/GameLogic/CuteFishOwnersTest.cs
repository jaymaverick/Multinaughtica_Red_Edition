using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

[TestClass]
public class CuteFishOwnersTest
{
    private readonly SimulationOwnershipData locks = new();
    private readonly Player releaser = CreatePlayer(1);
    private readonly Player buddy = CreatePlayer(2);
    private CuteFishOwners owners = null!;

    [TestInitialize]
    public void Init() => owners = new CuteFishOwners(locks, Substitute.For<IPacketSender>(), NullLogger<CuteFishOwners>.Instance);

    [TestMethod]
    public void TheReleaserGetsTheFishBackWhenTheyHaveItLoaded()
    {
        WorldEntity fish = CreateFish();
        owners.EntityReleased(fish, releaser);
        locks.TryToAcquire(fish.Id, buddy, SimulationLockType.TRANSIENT);

        owners.TryReturnToOwner(fish, buddy, [buddy], out _).Should().BeFalse("the owner is offline");
        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out _).Should().BeFalse("the owner does not have the fish loaded");

        releaser.AddCells([fish.AbsoluteEntityCell]);
        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out SimulatedEntity? change).Should().BeTrue();
        change!.SessionId.Should().Be(releaser.SessionId);
        change.ChangesPosition.Should().BeTrue();
        locks.GetPlayerForLock(fish.Id).Should().Be(releaser);

        owners.TryReturnToOwner(fish, releaser, [buddy, releaser], out _).Should().BeFalse("the owner has it already");
    }

    [TestMethod]
    public void AGlobalFishWaitsForTheOwnersLoadingScreen()
    {
        GlobalRootEntity fish = new(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), 100, "classId", false, new NitroxId(), new NitroxTechType("Cutefish"), null, null, []);
        owners.EntityReleased(fish, releaser);
        locks.TryToAcquire(fish.Id, buddy, SimulationLockType.TRANSIENT);

        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out _).Should().BeFalse();
        releaser.AddCells([new AbsoluteEntityCell(NitroxVector3.Zero, 0)]);
        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out _).Should().BeTrue();
    }

    [TestMethod]
    public void AFishWithoutAnOwnerGetsThePlayerWhoControlsIt()
    {
        WorldEntity fish = CreateFish();

        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out _).Should().BeFalse();

        owners.OwnerOf(fish.Id).Should().Be(buddy.Name);
    }

    [TestMethod]
    public void AnExclusiveLockIsNotTaken()
    {
        WorldEntity fish = CreateFish();
        owners.EntityReleased(fish, releaser);
        releaser.AddCells([fish.AbsoluteEntityCell]);
        locks.TryToAcquire(fish.Id, buddy, SimulationLockType.EXCLUSIVE);

        owners.TryReturnToOwner(fish, buddy, [buddy, releaser], out _).Should().BeFalse();
        locks.GetPlayerForLock(fish.Id).Should().Be(buddy);
    }

    [TestMethod]
    public void OtherCreaturesAndAFishInATankHaveNoOwner()
    {
        WorldEntity peeper = CreateFish("Peeper");
        WorldEntity inTank = CreateFish(parentId: new NitroxId());
        foreach (WorldEntity entity in new[] { peeper, inTank })
        {
            owners.EntityReleased(entity, releaser);
            owners.TryReturnToOwner(entity, buddy, [buddy, releaser], out _).Should().BeFalse();
            owners.OwnerOf(entity.Id).Should().BeNull();
        }
    }

    [TestMethod]
    public void OwnersAreSavedAndThoseOfAMissingFishAreDropped()
    {
        WorldEntity fish = CreateFish();
        WorldEntity gone = CreateFish();
        owners.EntityReleased(fish, releaser);
        owners.EntityReleased(gone, buddy);
        locks.TryToAcquire(fish.Id, releaser, SimulationLockType.TRANSIENT);
        owners.TrySetFollow(fish, releaser, true, out _).Should().BeTrue();

        CuteFishOwners loaded = new(locks, Substitute.For<IPacketSender>(), NullLogger<CuteFishOwners>.Instance);
        loaded.Load(owners.ToSaveData(), id => id.Equals(fish.Id) ? fish : null);

        loaded.OwnerOf(fish.Id).Should().Be(releaser.Name);
        loaded.FollowerOf(fish.Id).Should().Be(releaser.Name);
        loaded.OwnerOf(gone.Id).Should().BeNull();
        loaded.Load(null, _ => fish);
        loaded.OwnerOf(fish.Id).Should().BeNull("a world of an older server has no owners");
    }

    [TestMethod]
    public void AFishThatFollowsStaysWithItsPlayerOutsideTheLoadedCells()
    {
        WorldEntity fish = CreateFish();
        owners.EntityReleased(fish, releaser);
        locks.TryToAcquire(fish.Id, releaser, SimulationLockType.TRANSIENT);
        releaser.CanSee(fish).Should().BeFalse();

        owners.TrySetFollow(fish, releaser, true, out string follower).Should().BeTrue();
        follower.Should().Be(releaser.Name);
        releaser.CanSee(fish).Should().BeTrue("the server only takes a creature from a player who cannot see it");

        owners.TrySetFollow(fish, releaser, false, out _).Should().BeTrue();
        owners.FollowerOf(fish.Id).Should().BeEmpty();
        releaser.CanSee(fish).Should().BeFalse();
    }

    [TestMethod]
    public void OnlyThePlayerWhoControlsTheFishCanTellItToFollow()
    {
        WorldEntity fish = CreateFish();
        locks.TryToAcquire(fish.Id, releaser, SimulationLockType.TRANSIENT);

        owners.TrySetFollow(fish, buddy, true, out _).Should().BeFalse();

        owners.FollowerOf(fish.Id).Should().BeNull();
    }

    [TestMethod]
    public void AFishThatNoGameShowsIsBroughtBack()
    {
        WorldEntity fish = CreateFish();
        owners.EntityReleased(fish, releaser);
        Player[] players = [buddy, releaser];

        owners.TryFindMissing(fish, players, 0, out _, out _).Should().BeFalse();
        owners.TryFindMissing(fish, players, 60000, out _, out _).Should().BeFalse("nobody is there");

        buddy.AddCells([fish.AbsoluteEntityCell]);
        releaser.AddCells([fish.AbsoluteEntityCell]);
        owners.TryFindMissing(fish, players, 60000, out _, out _).Should().BeFalse("they only just came");
        owners.PositionReceived(fish, 69000);
        owners.TryFindMissing(fish, players, 70000, out _, out _).Should().BeFalse("its position came");
        owners.TryFindMissing(fish, players, 79000, out _, out _).Should().BeFalse();

        owners.TryFindMissing(fish, players, 80000, out List<Player> viewers, out SimulatedEntity? simulation).Should().BeTrue();
        viewers.Should().BeEquivalentTo(players);
        simulation!.SessionId.Should().Be(releaser.SessionId, "the owner is there");
        locks.GetPlayerForLock(fish.Id).Should().Be(releaser);

        owners.TryFindMissing(fish, players, 81000, out _, out _).Should().BeFalse("it was just sent");
        owners.TryFindMissing(fish, players, 90000, out _, out _).Should().BeTrue();
        owners.TryFindMissing(fish, players, 100000, out _, out _).Should().BeTrue();
        owners.TryFindMissing(fish, players, 110000, out _, out _).Should().BeFalse("it does not help");
    }

    [TestMethod]
    public void EveryFishCanBeGivenToAnotherPlayer()
    {
        WorldEntity fish = CreateFish();
        owners.EntityReleased(fish, releaser);

        owners.GiveAllTo(buddy.Name).Should().Be(1);

        owners.OwnerOf(fish.Id).Should().Be(buddy.Name);
    }

    private static WorldEntity CreateFish(string techType = "Cutefish", NitroxId? parentId = null) =>
        new(new NitroxTransform(new NitroxVector3(10, -20, 30), NitroxQuaternion.Identity, NitroxVector3.One), 0, "classId", false, new NitroxId(), new NitroxTechType(techType), null, parentId, []);

    private static Player CreatePlayer(ushort sessionId) =>
        new(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
            new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
            new Dictionary<string, PingInstancePreference>(), [], false, true);
}
