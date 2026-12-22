using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

[TestClass]
public class VehicleLightsRulesTest
{
    [TestMethod]
    public void SeamothLightsAreTurnedOffAndTheRestIsKept()
    {
        NitroxVector3[] colors = [new(1f, 0f, 0f)];
        Entity on = new PrefabChildEntity(new NitroxId(), "seamoth", NitroxTechType.None, 0, new SeamothMetadata(true, 150f, true, "Moth", colors), new NitroxId());
        Entity off = new PrefabChildEntity(new NitroxId(), "seamoth", NitroxTechType.None, 0, new SeamothMetadata(false, 200f, false, "Other", []), new NitroxId());

        VehicleLightsRules.TurnSeamothLightsOff([on, off]).Should().Be(1);

        SeamothMetadata turnedOff = (SeamothMetadata)on.Metadata;
        turnedOff.LightsOn.Should().BeFalse();
        turnedOff.Health.Should().Be(150f);
        turnedOff.InPrecursor.Should().BeTrue();
        turnedOff.Name.Should().Be("Moth");
        turnedOff.Colors.Should().Equal(colors);
        ((SeamothMetadata)off.Metadata).LightsOn.Should().BeFalse();
    }
}
