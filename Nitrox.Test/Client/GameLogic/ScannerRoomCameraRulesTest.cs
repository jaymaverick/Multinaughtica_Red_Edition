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

    [TestMethod]
    public void TheDocksAreNumberedByTheirPlaceInTheRoomWhateverOrderTheyAreFoundIn()
    {
        // the same two docks, found in either order: the one with the smaller x is dock 0 on every client
        ScannerRoomCameraRules.OrderDocks([(2.5f, -1f, 0f), (-2.5f, -1f, 0f)]).Should().Equal(1, 0);
        ScannerRoomCameraRules.OrderDocks([(-2.5f, -1f, 0f), (2.5f, -1f, 0f)]).Should().Equal(0, 1);
    }

    [TestMethod]
    public void ATinyDifferenceInAPositionDoesNotChangeTheOrder()
    {
        // same x on both clients up to the last digits: z decides, not the float noise in x
        ScannerRoomCameraRules.OrderDocks([(0.00001f, 0f, 3f), (0f, 0f, -3f)]).Should().Equal(1, 0);
        ScannerRoomCameraRules.OrderDocks([(0f, 0f, 3f), (0.00001f, 0f, -3f)]).Should().Equal(1, 0);
    }

    [TestMethod]
    public void NoDocksGiveNoOrder()
    {
        ScannerRoomCameraRules.OrderDocks([]).Should().BeEmpty();
    }

    [TestMethod]
    public void ACameraThisPlayerFliesIsNotMovedByAnotherPlayersLetGo()
    {
        ScannerRoomCameraRules.ShouldPutReceivedState(controlledHere: true).Should().BeFalse();
        ScannerRoomCameraRules.ShouldPutReceivedState(controlledHere: false).Should().BeTrue();
    }

    [TestMethod]
    public void OnlyARealMoveOfTheFlownCameraIsSent()
    {
        ScannerRoomCameraRules.PoseChanged(distanceMoved: 0.001f, degreesTurned: 0.1f).Should().BeFalse("standing still");
        ScannerRoomCameraRules.PoseChanged(distanceMoved: 0.5f, degreesTurned: 0f).Should().BeTrue();
        ScannerRoomCameraRules.PoseChanged(distanceMoved: 0f, degreesTurned: 5f).Should().BeTrue("turning to look around");
    }

    [TestMethod]
    public void TheCopyClosesTheGapAtTheSameSpeedAtAnyFrameRate()
    {
        ScannerRoomCameraRules.FollowBlend(0f).Should().Be(0f);
        float oneLongFrame = ScannerRoomCameraRules.FollowBlend(0.1f);
        float twoShortFrames = 1f - (1f - ScannerRoomCameraRules.FollowBlend(0.05f)) * (1f - ScannerRoomCameraRules.FollowBlend(0.05f));
        twoShortFrames.Should().BeApproximately(oneLongFrame, 0.0001f);
        ScannerRoomCameraRules.FollowBlend(10f).Should().BeApproximately(1f, 0.0001f);
    }

    [TestMethod]
    public void ACameraSomebodyFliesCanBeFlownByThatPlayerOnly()
    {
        ScannerRoomCameraRules.MayFly(flownByThisPlayer: true).Should().BeTrue();
        ScannerRoomCameraRules.MayFly(flownByThisPlayer: false).Should().BeFalse();
    }
}

