using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     The lights of each Seamoth as the server last told this client (the metadata of the vehicle), or as this client last sent them while it held the vehicle.
/// </summary>
/// <remarks>
///     Only the client that holds a vehicle (its pilot) may change its lights: a change on any other client that does not come from the server is not sent, and the copy is put back to this state.
///     2026-12-13: a joining player saw a parked Seamoth's lights turn on once the join was done, although the server had them off.
/// </remarks>
public static class VehicleLightsState
{
    private static readonly Dictionary<NitroxId, bool> lightsOnById = [];

    /// <summary>Remembers the lights of a vehicle. Returns true if this is news (the first state known, or a different one).</summary>
    public static bool Remember(NitroxId id, bool lightsOn)
    {
        bool news = !lightsOnById.TryGetValue(id, out bool known) || known != lightsOn;
        lightsOnById[id] = lightsOn;
        return news;
    }

    public static bool TryGet(NitroxId id, out bool lightsOn) => lightsOnById.TryGetValue(id, out lightsOn);

    /// <summary>
    ///     What a change of the lights on this client should do: be sent (this client holds the vehicle), be put back to what the server has (it does not, and the server's state is known), or
    ///     neither (the server's state is not known yet, or the change is the server's own).
    /// </summary>
    /// <param name="byPowerOn">
    ///     The game switched the lights on because the vehicle got power (its battery is put in when it spawns, ToggleLights.OnPoweredChanged). That is no switch of the pilot: it is never
    ///     sent, even by the holder, and the lights go back to what the server has. 2026-12-22: a docked Seamoth came into every game with its lights on.
    /// </param>
    public static LightsChange Decide(NitroxId id, bool lightsOn, bool fromServer, bool holdsVehicle, bool byPowerOn = false)
    {
        if (fromServer)
        {
            return LightsChange.FromServer;
        }
        if (holdsVehicle && !byPowerOn)
        {
            return LightsChange.Send;
        }
        if (TryGet(id, out bool known) && known != lightsOn)
        {
            return LightsChange.PutBack;
        }
        return LightsChange.Ignore;
    }

    /// <summary>A new session: nothing of the old one is kept.</summary>
    public static void Clear() => lightsOnById.Clear();

    public enum LightsChange
    {
        /// <summary>The server's state is being applied: nothing to do.</summary>
        FromServer,
        /// <summary>This client holds the vehicle: the change is sent to the server and the others.</summary>
        Send,
        /// <summary>A copy changed on its own: it is put back to the server's state, nothing is sent.</summary>
        PutBack,
        /// <summary>A copy changed on its own, but to the server's state already (or the server's state is not known): nothing is sent.</summary>
        Ignore
    }
}
