using Nitrox.Model.Subnautica.DataStructures.GameLogic;

namespace Nitrox.Model.Subnautica;

/// <summary>
///     The numbers that the scout drone changes about the game's camera drone (feature group 3, station 4): the thrust for a top speed that is a multiple of the Seamoth's, the static and the black fade of a weak signal,
///     the leash past the range, and the clock of a flight (its lifetime, the cooldown, the server's grace).
/// </summary>
[TestClass]
public class ScoutDroneRulesTest
{
    // the game's step: 50 physics steps per second
    private const float STEP = 0.02f;

    [TestMethod]
    public void TheThrustSettlesAtTheSpeedOfTheSeamothTimesTheFactor()
    {
        // simulate what Unity does each step: push by the acceleration, then take the drag off
        foreach (float factor in new[] { 1f, 2f, 3.5f })
        {
            float drag = 2f;
            float thrust = ScoutDroneRules.ThrustAcceleration(factor, drag, STEP);
            float speed = 0f;
            for (int i = 0; i < 2000; i++)
            {
                speed = (speed + thrust * STEP) * (1f - drag * STEP);
            }

            speed.Should().BeApproximately(factor * ScoutDroneRules.SEAMOTH_TOP_SPEED, 0.05f);
        }
    }

    [TestMethod]
    public void TheThrustOfTheVanillaDroneSettlesNearTenMetresPerSecond()
    {
        // the drone's prefab: underwater drag 2, thrust 20: the factor that matches the game's own speed is a little under the Seamoth's
        float drag = 2f;
        float speed = 0f;
        for (int i = 0; i < 2000; i++)
        {
            speed = (speed + ScoutDroneRules.VANILLA_THRUST * STEP) * (1f - drag * STEP);
        }

        speed.Should().BeApproximately(9.6f, 0.05f);
        (speed / ScoutDroneRules.SEAMOTH_TOP_SPEED).Should().BeLessThan(1f);
    }

    [TestMethod]
    public void ANonsenseThrustInputFallsBackToTheGamesOwnThrust()
    {
        ScoutDroneRules.ThrustAcceleration(float.NaN, 2f, STEP).Should().Be(ScoutDroneRules.VANILLA_THRUST);
        ScoutDroneRules.ThrustAcceleration(2f, 0f, STEP).Should().Be(ScoutDroneRules.VANILLA_THRUST);
        ScoutDroneRules.ThrustAcceleration(2f, 2f, -1f).Should().Be(ScoutDroneRules.VANILLA_THRUST);
        ScoutDroneRules.ThrustAcceleration(-3f, 2f, STEP).Should().Be(ScoutDroneRules.VANILLA_THRUST);
        float huge = ScoutDroneRules.ThrustAcceleration(2f, 100f, STEP);
        float.IsInfinity(huge).Should().BeFalse("a drag that would eat the whole step keeps a floor under the divisor");
    }

    [TestMethod]
    public void TheStaticBeginsAtTheStartAndIsFullAtTheRange()
    {
        ScoutDroneRules.Noise(0f, 1000f, 0.5f).Should().Be(0f);
        ScoutDroneRules.Noise(500f, 1000f, 0.5f).Should().Be(0f);
        ScoutDroneRules.Noise(750f, 1000f, 0.5f).Should().BeApproximately(0.5f, 0.0001f);
        ScoutDroneRules.Noise(1000f, 1000f, 0.5f).Should().Be(1f);
        ScoutDroneRules.Noise(5000f, 1000f, 0.5f).Should().Be(1f, "the static does not go beyond full, unlike the game's, which has no end");
    }

    [TestMethod]
    public void TheStaticHandlesTheEdgesOfItsInputs()
    {
        ScoutDroneRules.Noise(100f, 1000f, 0f).Should().BeApproximately(0.1f, 0.0001f, "a start of zero means static from the dock on");
        ScoutDroneRules.Noise(990f, 1000f, 5f).Should().BeLessThan(1f, "a start beyond the range is held just inside it");
        ScoutDroneRules.Noise(float.NaN, 1000f, 0.5f).Should().Be(0f);
        ScoutDroneRules.Noise(500f, 0f, 0.5f).Should().Be(0f);
        ScoutDroneRules.Noise(500f, float.PositiveInfinity, 0.5f).Should().Be(0f);
    }

