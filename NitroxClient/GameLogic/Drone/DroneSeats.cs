using System;
using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.VehicleUpgrades;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Drone;

/// <summary>
/// The Scout Drones of the Cyclopses as this client knows them from the server (<see cref="CyclopsDroneSeat" />): who flies the drone of which Cyclops and until when, how long each Cyclops still waits for its next
/// launch, and this client's own launch request. The table is for display (the terminal's screen) and for the drone copies (<c>DroneBay</c> spawns and removes them by what it says): a click on the launch bubble always
/// asks the server, so that a stale table can never keep a player from a launch. Times are kept on this client's own clock (<see cref="Time.unscaledTime" />) from the seconds the server sends. On the client that
/// simulates a Cyclops this also pays the launches (<see cref="CyclopsDroneSeatMessage.Pay" />), because only that client changes the Cyclops' energy. Reset when the session ends.
/// </summary>
public static class DroneSeats
{
    public readonly record struct Seat(SessionId Session, string Name, float EndsAt);

    private static readonly Dictionary<NitroxId, Seat> byCyclops = [];
    /// <summary>The wait of a Cyclops for its next launch: until <see cref="Until" /> on this client's clock, or frozen (no power) with <see cref="FrozenLeft" /> seconds to go.</summary>
    private readonly record struct Wait(float Until, bool Frozen, float FrozenLeft);

    private static readonly Dictionary<NitroxId, Wait> cooldownUntil = [];

    /// <summary>What this client last told the server of the power of the Cyclopses it simulates, and when.</summary>
    private static readonly Dictionary<NitroxId, (bool Powered, float At)> reportedPower = [];

    /// <summary>A report of the power is sent again after this long even if nothing changed (the server may have restarted, or the simulator changed).</summary>
    private const float POWER_RESEND_SECONDS = 10f;

    /// <summary>A report of the power is not sent more often than this, so that power that hovers at the cost does not flood the server.</summary>
    private const float POWER_MIN_INTERVAL_SECONDS = 1f;
    private static bool subscribed;
    private static NitroxId pendingCyclopsId;
    private static float pendingSince;

    /// <summary>A drone was launched (this client's or another player's): the server says who flies it and for how long.</summary>
    public static event Action<CyclopsDroneSeat> Launched;

    /// <summary>The server refused the launch that this client asked for (<see cref="CyclopsDroneSeat.Reason" /> says why).</summary>
    public static event Action<CyclopsDroneSeat> Denied;

    /// <summary>The server ended a drone (this client's or another player's).</summary>
    public static event Action<CyclopsDroneSeat> Released;

    public static void Subscribe()
    {
        if (subscribed)
        {
            return;
        }
        subscribed = true;
        Multiplayer.OnAfterMultiplayerEnd += Reset;
    }

    /// <summary>The session ended: no drone and no cooldown go on into the next one.</summary>
    public static void Reset()
    {
        byCyclops.Clear();
        cooldownUntil.Clear();
        reportedPower.Clear();
        pendingCyclopsId = null;
    }

    public static SessionId LocalSession => NitroxServiceLocator.LocateService<IMultiplayerSession>().Reservation.SessionId;

    public static bool TryGetOperator(NitroxId cyclopsId, out Seat seat)
    {
        seat = default;
        return cyclopsId != null && byCyclops.TryGetValue(cyclopsId, out seat);
    }

    /// <summary>The server says that this client flies the drone of that Cyclops.</summary>
    public static bool IsMine(NitroxId cyclopsId)
    {
        return TryGetOperator(cyclopsId, out Seat seat) && seat.Session == LocalSession;
    }

    /// <summary>Somebody else flies it (as far as this client knows).</summary>
    public static bool IsTakenByOther(NitroxId cyclopsId)
    {
        return TryGetOperator(cyclopsId, out Seat seat) && seat.Session != LocalSession;
    }

    /// <summary>Seconds the drone of that Cyclops has left (0 when none flies).</summary>
    public static float SecondsLeft(NitroxId cyclopsId)
    {
        return TryGetOperator(cyclopsId, out Seat seat) ? Mathf.Max(0f, seat.EndsAt - Time.unscaledTime) : 0f;
    }

