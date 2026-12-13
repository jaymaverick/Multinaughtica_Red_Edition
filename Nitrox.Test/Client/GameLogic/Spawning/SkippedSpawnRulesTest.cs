namespace NitroxClient.GameLogic.Spawning;

[TestClass]
public class SkippedSpawnRulesTest
{
    [TestMethod]
    [DataRow("QueuedForAwake")]
    [DataRow("IsAsleep")]
    [DataRow(SkippedSpawnTracker.STATE_NO_CELL)]
    public void MustAskAgain_ACellThatIsStillListedAndNotWakingIsAskedForAgain(string cellState)
    {
        // Lifepod 4, 2026-12-13: the root of the pod was skipped in QueuedForAwake and IsAsleep and never came again
        SkippedSpawnRules.MustAskAgain(cellState, true).Should().BeTrue();
    }

    [TestMethod]
    [DataRow("QueuedForAwake")]
    [DataRow("IsAsleep")]
    [DataRow(SkippedSpawnTracker.STATE_NO_CELL)]
    public void MustAskAgain_ACellThatIsNotListedAsksAgainByItself(string cellState)
    {
        SkippedSpawnRules.MustAskAgain(cellState, false).Should().BeFalse();
    }

    [TestMethod]
    [DataRow("InAwakeAsync")]
    [DataRow("InAwakeAsyncToSleep")]
    [DataRow("InSleepAsync")]
    [DataRow("InSleepAsyncToAwake")]
    public void MustAskAgain_ACellInTheMiddleOfWakingOrSleepingIsLeftAlone(string cellState)
    {
        // Its wake reported it already: taken off the list there, it could be left never reported again
        SkippedSpawnRules.MustAskAgain(cellState, true).Should().BeFalse();
    }
}
