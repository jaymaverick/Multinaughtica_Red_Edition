using System.Collections.Generic;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     The launches of the Scout Drone of a Cyclops (<see cref="CyclopsDroneSeat" />). A player aboard asks to launch (<see cref="CyclopsDroneSeatMessage.Take" />); the server checks that the Cyclops is live, that the
///     player is aboard, that nobody flies its drone and that its cooldown is over, and asks the player whose client simulates the Cyclops to pay the energy (<see cref="CyclopsDroneSeatMessage.Pay" />), because only
///     that client changes the Cyclops' energy (the gunner's shots are paid the same way). When the simulator answers that it paid (<see cref="CyclopsDroneSeatMessage.Paid" />) the server tells everybody that the drone
///     flies and for how long; when it could not pay, the pilot is told why. The pilot ends the flight (<see cref="CyclopsDroneSeatMessage.Leave" />: they left the console, or the time is up) and everybody is told,
///     with the cooldown that starts. A flight that nobody ends is ended by the server (<see cref="CyclopsDroneArbiter.SweepAsync" />). The server does not look at the Cyclops' modules (nothing on the server models a
///     Cyclops' upgrade console): the client offers the launch only with the module, and the simulator checks it when it pays.
/// </summary>
internal sealed class CyclopsDroneSeatProcessor(
    CyclopsDroneArbiter arbiter,
    SimulationOwnershipData simulationOwnershipData,
    EntityRegistry entityRegistry,
    IOptions<SubnauticaServerOptions> options,
    ILogger<CyclopsDroneSeatProcessor> logger) : IAuthPacketProcessor<CyclopsDroneSeat>
{
    private readonly CyclopsDroneArbiter arbiter = arbiter;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly IOptions<SubnauticaServerOptions> options = options;
    private readonly ILogger<CyclopsDroneSeatProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, CyclopsDroneSeat packet)
    {
        if (packet.CyclopsId == null)
        {
            return;
        }

        // Read once: the player may leave while this is being decided
        Player sender = context.Sender;
        SessionId session = sender.SessionId;
        string name = sender.Name;
        if (!session.IsPlayer)
        {
            return;
        }

        switch (packet.Message)
        {
            case CyclopsDroneSeatMessage.Take:
                await Take(context, packet, sender, session, name);
                break;
            case CyclopsDroneSeatMessage.Paid:
                await Paid(context, packet, session, name);
                break;
            case CyclopsDroneSeatMessage.Leave:
                IReadOnlyList<CyclopsDroneArbiter.Seat> ended = arbiter.Leave(packet.CyclopsId, session);
                if (ended.Count > 0)
                {
                    CyclopsDroneSeatReason reason = packet.Reason == CyclopsDroneSeatReason.TimeUp ? CyclopsDroneSeatReason.TimeUp : CyclopsDroneSeatReason.Left;
                    logger.ZLogInformation($"{name}'s scout drone of {packet.CyclopsId} ended ({reason}); the next launch waits {CyclopsDroneArbiter.CooldownSecondsOf(ended[0])} s");
                    await arbiter.BroadcastEndedAsync(ended, reason);
                }
                break;
            case CyclopsDroneSeatMessage.Power:
                await Power(context, packet, session, name);
                break;
            default:
                logger.ZLogWarning($"{name} sent a scout drone message of the kind {packet.Message}, which only the server may send; dropped");
                break;
        }
    }

    private async Task Take(AuthProcessorContext context, CyclopsDroneSeat packet, Player sender, SessionId session, string name)
    {
        if (!options.Value.VehicleUpgrades || !IsLiveCyclops(packet.CyclopsId))
        {
            await Deny(context, packet.CyclopsId, session, name, CyclopsDroneSeatReason.Unavailable);
            return;
        }
        // The server's idea of the sub root a player is in follows the client's (a SubRootChanged packet), so a player at the console is aboard
        if (!sender.IsOnline || !sender.SubRootId.HasValue || !sender.SubRootId.Value.Equals(packet.CyclopsId))
        {
            await Deny(context, packet.CyclopsId, session, name, CyclopsDroneSeatReason.NotAboard);
            return;
        }

        Player? simulator = simulationOwnershipData.GetPlayerForLock(packet.CyclopsId);
        if (simulator == null || !simulator.IsOnline)
        {
            await Deny(context, packet.CyclopsId, session, name, CyclopsDroneSeatReason.NoSimulator);
            return;
        }
        SessionId simulatorSession = simulator.SessionId;

        CyclopsDroneArbiter.SitResult result = arbiter.TrySit(packet.CyclopsId, session, name, out CyclopsDroneArbiter.Seat holder, out float cooldownLeft, simulatorSession);
        switch (result)
        {
            case CyclopsDroneArbiter.SitResult.Seated:
                if (!sender.IsOnline)
                {
                    // The player left while this was being decided (the session cleaner has run already and did not find the seat): no launch is left behind for a session that is gone
                    arbiter.Leave(packet.CyclopsId, session);
                    break;
                }
                logger.ZLogInformation($"{name} launches the scout drone of {packet.CyclopsId}; {simulator.Name} is asked to pay it");
                // Also when the simulator is the pilot: one path for every case
                await context.SendAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Pay, packet.CyclopsId, session, name, CyclopsDroneSeatReason.None), simulatorSession);
                break;
            case CyclopsDroneArbiter.SitResult.AlreadySeated:
                // A stale client asks again: only the pilot is told, and only of a drone that flies (a launch that is being paid is answered when it is paid)
                if (holder.Phase == CyclopsDroneArbiter.Phase.Flying)
                {
                    await context.ReplyAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, packet.CyclopsId, session, name, CyclopsDroneSeatReason.None, ScoutDroneRules.SecondsLeft(holder.EndsAt, arbiter.Clock())));
                }
                else
                {
                    await Deny(context, packet.CyclopsId, session, name, CyclopsDroneSeatReason.Busy);
                }
                break;
            case CyclopsDroneArbiter.SitResult.Occupied:
                await context.ReplyAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, packet.CyclopsId, holder.Session, holder.Name, CyclopsDroneSeatReason.Occupied));
                break;
            case CyclopsDroneArbiter.SitResult.SeatedElsewhere:
                await Deny(context, packet.CyclopsId, session, name, CyclopsDroneSeatReason.SeatedElsewhere);
                break;
            case CyclopsDroneArbiter.SitResult.CoolingDown:
                await context.ReplyAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, packet.CyclopsId, session, name, CyclopsDroneSeatReason.Cooldown, cooldownLeft));
                break;
            case CyclopsDroneArbiter.SitResult.NoPower:
                // the wait is frozen for want of power: the player is told so, and the frozen wait again (their table may have it running)
                await context.ReplyAsync(CyclopsDroneArbiter.CooldownPacket(packet.CyclopsId, cooldownLeft, true));
                await context.ReplyAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, packet.CyclopsId, session, name, CyclopsDroneSeatReason.NoPower, cooldownLeft));
                break;
        }
    }

    /// <summary>
    ///     The simulator of the Cyclops says whether its cells hold the power of a launch: the wait for the next launch is frozen while they do not, and goes on when they do (everybody is told). A report from a client
    ///     that does not simulate the Cyclops is dropped.
    /// </summary>
    private async Task Power(AuthProcessorContext context, CyclopsDroneSeat packet, SessionId session, string name)
    {
        Player? simulator = simulationOwnershipData.GetPlayerForLock(packet.CyclopsId);
        if (simulator == null || simulator.SessionId != session)
        {
            logger.ZLogDebug($"{name} reported the power of {packet.CyclopsId}, which they do not simulate; dropped");
            return;
        }
        bool powered = packet.Reason != CyclopsDroneSeatReason.NoPower;
        if (arbiter.SetPowered(packet.CyclopsId, powered, out float secondsLeft, out bool frozen))
        {
            logger.ZLogInformation($"the scout drone wait of {packet.CyclopsId} {(frozen ? "is frozen: no power" : "goes on: power is back")}, {secondsLeft:F0} s left (reported by {name})");
            await context.SendToAllAsync(CyclopsDroneArbiter.CooldownPacket(packet.CyclopsId, secondsLeft, frozen));
        }
    }

    /// <summary>The simulator's answer to a <see cref="CyclopsDroneSeatMessage.Pay" />: the pilot is named in the packet; the answer counts only from the client that was asked.</summary>
    private async Task Paid(AuthProcessorContext context, CyclopsDroneSeat answer, SessionId simulator, string simulatorName)
    {
        SessionId pilot = answer.SessionId;
        if (answer.Reason != CyclopsDroneSeatReason.None)
        {
            if (arbiter.CancelPayment(answer.CyclopsId, pilot, simulator))
            {
                logger.ZLogInformation($"{simulatorName} could not pay the scout drone of {answer.CyclopsId} ({answer.Reason})");
                CyclopsDroneSeatReason reason = answer.Reason is CyclopsDroneSeatReason.NoPower or CyclopsDroneSeatReason.NoModule ? answer.Reason : CyclopsDroneSeatReason.Unavailable;
                await context.SendAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, answer.CyclopsId, pilot, string.Empty, reason), pilot);
            }
            return;
        }

        if (!options.Value.VehicleUpgrades || !IsLiveCyclops(answer.CyclopsId) ||
            !arbiter.ConfirmPaid(answer.CyclopsId, pilot, simulator, ScoutDroneRules.LifetimeMilliseconds(LifetimeSeconds(), VehicleUpgradeSettingsRules.DEFAULT_DRONE_LIFETIME_SECONDS),
                                 ScoutDroneRules.CooldownMilliseconds(CooldownSeconds()), out CyclopsDroneArbiter.Seat flying))
        {
            logger.ZLogDebug($"{simulatorName} paid a scout drone launch that nobody waits for (it ended, timed out, or the answer is not theirs to give); dropped");
            return;
        }
        float seconds = (flying.EndsAt - flying.Since) / 1000f;
        logger.ZLogInformation($"{flying.Name}'s scout drone of {answer.CyclopsId} flies for {seconds} s (paid by {simulatorName})");
        await context.SendToAllAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, answer.CyclopsId, pilot, flying.Name, CyclopsDroneSeatReason.None, seconds, answer.PowerUsedPercent, answer.PowerLeftPercent));
    }

    private static Task Deny(AuthProcessorContext context, NitroxId cyclopsId, SessionId session, string name, CyclopsDroneSeatReason reason)
    {
        return context.ReplyAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, cyclopsId, session, name, reason));
    }

    private float LifetimeSeconds()
    {
        SubnauticaServerOptions value = options.Value;
        return VehicleUpgradeSettingsRules.Clamp(nameof(value.DroneLifetimeSeconds), value.DroneLifetimeSeconds, VehicleUpgradeSettingsRules.MIN_DRONE_LIFETIME_SECONDS, VehicleUpgradeSettingsRules.MAX_DRONE_LIFETIME_SECONDS,
                                                 VehicleUpgradeSettingsRules.DEFAULT_DRONE_LIFETIME_SECONDS, null);
    }

    private float CooldownSeconds()
    {
        SubnauticaServerOptions value = options.Value;
        return VehicleUpgradeSettingsRules.Clamp(nameof(value.DroneCooldownSeconds), value.DroneCooldownSeconds, VehicleUpgradeSettingsRules.MIN_DRONE_COOLDOWN_SECONDS, VehicleUpgradeSettingsRules.MAX_DRONE_COOLDOWN_SECONDS,
                                                 VehicleUpgradeSettingsRules.DEFAULT_DRONE_COOLDOWN_SECONDS, null);
    }

    /// <summary>The entity is a Cyclops that is not a wreck.</summary>
    private bool IsLiveCyclops(NitroxId id)
    {
        return entityRegistry.TryGetEntityById(id, out Entity? entity) && PowerTransferRules.IsCyclops(entity.TechType?.Name ?? "") && entity.Metadata is not CyclopsMetadata { IsDestroyed: true };
    }
}