    [TestMethod]
    public void ThePictureGoesBlackOnlyPastTheRangeAndNeverCompletelyBlack()
    {
        ScoutDroneRules.Fader(0f, 1000f).Should().Be(0f);
        ScoutDroneRules.Fader(1000f, 1000f).Should().Be(0f);
        ScoutDroneRules.Fader(1050f, 1000f).Should().BeApproximately(0.5f, 0.0001f);
        ScoutDroneRules.Fader(1100f, 1000f).Should().Be(ScoutDroneRules.MAX_BLACK);
        ScoutDroneRules.Fader(9000f, 1000f).Should().Be(ScoutDroneRules.MAX_BLACK);
        ScoutDroneRules.Fader(float.NaN, 1000f).Should().Be(0f);
    }

    [TestMethod]
    public void PastTheRangeTheLeashDropsTheOutwardPartOfTheWish()
    {
        // home is straight "up" from the dock (0,1,0); the drone is 1200 m out of a 1000 m range
        (float x, float y, float z) = ScoutDroneRules.Leash(1200f, 1000f, 0f, 1f, 0f, 0.6f, 0.8f, 0f);

        x.Should().BeApproximately(0.6f, 0.0001f, "sideways is kept");
        y.Should().BeApproximately(0f, 0.0001f, "outward is dropped");
        z.Should().Be(0f);
    }

    [TestMethod]
    public void TheLeashLetsTheDroneComeBackAndLeavesTheRangeAlone()
    {
        ScoutDroneRules.Leash(1200f, 1000f, 0f, 1f, 0f, 0f, -1f, 0f).Should().Be((0f, -1f, 0f), "coming back is whole");
        ScoutDroneRules.Leash(900f, 1000f, 0f, 1f, 0f, 0f, 1f, 0f).Should().Be((0f, 1f, 0f), "inside the range nothing changes");
        ScoutDroneRules.Leash(1000f, 1000f, 0f, 1f, 0f, 0f, 1f, 0f).Should().Be((0f, 1f, 0f), "at the range exactly the drone is still free");
        ScoutDroneRules.Leash(1200f, 1000f, 0f, 1f, 0f, 0f, 0f, 0f).Should().Be((0f, 0f, 0f));
        ScoutDroneRules.IsPastRange(1000.1f, 1000f).Should().BeTrue();
        ScoutDroneRules.IsPastRange(1000f, 1000f).Should().BeFalse();
        ScoutDroneRules.IsPastRange(float.NaN, 1000f).Should().BeFalse();
    }

    [TestMethod]
    public void AFlightLastsItsLifetimeAndNeverLessThanASecond()
    {
        ScoutDroneRules.LifetimeMilliseconds(90f, 90f).Should().Be(90000L);
        ScoutDroneRules.LifetimeMilliseconds(0.2f, 90f).Should().Be(1000L, "a flight of less than a second is a second");
        ScoutDroneRules.LifetimeMilliseconds(float.NaN, 90f).Should().Be(90000L, "a lifetime that is no number is the default");
        ScoutDroneRules.LifetimeMilliseconds(-5f, 60f).Should().Be(60000L);
    }

    [TestMethod]
    public void TheCooldownIsNoneForZeroOrNonsense()
    {
        ScoutDroneRules.CooldownMilliseconds(60f).Should().Be(60000L);
        ScoutDroneRules.CooldownMilliseconds(0f).Should().Be(0L);
        ScoutDroneRules.CooldownMilliseconds(-1f).Should().Be(0L);
        ScoutDroneRules.CooldownMilliseconds(float.NaN).Should().Be(0L);
        ScoutDroneRules.CooldownMilliseconds(float.PositiveInfinity).Should().Be(0L);
    }

