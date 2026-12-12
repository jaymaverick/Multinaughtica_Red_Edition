using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;

namespace NitroxClient.GameLogic.Helper;

[TestClass]
public class BatteryChildEntityHelperTest
{
    [TestMethod]
    public void ThePrefabChildCopyOfTheInstalledBatteryIsDropped()
    {
        // a dropped scanner room camera sent its battery twice under one id, as a prefab child and as the installed battery (live test of 2026-12-12)
        NitroxId itemId = new();
        NitroxId batteryId = new();
        NitroxId otherChildId = new();
        List<Entity> children =
        [
            new PrefabChildEntity(batteryId, "battery-class", new NitroxTechType("Battery"), 0, null, itemId),
            new PrefabChildEntity(otherChildId, "light-class", new NitroxTechType("None"), 0, null, itemId)
        ];

        BatteryChildEntityHelper.RemovePrefabChildCopies(children, batteryId).Should().Be(1);

        children.Should().ContainSingle().Which.Id.Should().Be(otherChildId);
    }

    [TestMethod]
    public void AnInstalledBatteryEntityIsNotACopy()
    {
        NitroxId itemId = new();
        NitroxId batteryId = new();
        List<Entity> children = [new InstalledBatteryEntity(0, batteryId, new NitroxTechType("Battery"), null, itemId, [])];

        BatteryChildEntityHelper.RemovePrefabChildCopies(children, batteryId).Should().Be(0);

        children.Should().HaveCount(1);
    }
}
