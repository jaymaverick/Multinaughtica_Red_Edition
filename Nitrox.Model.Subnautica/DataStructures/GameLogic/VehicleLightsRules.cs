using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
///     Every game starts with the lights of the Seamoths off. 2026-12-22: a Seamoth docked in a moonpool came into a game with its lights on, shining through the walls of the moonpool;
///     the pilot switches them on again when needed.
/// </summary>
public static class VehicleLightsRules
{
    /// <summary>Turns the lights of every Seamoth off (only the lights: health, name and colours stay). Returns how many were on.</summary>
    public static int TurnSeamothLightsOff(IEnumerable<Entity> entities)
    {
        int turnedOff = 0;
        foreach (Entity entity in entities)
        {
            if (entity.Metadata is SeamothMetadata { LightsOn: true } seamoth)
            {
                entity.Metadata = WithLightsOff(seamoth);
                turnedOff++;
            }
        }
        return turnedOff;
    }

    public static SeamothMetadata WithLightsOff(SeamothMetadata seamoth) => new(false, seamoth.Health, seamoth.InPrecursor, seamoth.Name, seamoth.Colors);
}
