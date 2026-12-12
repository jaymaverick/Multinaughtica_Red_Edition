using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

[TestClass]
public class VehicleLightsStateTest
{
    [TestInitialize]
    public void Setup() => VehicleLightsState.Clear();

    [TestMethod]
    public void HolderSendsItsSwitch()
    {
        NitroxId id = new();
        VehicleLightsState.Remember(id, false);

        VehicleLightsState.Decide(id, true, fromServer: false, holdsVehicle: true).Should().Be(VehicleLightsState.LightsChange.Send);
    }

    [TestMethod]
    public void CopyThatTurnsOnByItselfIsPutBack()
    {
        // 2026-12-13: the joining player's copy of a parked Seamoth turned its lights on once the join was done, the server had them off
        NitroxId id = new();
        VehicleLightsState.Remember(id, false);

        VehicleLightsState.Decide(id, true, fromServer: false, holdsVehicle: false).Should().Be(VehicleLightsState.LightsChange.PutBack);
    }

    [TestMethod]
    public void ServerStateIsNeverSentBack()
    {
        NitroxId id = new();

        VehicleLightsState.Decide(id, true, fromServer: true, holdsVehicle: true).Should().Be(VehicleLightsState.LightsChange.FromServer);
        VehicleLightsState.Decide(id, true, fromServer: true, holdsVehicle: false).Should().Be(VehicleLightsState.LightsChange.FromServer);
    }

    [TestMethod]
    public void CopyWithoutKnownStateOrAlreadyMatchingIsLeftAlone()
    {
        NitroxId id = new();
        VehicleLightsState.Decide(id, true, fromServer: false, holdsVehicle: false).Should().Be(VehicleLightsState.LightsChange.Ignore);

        VehicleLightsState.Remember(id, true);
        VehicleLightsState.Decide(id, true, fromServer: false, holdsVehicle: false).Should().Be(VehicleLightsState.LightsChange.Ignore);
    }

    [TestMethod]
    public void RememberTellsWhetherItIsNews()
    {
        NitroxId id = new();

        VehicleLightsState.Remember(id, false).Should().BeTrue();
        VehicleLightsState.Remember(id, false).Should().BeFalse();
        VehicleLightsState.Remember(id, true).Should().BeTrue();
        VehicleLightsState.TryGet(id, out bool on).Should().BeTrue();
        on.Should().BeTrue();
    }
}
