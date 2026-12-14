namespace NitroxClient.GameLogic;

/// <summary>
/// The small biting fish that never hurt a vehicle in single player (Biter, Bleeder, Blighter: they bump into a Seamoth or a Prawn Suit with a "tap" and nothing else). In co-op a rider on a
/// Seamoth's rider bar is a target that hangs on the outside of the hull: the fish goes for the player, the player is protected like an occupant, and the fish's bites and bumps land on
/// the Seamoth instead, through the paths that relay a creature's hit on a vehicle to the vehicle's simulating player. Such a hit is dropped wherever it shows up
/// (<c>LiveMixin_TakeDamage_Patch</c>). Pure, so that the list is tested.
/// </summary>
public static class SmallCreatureVehicleRules
{
    /// <summary>True for a creature whose hits must never take health from a vehicle.</summary>
    public static bool CannotHurtVehicles(TechType tech)
    {
        switch (tech)
        {
            case TechType.Biter:
            case TechType.Bleeder:
            case TechType.Blighter:
                return true;
            default:
                return false;
        }
    }
}
