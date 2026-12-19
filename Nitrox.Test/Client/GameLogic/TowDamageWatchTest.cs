using NitroxClient.GameLogic.VehicleUpgrades;
using static NitroxClient.GameLogic.VehicleUpgrades.TowDamageWatch;

namespace NitroxClient.GameLogic;

/// <summary>
///     When the players aboard a tower hear that the towed vehicle takes damage: the first hit, then quiet for a while, and once each at half and at a quarter of the hull.
/// </summary>
[TestClass]
public class TowDamageWatchTest
{
    [TestMethod]
    public void TheFirstReadingAnnouncesNothing()
    {
        TowDamageWatch watch = new();
        watch.Update(0.3f, 0f).Should().Be(TowDamageAlert.None);
        watch.Update(0.3f, 1f).Should().Be(TowDamageAlert.None);
    }

    [TestMethod]
    public void AHitIsAnnouncedThenQuietForTheCooldown()
    {
        TowDamageWatch watch = new();
        watch.Update(1f, 0f);
        watch.Update(0.95f, 1f).Should().Be(TowDamageAlert.Hit);
        watch.Update(0.9f, 2f).Should().Be(TowDamageAlert.None);
        watch.Update(0.85f, 1f + HIT_COOLDOWN_SECONDS - 0.1f).Should().Be(TowDamageAlert.None);
        watch.Update(0.8f, 1f + HIT_COOLDOWN_SECONDS).Should().Be(TowDamageAlert.Hit);
    }

    [TestMethod]
    public void NoLossNoAlert()
    {
        TowDamageWatch watch = new();
        watch.Update(0.8f, 0f);
        watch.Update(0.8f, 100f).Should().Be(TowDamageAlert.None);
        watch.Update(0.9f, 200f).Should().Be(TowDamageAlert.None);
        watch.Update(0.9f - MIN_LOSS / 2f, 300f).Should().Be(TowDamageAlert.None);
    }

    [TestMethod]
    public void TheMarksAreAnnouncedEvenDuringTheCooldown()
    {
        TowDamageWatch watch = new();
        watch.Update(1f, 0f);
        watch.Update(0.6f, 1f).Should().Be(TowDamageAlert.Hit);
        watch.Update(0.5f, 2f).Should().Be(TowDamageAlert.Half);
        watch.Update(0.4f, 3f).Should().Be(TowDamageAlert.None);
        watch.Update(0.25f, 4f).Should().Be(TowDamageAlert.Quarter);
        watch.Update(0.1f, 5f).Should().Be(TowDamageAlert.None);
    }

    [TestMethod]
    public void ABigHitPastBothMarksSaysTheQuarterOnly()
    {
        TowDamageWatch watch = new();
        watch.Update(0.9f, 0f);
        watch.Update(0.2f, 1f).Should().Be(TowDamageAlert.Quarter);
        watch.Update(0.15f, 2f).Should().Be(TowDamageAlert.None);
    }

    [TestMethod]
    public void AVehicleHookedBelowAMarkIsNotToldAboutItAgain()
    {
        TowDamageWatch watch = new();
        watch.Update(0.4f, 0f);
        watch.Update(0.35f, 1f).Should().Be(TowDamageAlert.Hit);
        watch.Update(0.25f, 2f).Should().Be(TowDamageAlert.Quarter);
    }

    [TestMethod]
    public void ARepairAboveAMarkArmsItAgain()
    {
        TowDamageWatch watch = new();
        watch.Update(1f, 0f);
        watch.Update(0.45f, 1f).Should().Be(TowDamageAlert.Half);
        watch.Update(HALF + REARM_MARGIN / 2f, 2f).Should().Be(TowDamageAlert.None);
        watch.Update(0.45f, 3f).Should().Be(TowDamageAlert.None);
        watch.Update(0.9f, 4f).Should().Be(TowDamageAlert.None);
        watch.Update(0.5f, 5f).Should().Be(TowDamageAlert.Half);
    }

    [TestMethod]
    public void TheTextNamesTheTowedVehicle()
    {
        Text(TowDamageAlert.Hit, "MERMAID").Should().Be("Tow hook: the towed MERMAID is taking damage!");
        Text(TowDamageAlert.Half, "MERMAID").Should().Contain("50%");
        Text(TowDamageAlert.Quarter, null).Should().Be("Tow hook: the towed vehicle is at 25% hull!");
        Text(TowDamageAlert.None, "MERMAID").Should().BeNull();
    }

    [TestMethod]
    public void ThePercentIsWholeAndNeverZeroWhileAlive()
    {
        Percent(200f, 200f).Should().Be(100);
        Percent(100f, 200f).Should().Be(50);
        Percent(0.5f, 200f).Should().Be(1);
        Percent(0f, 200f).Should().Be(0);
        Percent(250f, 200f).Should().Be(100);
        Percent(-5f, 200f).Should().Be(0);
        Percent(50f, 0f).Should().Be(0);
        Percent(49.9f, 100f).Should().Be(50);
    }
}
