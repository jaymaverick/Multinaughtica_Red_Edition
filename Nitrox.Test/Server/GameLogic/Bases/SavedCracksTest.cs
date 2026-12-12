using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Bases;

[TestClass]
public class SavedCracksTest
{
    private static readonly NitroxId mainBaseId = new("ce521a91-a6f8-4e52-8a28-d3d735833dba");
    private static readonly NitroxId otherBaseId = new("11111111-2222-3333-4444-555555555555");
    private static readonly NitroxId firstCrackId = new("3d54975f-289f-4bfe-bf32-a7f9cff2c3dd");
    private static readonly NitroxId secondCrackId = new("e81128f0-a744-4041-be81-61558a4a8143");
    private static readonly NitroxId otherCrackId = new("abcdef01-0000-0000-0000-000000000000");

    private static BuildEntity Base(NitroxId id, params BaseLeakEntity[] cracks)
    {
        BuildEntity buildEntity = BuildEntity.MakeEmpty();
        buildEntity.Id = id;
        buildEntity.Transform = new NitroxTransform(new NitroxVector3(10, -20, 30), NitroxQuaternion.Identity, NitroxVector3.One);
        buildEntity.ChildEntities = [..cracks];
        return buildEntity;
    }

    private static BaseLeakEntity Crack(NitroxId id, NitroxId baseId, float health, int x) => new(health, new NitroxInt3(x, -1, 0), id, baseId);

    private static List<BuildEntity> World() =>
    [
        Base(mainBaseId, Crack(firstCrackId, mainBaseId, 70, -2), Crack(secondCrackId, mainBaseId, 60, -4)),
        Base(otherBaseId, Crack(otherCrackId, otherBaseId, 40, 1)),
        Base(new NitroxId())
    ];

    [TestMethod]
    public void WithoutAFilterEveryCrackOfEveryBaseIsFound()
    {
        SavedCracks.Find(World()).Select(found => found.Crack.Id).Should().BeEquivalentTo([firstCrackId, secondCrackId, otherCrackId]);
        SavedCracks.Find(World(), "  ").Should().HaveCount(3);
    }

    [TestMethod]
    public void TheStartOfABaseIdFindsTheCracksOfThatBase()
    {
        SavedCracks.Find(World(), "CE521A91").Select(found => found.Crack.Id).Should().BeEquivalentTo([firstCrackId, secondCrackId]);
    }

    [TestMethod]
    public void TheStartOfACrackIdFindsOnlyThatCrack()
    {
        List<(BuildEntity Base, BaseLeakEntity Crack)> found = SavedCracks.Find(World(), "e81128f0");
        found.Should().ContainSingle();
        found[0].Crack.Id.Should().Be(secondCrackId);
        found[0].Base.Id.Should().Be(mainBaseId);
    }

    [TestMethod]
    public void AFilterThatMatchesNothingFindsNothing()
    {
        SavedCracks.Find(World(), "99999999").Should().BeEmpty();
    }

    [TestMethod]
    public void TheDescriptionNamesTheCrackTheBaseTheCellAndTheHealth()
    {
        (BuildEntity buildEntity, BaseLeakEntity crack) = SavedCracks.Find(World(), "3d54975f").Single();
        string description = SavedCracks.Describe(buildEntity, crack);
        description.Should().Be("crack 3d54975f on base ce521a91 (at 10 -20 30), cell -2,-1,0, health 70");
    }
}
