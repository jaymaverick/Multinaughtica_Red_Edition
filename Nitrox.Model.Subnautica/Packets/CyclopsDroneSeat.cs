using System;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>What a <see cref="CyclopsDroneSeat" /> says.</summary>
public enum CyclopsDroneSeatMessage : byte
{
    /// <summary>Not a message: the value of a field that was never filled in or a garbled packet. The server drops it.</summary>
    Unknown = 0,

    /// <summary>Client to server: launch a drone from the console of this Cyclops (the launch is the seat: the player who launches flies it).</summary>
    Take = 1,

    /// <summary>Client to server: I leave the console; the drone self-destructs (<see cref="CyclopsDroneSeat.Reason" /> may say <see cref="CyclopsDroneSeatReason.TimeUp" />).</summary>
    Leave = 2,

    /// <summary>
    /// Server to everybody (the pilot included): this player launched a drone and flies it for <see cref="CyclopsDroneSeat.Seconds" /> more seconds. Also what a player who joins is told, once for each drone that
    /// flies.
    /// </summary>
    Seated = 3,

    /// <summary>Server to everybody (the pilot included): the drone of this player is gone; <see cref="CyclopsDroneSeat.Reason" /> says why and <see cref="CyclopsDroneSeat.Seconds" /> is the cooldown that starts.</summary>
    Released = 4,

    /// <summary>
    /// Server to the player who asked: no launch; <see cref="CyclopsDroneSeat.Reason" /> says why, for <see cref="CyclopsDroneSeatReason.Occupied" /> the session and the name are the pilot's, and for
    /// <see cref="CyclopsDroneSeatReason.Cooldown" /> <see cref="CyclopsDroneSeat.Seconds" /> is what is left of it.
    /// </summary>
    Denied = 5,

    /// <summary>Server to the player whose client simulates the Cyclops: pay the launch of <see cref="CyclopsDroneSeat.SessionId" /> and answer with <see cref="Paid" />.</summary>
    Pay = 6,

    /// <summary>The simulator to the server: the answer to <see cref="Pay" />; <see cref="CyclopsDroneSeatReason.None" /> means paid.</summary>
    Paid = 7,

    /// <summary>
    /// Server to a player who joins, and to everybody when the wait stops or goes on: the console of this Cyclops waits <see cref="CyclopsDroneSeat.Seconds" /> more seconds before the next launch.
    /// <see cref="CyclopsDroneSeat.Reason" /> is <see cref="CyclopsDroneSeatReason.NoPower" /> while the wait is frozen (the Cyclops has not the power of a launch), else <see cref="CyclopsDroneSeatReason.Cooldown" />.
    /// </summary>
    Cooldown = 8,

    /// <summary>
    /// The simulator to the server: whether the Cyclops' cells hold the power of a launch now (<see cref="CyclopsDroneSeatReason.None" />) or not (<see cref="CyclopsDroneSeatReason.NoPower" />). Sent when it
    /// changes; the wait for the next launch is frozen while there is no power. Only the client that simulates the Cyclops is heard.
    /// </summary>
    Power = 9
}

/// <summary>Why a flight ended or a launch was refused.</summary>
public enum CyclopsDroneSeatReason : byte
{
    None = 0,

    // for Released
    Left = 1,
    LeftCyclops = 2,
    Died = 3,
    Disconnected = 4,
    CyclopsDestroyed = 5,

    // for Denied
    Unavailable = 6,
    NotAboard = 7,
    Occupied = 8,
    SeatedElsewhere = 9,

    // 10 was "the drone of the bay was destroyed" (the drone was an item then); not used

    // for Released
    /// <summary>The drone's time ran out: it self-destructed.</summary>
    TimeUp = 11,

    // for Denied (and, from the simulator, Paid)
    /// <summary>The last drone of this Cyclops ended a moment ago: the next launch waits for <see cref="CyclopsDroneSeat.Seconds" />.</summary>
    Cooldown = 12,

    /// <summary>The Cyclops has not the energy that a launch costs.</summary>
    NoPower = 13,