    /// <summary>Seconds that Cyclops still waits for its next launch (0 when it may launch).</summary>
    public static float CooldownLeft(NitroxId cyclopsId)
    {
        if (cyclopsId == null || !cooldownUntil.TryGetValue(cyclopsId, out Wait wait))
        {
            return 0f;
        }
        return wait.Frozen ? wait.FrozenLeft : Mathf.Max(0f, wait.Until - Time.unscaledTime);
    }

    /// <summary>Whether the wait of that Cyclops is frozen because it has not the power of a launch (the server says so).</summary>
    public static bool IsCooldownFrozen(NitroxId cyclopsId)
    {
        return cyclopsId != null && cooldownUntil.TryGetValue(cyclopsId, out Wait wait) && wait.Frozen && wait.FrozenLeft > 0f;
    }

    /// <summary>
    /// On the client that simulates the Cyclops: tells the server whether its cells hold the power of a launch, when that changes (and now and then again), so that the server freezes the wait for the next launch
    /// while they do not. Called with every refresh of the bay; a client that does not simulate the Cyclops says nothing.
    /// </summary>
    public static void ReportPower(NitroxId cyclopsId, SubRoot cyclops)
    {
        if (cyclopsId == null || !cyclops || !VehicleUpgradeSettings.Received)
        {
            return;
        }
        if (!NitroxServiceLocator.LocateService<SimulationOwnership>().HasAnyLockType(cyclopsId))
        {
            // another client simulates it: when this one simulates it again, it reports at once
            reportedPower.Remove(cyclopsId);
            return;
        }
        PowerRelay relay = cyclops.powerRelay;
        bool powered = ScoutDroneRules.CanPayLaunch(VehicleUpgradeSettings.DroneLaunchEnergy, relay ? relay.GetPower() : 0f, GameModeUtils.RequiresPower());
        float now = Time.unscaledTime;
        bool reported = reportedPower.TryGetValue(cyclopsId, out (bool Powered, float At) last);
        if (reported)
        {
            float since = now - last.At;
            if ((last.Powered == powered && since < POWER_RESEND_SECONDS) || since < POWER_MIN_INTERVAL_SECONDS)
            {
                return;
            }
        }
        if (!reported || last.Powered != powered)
        {
            Log.Info($"[VehicleUpgrades] scout drone: Cyclops {cyclopsId} {(powered ? "has" : "has not")} the power of a launch ({(relay ? relay.GetPower() : 0f):F0} of {(relay ? relay.GetMaxPower() : 0f):F0}); told the server");
        }
        reportedPower[cyclopsId] = (powered, now);
        Subscribe();
        NitroxServiceLocator.LocateService<IPacketSender>().Send(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Power, cyclopsId, default, string.Empty,
                                                                                      powered ? CyclopsDroneSeatReason.None : CyclopsDroneSeatReason.NoPower));
    }

    public static bool HasPending(NitroxId cyclopsId)
    {
        return pendingCyclopsId != null && pendingCyclopsId.Equals(cyclopsId) && Time.unscaledTime - pendingSince <= ScoutDroneRules.REQUEST_TIMEOUT_SECONDS;
    }

    /// <summary>The player pressed the launch bubble: ask the server. A stale table is not consulted.</summary>
    public static void Request(NitroxId cyclopsId)
    {
        Subscribe();
        pendingCyclopsId = cyclopsId;
        pendingSince = Time.unscaledTime;
        NitroxServiceLocator.LocateService<IPacketSender>().Send(CyclopsDroneSeat.Take(cyclopsId));
    }

    /// <summary>The request was not answered in time or the player does not want the drone any more.</summary>
    public static void CancelPending(NitroxId cyclopsId)
    {
        if (pendingCyclopsId != null && pendingCyclopsId.Equals(cyclopsId))
        {
            pendingCyclopsId = null;
        }
    }

    /// <summary>The pilot's drone ends (they left the console, or its time is up): tell the server (the table follows the server's answer).</summary>
    public static void Leave(NitroxId cyclopsId, CyclopsDroneSeatReason reason = CyclopsDroneSeatReason.Left)
    {
        if (cyclopsId != null)
        {
            NitroxServiceLocator.LocateService<IPacketSender>().Send(CyclopsDroneSeat.Leave(cyclopsId, reason));
        }
    }

    public static void OnPacket(CyclopsDroneSeat packet)
    {
        Subscribe();
        if (packet.CyclopsId == null)
        {
            return;
        }
        bool mine = packet.SessionId == LocalSession;
        switch (packet.Message)
        {
            case CyclopsDroneSeatMessage.Seated:
                Log.Info($"[VehicleUpgrades] scout drone: {packet.PlayerName} launched the drone of Cyclops {packet.CyclopsId}, {packet.Seconds:F0} s{(mine ? " (this client)" : string.Empty)}");
                byCyclops[packet.CyclopsId] = new Seat(packet.SessionId, packet.PlayerName ?? string.Empty, Time.unscaledTime + packet.Seconds);
                cooldownUntil.Remove(packet.CyclopsId);
                if (mine)
                {
                    pendingCyclopsId = null;
                }
                Launched?.Invoke(packet);
                break;
            case CyclopsDroneSeatMessage.Released:
                Log.Info($"[VehicleUpgrades] scout drone: the drone of {packet.PlayerName} on Cyclops {packet.CyclopsId} ended: {packet.Reason}; next launch in {packet.Seconds:F0} s{(mine ? " (this client)" : string.Empty)}");
                if (byCyclops.TryGetValue(packet.CyclopsId, out Seat seat) && seat.Session == packet.SessionId)
                {
                    byCyclops.Remove(packet.CyclopsId);
                }
                SetCooldown(packet.CyclopsId, packet.Seconds);
                Released?.Invoke(packet);
                break;
            case CyclopsDroneSeatMessage.Cooldown:
                bool frozen = packet.Reason == CyclopsDroneSeatReason.NoPower;
                Log.Info($"[VehicleUpgrades] scout drone: the wait of Cyclops {packet.CyclopsId} {(frozen ? "is frozen (no power)" : "runs")}, {packet.Seconds:F0} s left");
                SetCooldown(packet.CyclopsId, packet.Seconds, frozen);
                break;
            case CyclopsDroneSeatMessage.Denied:
                Log.Info($"[VehicleUpgrades] scout drone: the server refused the launch on Cyclops {packet.CyclopsId}: {packet.Reason}{(packet.Reason == CyclopsDroneSeatReason.Occupied ? $" ({packet.PlayerName} flies it)" : string.Empty)}{(packet.Reason == CyclopsDroneSeatReason.Cooldown ? $" ({packet.Seconds:F0} s left)" : string.Empty)}");
                if (packet.Reason == CyclopsDroneSeatReason.Cooldown)
                {
                    SetCooldown(packet.CyclopsId, packet.Seconds);
                }
                if (pendingCyclopsId != null && pendingCyclopsId.Equals(packet.CyclopsId))
                {
                    pendingCyclopsId = null;
                    Denied?.Invoke(packet);
                }
                break;
            case CyclopsDroneSeatMessage.Pay:
                Pay(packet);
                break;
        }
    }

    private static void SetCooldown(NitroxId cyclopsId, float seconds, bool frozen = false)
    {
        if (seconds > 0f)
        {
            cooldownUntil[cyclopsId] = frozen ? new Wait(0f, true, seconds) : new Wait(Time.unscaledTime + seconds, false, 0f);
        }
        else
        {
            cooldownUntil.Remove(cyclopsId);
        }
    }

    /// <summary>This client simulates the Cyclops: the server asks it to pay the launch of a drone (as the gunner's shots are paid). The answer goes back to the server, which tells the pilot.</summary>
    private static void Pay(CyclopsDroneSeat ask)
    {
        CyclopsDroneSeatReason failure = CyclopsDroneSeatReason.Unavailable;
        float usedPercent = -1f;
        float leftPercent = -1f;
        if (NitroxEntity.TryGetObjectFrom(ask.CyclopsId, out GameObject cyclopsObject) && cyclopsObject.TryGetComponent(out SubRoot cyclops))
        {
            PowerRelay relay = cyclops.powerRelay;
            float before = relay ? relay.GetPower() : 0f;
            failure = Check(cyclops, ask);
            if (failure == CyclopsDroneSeatReason.None && relay && relay.GetMaxPower() > 0f)
            {
                float max = relay.GetMaxPower();
                usedPercent = 100f * Mathf.Max(0f, before - relay.GetPower()) / max;
                leftPercent = 100f * relay.GetPower() / max;
            }
        }
        else
        {
            Log.Info($"[VehicleUpgrades] scout drone: asked to pay a launch of Cyclops {ask.CyclopsId} that this client cannot find");
        }
        NitroxServiceLocator.LocateService<IPacketSender>().Send(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Paid, ask.CyclopsId, ask.SessionId, string.Empty, failure, 0f, usedPercent, leftPercent));
    }

    private static CyclopsDroneSeatReason Check(SubRoot cyclops, CyclopsDroneSeat ask)
    {
        if (!VehicleUpgradeSettings.Enabled || !VehicleUpgradeSettings.Received || cyclops.subDestroyed)
        {
            return CyclopsDroneSeatReason.Unavailable;
        }
        if (!DroneStation.HasModule(cyclops))
        {
            return CyclopsDroneSeatReason.NoModule;
        }
        float cost = Mathf.Max(0f, VehicleUpgradeSettings.DroneLaunchEnergy);
        // Creative mode needs no power: the game changes nothing then and calls every drain paid
        bool free = cost <= 0f || !GameModeUtils.RequiresPower();
        if (!free)
        {
            PowerRelay relay = cyclops.powerRelay;
            // A drain of more than there is takes what is left and fails: look first
            if (!relay || relay.GetPower() < cost || !PowerSystem.ConsumeEnergy(relay, cost, out _))
            {
                Log.Info($"[VehicleUpgrades] scout drone: Cyclops {ask.CyclopsId} has not the {cost:F0} energy for the launch of {ask.PlayerName} ({(relay ? relay.GetPower() : 0f):F0} left)");
                return CyclopsDroneSeatReason.NoPower;
            }
        }
        Log.Info($"[VehicleUpgrades] scout drone: paid {cost:F0} energy for the launch of {ask.PlayerName} on Cyclops {ask.CyclopsId}{(free ? " (free: creative mode or no cost)" : string.Empty)}");
        return CyclopsDroneSeatReason.None;
    }

    /// <summary>What the pilot reads when their drone is launched: "Used 4% Cyclops energy, 37% left" (null when the payer did not say, as for a player who joins while a drone flies).</summary>
    public static string LaunchCostMessage(CyclopsDroneSeat packet)
    {
        if (packet.PowerUsedPercent < 0f || packet.PowerLeftPercent < 0f)
        {
            return null;
        }
        int used = packet.PowerUsedPercent > 0f ? Mathf.Max(1, Mathf.RoundToInt(packet.PowerUsedPercent)) : 0;
        return string.Format(Language.main.Get("Nitrox_DroneLaunchCost"), used, Mathf.RoundToInt(packet.PowerLeftPercent));
    }

    /// <summary>What the player reads when a launch is refused.</summary>
    public static string DeniedText(CyclopsDroneSeat packet)
    {
        return packet.Reason switch
        {
            CyclopsDroneSeatReason.Occupied => string.IsNullOrEmpty(packet.PlayerName) ? "Somebody is flying the Scout Drone" : $"{packet.PlayerName} is flying the Scout Drone",
            CyclopsDroneSeatReason.SeatedElsewhere => "You are flying the Scout Drone of another Cyclops",
            CyclopsDroneSeatReason.NotAboard => "You have to be aboard the Cyclops",
            CyclopsDroneSeatReason.Cooldown => $"The next Scout Drone is ready in {Mathf.CeilToInt(packet.Seconds)} s",
            CyclopsDroneSeatReason.NoPower => packet.Seconds > 0f ? $"The Cyclops has too little power for a Scout Drone; the wait of {Mathf.CeilToInt(packet.Seconds)} s goes on when it has" : "The Cyclops has too little power for a Scout Drone",
            CyclopsDroneSeatReason.NoModule => "The Cyclops has no Cyclops Drone Bay",
            CyclopsDroneSeatReason.NoSimulator => "Nobody is running the Cyclops: no drone can be launched",
            CyclopsDroneSeatReason.Busy => "The Scout Drone is being launched",
            CyclopsDroneSeatReason.NoAnswer => "The Cyclops did not answer: no drone",
            _ => "The drone bay is not available"
        };
    }

    /// <summary>What the pilot reads when the server ended their drone.</summary>
    public static string ReleasedText(CyclopsDroneSeat packet)
    {
        return packet.Reason switch
        {
            CyclopsDroneSeatReason.CyclopsDestroyed => "The Cyclops is destroyed: signal lost",
            CyclopsDroneSeatReason.LeftCyclops => "You left the Cyclops: signal lost",
            CyclopsDroneSeatReason.Died => "Signal lost",
            CyclopsDroneSeatReason.TimeUp => "Scout Drone: signal lost",
            _ => string.Empty
        };
    }
}
