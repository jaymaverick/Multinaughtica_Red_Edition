namespace NitroxClient.GameLogic;

[TestClass]
public class ScannerRoomCameraRulesTest
{
    [TestMethod]
    public void APlayersOwnDockCameraCannotBeTakenIntoTheInventory()
    {
        // taken, it got an id and became a real item while the other player kept a camera in that dock: three cameras (live test of 2026-12-12)
        ScannerRoomCameraRules.MayBePickedUp(cameraHasNitroxId: false).Should().BeFalse();
    }

    [TestMethod]
    public void ACameraThatIsAnItemCanBePickedUp()
    {
        ScannerRoomCameraRules.MayBePickedUp(cameraHasNitroxId: true).Should().BeTrue();
    }

    [TestMethod]
    public void APlayersOwnCameraOutInTheWaterGoesWithItsRoom()
    {
        ScannerRoomCameraRules.ShouldRemoveWithRoom(cameraHasNitroxId: false, cameraIsDocked: false).Should().BeTrue();
    }

    [TestMethod]
    public void ACameraThatIsAnItemStaysWhenTheRoomGoes()
    {
        ScannerRoomCameraRules.ShouldRemoveWithRoom(cameraHasNitroxId: true, cameraIsDocked: false).Should().BeFalse();
    }

    [TestMethod]
    public void ADockedCameraIsLeftToItsDock()
    {
        ScannerRoomCameraRules.ShouldRemoveWithRoom(cameraHasNitroxId: false, cameraIsDocked: true).Should().BeFalse();
    }
}