    /// <summary>The Cyclops has no Drone Bay module (checked by the simulator, which can see the upgrade console).</summary>
    NoModule = 14,

    /// <summary>Nobody simulates the Cyclops, so nobody can pay for the launch.</summary>
    NoSimulator = 15,

    /// <summary>Another player's launch of this Cyclops is being paid right now.</summary>
    Busy = 16,

    /// <summary>The simulator did not answer in time.</summary>
    NoAnswer = 17
}

/// <summary>
/// The Scout Drone of a Cyclops (docs/coop/VEHICLE_UPGRADES.md, feature group 3, station 4): a player at the console asks to launch one (<see cref="CyclopsDroneSeatMessage.Take" />); the server checks the seat and the
/// cooldown and asks the player whose client simulates the Cyclops to pay the energy (<see cref="CyclopsDroneSeatMessage.Pay" />, <see cref="CyclopsDroneSeatMessage.Paid" />), because only that client changes the
/// Cyclops' energy; then it tells everybody that the drone flies (<see cref="CyclopsDroneSeatMessage.Seated" />, with its time). One drone per Cyclops; it ends when the pilot leaves the console, when its time runs out,
/// when the pilot leaves the Cyclops, dies or disconnects, or when the Cyclops is destroyed (<see cref="CyclopsDroneSeatMessage.Released" />, with the cooldown). The player's session and name are the server's own (taken
/// from the connection), whatever a client wrote in them. Not saved with the world.
/// </summary>
[Serializable]
public class CyclopsDroneSeat : Packet
{
    public CyclopsDroneSeatMessage Message { get; }

    public NitroxId CyclopsId { get; }

    /// <summary>The pilot. A client leaves it empty in a request; the server fills it in (and names the pilot in a <see cref="CyclopsDroneSeatMessage.Pay" />, which the simulator echoes).</summary>
    public SessionId SessionId { get; }

    /// <summary>The pilot's name, as the server knows it (empty in a request).</summary>
    public string PlayerName { get; }

    public CyclopsDroneSeatReason Reason { get; }

    /// <summary>Seconds: the time the drone has left (<see cref="CyclopsDroneSeatMessage.Seated" />), or the cooldown (<see cref="CyclopsDroneSeatMessage.Released" />, <see cref="CyclopsDroneSeatMessage.Cooldown" />, a denial for the cooldown).</summary>
    public float Seconds { get; }

    /// <summary>The share of a full Cyclops that the launch used, percent (<see cref="CyclopsDroneSeatMessage.Paid" />, and passed on in the <see cref="CyclopsDroneSeatMessage.Seated" /> of a launch); -1: not known.</summary>
    public float PowerUsedPercent { get; }

    /// <summary>The share of a full Cyclops left after the launch, percent (as <see cref="PowerUsedPercent" />); -1: not known.</summary>
    public float PowerLeftPercent { get; }

    public CyclopsDroneSeat(CyclopsDroneSeatMessage message, NitroxId cyclopsId, SessionId sessionId, string playerName, CyclopsDroneSeatReason reason, float seconds = 0f, float powerUsedPercent = -1f,
                            float powerLeftPercent = -1f)
    {
        PowerUsedPercent = Percent(powerUsedPercent);
        PowerLeftPercent = Percent(powerLeftPercent);
        Message = message;
        CyclopsId = cyclopsId;
        SessionId = sessionId;
        PlayerName = playerName ?? string.Empty;
        Reason = reason;
        Seconds = float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f ? 0f : seconds;
    }

    private static float Percent(float value) => float.IsNaN(value) || float.IsInfinity(value) || value < 0f ? -1f : Math.Min(100f, value);

    public static CyclopsDroneSeat Take(NitroxId cyclopsId) => new(CyclopsDroneSeatMessage.Take, cyclopsId, default, string.Empty, CyclopsDroneSeatReason.None);

    public static CyclopsDroneSeat Leave(NitroxId cyclopsId, CyclopsDroneSeatReason reason = CyclopsDroneSeatReason.Left) => new(CyclopsDroneSeatMessage.Leave, cyclopsId, default, string.Empty, reason);
}
