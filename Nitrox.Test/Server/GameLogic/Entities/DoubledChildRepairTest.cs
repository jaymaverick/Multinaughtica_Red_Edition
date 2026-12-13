using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using static Nitrox.Server.Subnautica.Models.GameLogic.Entities.RepairTestData;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     A Cyclops that a client built or spawned listed 8 of its path children twice under one id (world "debianm", 2026-12-13: <c>[WorldAudit] duplicate ids: 8</c>, all under
///     VehicleEntity 71927226). The copies are merged into one, nothing they hold is lost.
/// </summary>
[TestClass]
public class DoubledChildRepairTest
{
    private static VehicleEntity Cyclops() => new(new NitroxId(), 0f, new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), "cyclops", true, new NitroxId(), new NitroxTechType("Cyclops"), null);

    private static PathBasedChildEntity Part(NitroxId id, Entity parent, string path = "Locker01")
    {
        PathBasedChildEntity part = new(path, id, null, null, parent.Id, []);
        parent.ChildEntities.Add(part);
        return part;
    }

    private static InventoryItemEntity Item(int id, Entity parent, string tech = "Quartz")
    {
        InventoryItemEntity item = new(Id(id), "class", new NitroxTechType(tech), null, parent.Id, []);
        parent.ChildEntities.Add(item);
        return item;
    }

    private static Func<NitroxId, Entity?> NoneRegistered => _ => null;

    [TestMethod]
    public void AHealthyVehicleIsLeftAsItIs()
    {
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity locker = Part(Id(1), cyclops);
        Item(2, locker);
        Part(Id(3), cyclops, "Fabricator");

        DoubledChildRepair.Merge(cyclops, NoneRegistered).Should().Be(0);

        cyclops.ChildEntities.Should().HaveCount(2);
        locker.ChildEntities.Should().ContainSingle();
    }

    [TestMethod]
    public void TheCopyTheRegistryHoldsIsKeptWithTheItemsOfBoth()
    {
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity first = Part(Id(1), cyclops);
        PathBasedChildEntity second = Part(Id(1), cyclops);
        InventoryItemEntity early = Item(2, first);
        InventoryItemEntity late = Item(3, second);

        int merged = DoubledChildRepair.Merge(cyclops, id => id.Equals(Id(1)) ? second : null);

        merged.Should().Be(1);
        cyclops.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(second);
        second.ChildEntities.Should().HaveCount(2);
        second.ChildEntities[0].Should().BeSameAs(late);
        second.ChildEntities[1].Should().BeSameAs(early);
        early.ParentId.Should().Be(second.Id);
        first.ChildEntities.Should().BeEmpty();
    }

    [TestMethod]
    public void WithoutARegisteredCopyTheOneWithContentsIsKept()
    {
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity withBattery = Part(Id(1), cyclops, "PowerCellSlot");
        withBattery.ChildEntities.Add(new InstalledBatteryEntity(0, Id(5), new NitroxTechType("PowerCell"), null, withBattery.Id, []));
        PathBasedChildEntity empty = Part(Id(1), cyclops, "PowerCellSlot");

        DoubledChildRepair.Merge(cyclops, NoneRegistered).Should().Be(1);

        cyclops.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(withBattery);
        withBattery.ChildEntities.Should().ContainSingle().Which.Id.Should().Be(Id(5));
        empty.ChildEntities.Should().BeEmpty();
    }

    [TestMethod]
    public void EightDoubledPartsBecomeEight()
    {
        VehicleEntity cyclops = Cyclops();
        for (int i = 1; i <= 8; i++)
        {
            Part(Id(i), cyclops, $"Part{i}");
            Part(Id(i), cyclops, $"Part{i}");
        }
        Part(Id(20), cyclops, "Fabricator");

        DoubledChildRepair.Merge(cyclops, NoneRegistered).Should().Be(8);

        cyclops.ChildEntities.Should().HaveCount(9);
        cyclops.ChildEntities.Select(child => child.Id).Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void TheSameObjectListedTwiceIsListedOnce()
    {
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity locker = Part(Id(1), cyclops);
        cyclops.ChildEntities.Add(locker);

        DoubledChildRepair.Merge(cyclops, NoneRegistered).Should().Be(1);

        cyclops.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(locker);
    }

    [TestMethod]
    public void AnItemThatBothCopiesHoldStaysOnce()
    {
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity first = Part(Id(1), cyclops);
        PathBasedChildEntity second = Part(Id(1), cyclops);
        Item(2, first);
        InventoryItemEntity kept = Item(2, second);

        DoubledChildRepair.Merge(cyclops, id => id.Equals(Id(1)) ? second : id.Equals(Id(2)) ? kept : null);

        second.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(kept);
    }

    [TestMethod]
    public void AfterTheMergeAndARegistrationTheAuditFindsNoDuplicate()
    {
        EntityRegistry registry = new(NullLogger<EntityRegistry>.Instance);
        VehicleEntity cyclops = Cyclops();
        PathBasedChildEntity first = Part(Id(1), cyclops);
        Part(Id(1), cyclops);
        Item(2, first);
        registry.AddOrUpdate(cyclops);
        WorldAudit.Run(registry.GetAllEntities(), IsCreature).DuplicateIds.Should().Be(1, "the defect as the save had it");

        DoubledChildRepair.Merge(cyclops, id => registry.GetEntityById(id).OrNull());
        registry.AddEntitiesIgnoringDuplicate(cyclops.ChildEntities);

        WorldAudit.Run(registry.GetAllEntities(), IsCreature).DuplicateIds.Should().Be(0);
        registry.TryGetEntityById(Id(2), out InventoryItemEntity? item).Should().BeTrue();
        cyclops.ChildEntities.Should().ContainSingle().Which.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(item);
    }

    [TestMethod]
    public void ARegisteredChildIsNotListedTwiceByItsParent()
    {
        EntityRegistry registry = new(NullLogger<EntityRegistry>.Instance);
        VehicleEntity cyclops = Cyclops();
        registry.AddOrUpdate(cyclops);
        PathBasedChildEntity locker = new("Locker01", Id(1), null, null, cyclops.Id, []);
        cyclops.ChildEntities.Add(new PathBasedChildEntity("Locker01", Id(1), null, null, cyclops.Id, []));

        registry.AddToParent(locker);

        cyclops.ChildEntities.Should().ContainSingle().Which.Should().BeSameAs(locker);
    }
}
