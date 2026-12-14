namespace NitroxClient.GameLogic;

/// <summary>Which creatures can never take health from a vehicle (a Biter going for a player on a Seamoth's rider bar destroyed the Seamoth).</summary>
[TestClass]
public class SmallCreatureVehicleRulesTest
{
    [TestMethod]
    [DataRow(TechType.Biter)]
    [DataRow(TechType.Bleeder)]
    [DataRow(TechType.Blighter)]
    public void TheSmallBitersCannotHurtVehicles(TechType tech)
    {
        SmallCreatureVehicleRules.CannotHurtVehicles(tech).Should().BeTrue();
    }

    [TestMethod]
    [DataRow(TechType.ReaperLeviathan)]
    [DataRow(TechType.SeaDragon)]
    [DataRow(TechType.BoneShark)]
    [DataRow(TechType.Stalker)]
    [DataRow(TechType.Sandshark)]
    [DataRow(TechType.Shocker)]
    [DataRow(TechType.Crash)]
    [DataRow(TechType.CrabSquid)]
    [DataRow(TechType.None)]
    public void TheOtherCreaturesKeepTheirVehicleDamage(TechType tech)
    {
        SmallCreatureVehicleRules.CannotHurtVehicles(tech).Should().BeFalse();
    }
}
