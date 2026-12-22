using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

[TestClass]
public class CuteFishOwnersTest
{
    private readonly SimulationOwnershipData locks = new();
    private readonly Player releaser = CreatePlayer(1);
    private readonly Player buddy = CreatePlayer(2);
    private CuteFishOwners owners = null!;

    [TestInitialize]
    public void Init() => owners = new CuteFishOwners(locks, NullLogger<CuteFishOwners>.Instance);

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

        CuteFishOwners loaded = new(locks, NullLogger<CuteFishOwners>.Instance);
        loaded.Load(owners.ToSaveData(), id => id.Equals(fish.Id));

        loaded.OwnerOf(fish.Id).Should().Be(releaser.Name);
        loaded.OwnerOf(gone.Id).Should().BeNull();
        loaded.Load(null, _ => true);
        loaded.OwnerOf(fish.Id).Should().BeNull("a world of an older server has no owners");
    }

    private static WorldEntity CreateFish(string techType = "Cutefish", NitroxId? parentId = null) =>
        new(new NitroxTransform(new NitroxVector3(10, -20, 30), NitroxQuaternion.Identity, NitroxVector3.One), 0, "classId", false, new NitroxId(), new NitroxTechType(techType), null, parentId, []);

    private static Player CreatePlayer(ushort sessionId) =>
        new(sessionId, sessionId, $"Player{sessionId}", false, null, NitroxVector3.Zero, NitroxQuaternion.Identity, new NitroxId(), Optional.Empty, Perms.PLAYER,
            new PlayerStatsData(100, 100, 100, 100, 100, 0), SubnauticaGameMode.SURVIVAL, [], [], new Dictionary<string, NitroxId>(), new Dictionary<string, float>(),
            new Dictionary<string, PingInstancePreference>(), [], false, true);
}