    [TestMethod]
    public void TheSecondsLeftNeverGoBelowZero()
    {
        ScoutDroneRules.SecondsLeft(10000L, 4000L).Should().BeApproximately(6f, 0.0001f);
        ScoutDroneRules.SecondsLeft(10000L, 10000L).Should().Be(0f);
        ScoutDroneRules.SecondsLeft(10000L, 12000L).Should().Be(0f);
    }

    [TestMethod]
    public void TheServerEndsAFlightOnlyPastItsTimeAndTheGrace()
    {
        long end = 100000L;
        ScoutDroneRules.IsOverdue(end, end).Should().BeFalse("the pilot's own client ends it on time");
        ScoutDroneRules.IsOverdue(end, end + ScoutDroneRules.SERVER_GRACE_MILLISECONDS).Should().BeFalse();
        ScoutDroneRules.IsOverdue(end, end + ScoutDroneRules.SERVER_GRACE_MILLISECONDS + 1).Should().BeTrue();
        ScoutDroneRules.IsOverdue(end, end - 50000L).Should().BeFalse();
    }

    [TestMethod]
    public void TheCountdownRoundsUpAndShowsZeroOnlyWhenTheTimeIsUp()
    {
        ScoutDroneRules.CountdownSeconds(89.2f).Should().Be(90);
        ScoutDroneRules.CountdownSeconds(0.1f).Should().Be(1);
        ScoutDroneRules.CountdownSeconds(0f).Should().Be(0);
        ScoutDroneRules.CountdownSeconds(-3f).Should().Be(0);
        ScoutDroneRules.CountdownSeconds(float.NaN).Should().Be(0);
    }

    [TestMethod]
    public void TheLaunchCostReadsAsAShareOfAFullCyclops()
    {
        ScoutDroneRules.LaunchPercent(50f, 1200f).Should().Be(4, "6 power cells hold 1200: 4.2 %");
        ScoutDroneRules.LaunchPercent(54f, 1200f).Should().Be(5, "4.5 % rounds up");
        ScoutDroneRules.LaunchPercent(50f, 6000f).Should().Be(1, "6 ion cells: below 1 % still reads 1 %");
        ScoutDroneRules.LaunchPercent(0f, 1200f).Should().Be(0);
        ScoutDroneRules.LaunchPercent(50f, 0f).Should().Be(-1);
        ScoutDroneRules.LaunchPercent(float.NaN, 1200f).Should().Be(0);
    }

    [TestMethod]
    public void ALaunchNeedsTheWholeCostInTheCellsUnlessPowerIsFree()
    {
        ScoutDroneRules.CanPayLaunch(50f, 49.9f, true).Should().BeFalse();
        ScoutDroneRules.CanPayLaunch(50f, 50f, true).Should().BeTrue();
        ScoutDroneRules.CanPayLaunch(50f, 0f, false).Should().BeTrue("creative mode");
        ScoutDroneRules.CanPayLaunch(0f, 0f, true).Should().BeTrue();
        ScoutDroneRules.CanPayLaunch(50f, float.NaN, true).Should().BeFalse();
    }

    [TestMethod]
    public void TheWaitsAreInTheRightOrder()
    {
        (ScoutDroneRules.PAY_TIMEOUT_MILLISECONDS / 1000f).Should().BeLessThan(ScoutDroneRules.REQUEST_TIMEOUT_SECONDS, "the server gives a payment up before the client gives its request up, so the client hears why");
        ScoutDroneRules.POSE_INTERVAL_SECONDS.Should().BeLessThan(ScoutDroneRules.POSE_RESEND_SECONDS);
        ScoutDroneRules.WARNING_SECONDS.Should().BeLessThan(VehicleUpgradeSettingsRules.MIN_DRONE_LIFETIME_SECONDS, "the warning comes after the drone was launched, even with the shortest lifetime");
    }
}
