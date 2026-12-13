using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     The Scout Drones of the Cyclopses (feature group 3, station 4): which player flies the drone of which Cyclops, until when, and how long each Cyclops waits before its next launch. One drone per Cyclops, the
///     first request wins, and a player flies one drone at a time. A launch is first <see cref="Phase.Paying" /> (the simulator of the Cyclops pays the energy) and then <see cref="Phase.Flying" /> until its time is up.
///     The drone itself is no entity: every client puts a copy of it in its world when it is told of the launch (<see cref="CyclopsDroneSeat" />) and moves it by the pilot's <see cref="CyclopsDronePose" />.
///     Kept in memory only, nothing here is saved (a drone does not outlive a restart, and neither does a cooldown).
/// </summary>
/// <remarks>The seats are kept by session, by value (never by <see cref="Player" />, who may have reconnected under another session). Every method that ends a seat returns it, and the caller broadcasts it.</remarks>
internal sealed class CyclopsDroneArbiter(IPacketSender packetSender) : ISessionCleaner
{
    internal enum Phase
    {
        /// <summary>The launch was asked for and the simulator was asked to pay it; no drone flies yet.</summary>
        Paying,

        /// <summary>The drone flies until <see cref="Seat.EndsAt" />.</summary>
        Flying
    }

    /// <summary>
    ///     A launch. <see cref="Since" /> is when the payment was asked for (or when the drone took off), <see cref="EndsAt" /> when its time is up (flying only), <see cref="CooldownMilliseconds" /> the cooldown that
    ///     starts when it ends (it was set when the drone took off, so a change of the settings meanwhile does not change it), <see cref="Simulator" /> the client that was asked to pay.
    /// </summary>
    internal readonly record struct Seat(NitroxId CyclopsId, SessionId Session, string Name, Phase Phase, long Since, long EndsAt, long CooldownMilliseconds, SessionId Simulator);

    internal enum SitResult
    {
        Seated,
        AlreadySeated,
        Occupied,
        SeatedElsewhere,
        NotAPlayer,
        CoolingDown
    }

    private readonly IPacketSender packetSender = packetSender;
    private readonly Lock gate = new();
    private readonly Dictionary<NitroxId, Seat> seatByCyclops = [];
    private readonly Dictionary<SessionId, NitroxId> cyclopsBySession = [];
    private readonly Dictionary<NitroxId, long> cooldownUntil = [];

    /// <summary>The clock of the flights, the payments and the cooldowns, in milliseconds; a test sets its own.</summary>
    internal Func<long> Clock { get; set; } = () => Environment.TickCount64;

    public int Count
    {
        get
        {
            lock (gate)
            {
                return seatByCyclops.Count;
            }
        }
    }

    // ---- the launches

    /// <summary>
    ///     The first request for a Cyclops whose drone is free and not cooling down wins: the seat is <see cref="Phase.Paying" /> until <see cref="ConfirmPaid" />. The same player asking again for the launch they have is
    ///     <see cref="SitResult.AlreadySeated" />; a Cyclops whose drone another player flies is <see cref="SitResult.Occupied" /> (<paramref name="holder" /> is the pilot); a player who flies the drone of another Cyclops is
    ///     <see cref="SitResult.SeatedElsewhere" />; a Cyclops that waits for its cooldown is <see cref="SitResult.CoolingDown" /> (<paramref name="cooldownLeft" /> is what is left of it, seconds).
    /// </summary>
    public SitResult TrySit(NitroxId cyclopsId, SessionId session, string name, out Seat holder, out float cooldownLeft, SessionId simulator = default)
    {
        long now = Clock();
        lock (gate)
        {
            holder = default;
            cooldownLeft = 0f;
            if (!session.IsPlayer)
            {
                return SitResult.NotAPlayer;
            }
            if (seatByCyclops.TryGetValue(cyclopsId, out Seat seated))
            {
                holder = seated;
                return seated.Session == session ? SitResult.AlreadySeated : SitResult.Occupied;
            }
            if (cyclopsBySession.ContainsKey(session))
            {
                return SitResult.SeatedElsewhere;
            }
            if (cooldownUntil.TryGetValue(cyclopsId, out long until))
            {
                if (until > now)
                {
                    cooldownLeft = ScoutDroneRules.SecondsLeft(until, now);
                    return SitResult.CoolingDown;
                }
                cooldownUntil.Remove(cyclopsId);
            }
            holder = new Seat(cyclopsId, session, name ?? string.Empty, Phase.Paying, now, 0L, 0L, simulator);
            seatByCyclops[cyclopsId] = holder;
            cyclopsBySession[session] = cyclopsId;
            return SitResult.Seated;
        }
    }

    /// <inheritdoc cref="TrySit(NitroxId, SessionId, string, out Seat, out float, SessionId)" />
    public SitResult TrySit(NitroxId cyclopsId, SessionId session, string name, out Seat holder)
    {
        return TrySit(cyclopsId, session, name, out holder, out _);
    }

    /// <summary>
    ///     The simulator <paramref name="simulator" /> paid the launch of <paramref name="pilot" />: the drone flies for <paramref name="lifetimeMilliseconds" /> from now and the cooldown that follows it is
    ///     <paramref name="cooldownMilliseconds" />. False when there is no such launch waiting for that simulator (it ended meanwhile, it was paid already, the answer is from somebody else or too late).
    /// </summary>
    public bool ConfirmPaid(NitroxId cyclopsId, SessionId pilot, SessionId simulator, long lifetimeMilliseconds, long cooldownMilliseconds, out Seat flying)
    {
        long now = Clock();
        lock (gate)
        {
            flying = default;
            if (!seatByCyclops.TryGetValue(cyclopsId, out Seat seat) || seat.Session != pilot || seat.Phase != Phase.Paying || seat.Simulator != simulator ||
                now - seat.Since > ScoutDroneRules.PAY_TIMEOUT_MILLISECONDS)
            {
                return false;
            }
            flying = seat with { Phase = Phase.Flying, Since = now, EndsAt = now + Math.Max(1000L, lifetimeMilliseconds), CooldownMilliseconds = Math.Max(0L, cooldownMilliseconds) };
            seatByCyclops[cyclopsId] = flying;
            return true;
        }
    }

    /// <summary>The launch of this pilot was not paid (no power, no module, the simulator could not): the seat is given up and no cooldown starts. False when there is no such launch waiting.</summary>
    public bool CancelPayment(NitroxId cyclopsId, SessionId pilot, SessionId simulator)
    {
        lock (gate)
        {
            if (!seatByCyclops.TryGetValue(cyclopsId, out Seat seat) || seat.Session != pilot || seat.Phase != Phase.Paying || seat.Simulator != simulator)
            {
                return false;
            }
            Remove(seat, Clock());
            return true;
        }
    }

    /// <summary>The pilot leaves the console (or their drone's time is up): the drone is gone. Only the pilot of that Cyclops can. The seat that ended, if there was one.</summary>
    public IReadOnlyList<Seat> Leave(NitroxId cyclopsId, SessionId session)
    {
        lock (gate)
        {
            if (seatByCyclops.TryGetValue(cyclopsId, out Seat seat) && seat.Session == session)
            {
                return [Remove(seat, Clock())];
            }
            return [];
        }
    }

    /// <summary>Whether this session flies (or is launching) the drone of that Cyclops.</summary>
    public bool IsOperator(SessionId session, NitroxId cyclopsId)
    {
        lock (gate)
        {
            return cyclopsBySession.TryGetValue(session, out NitroxId seated) && seated.Equals(cyclopsId);
        }
    }

    /// <summary>Whether this session flies the drone of that Cyclops now (paid, and its time not over): only then is a pose of it passed on.</summary>
    public bool IsFlying(SessionId session, NitroxId cyclopsId)
    {
        long now = Clock();
        lock (gate)
        {
            return cyclopsBySession.TryGetValue(session, out NitroxId seated) && seated.Equals(cyclopsId) && seatByCyclops.TryGetValue(cyclopsId, out Seat seat) && seat.Phase == Phase.Flying &&
                   !ScoutDroneRules.IsOverdue(seat.EndsAt, now);
        }
    }

    public bool TryGetOperator(NitroxId cyclopsId, out Seat seat)
    {
        lock (gate)
        {
            return seatByCyclops.TryGetValue(cyclopsId, out seat);
        }
    }

    public IReadOnlyList<Seat> Snapshot()
    {
        lock (gate)
        {
            return seatByCyclops.Values.ToList();
        }
    }

    /// <summary>Seconds left of the cooldown of that Cyclops (0 when it may launch).</summary>
    public float CooldownLeft(NitroxId cyclopsId)
    {
        long now = Clock();
        lock (gate)
        {
            return cooldownUntil.TryGetValue(cyclopsId, out long until) ? ScoutDroneRules.SecondsLeft(until, now) : 0f;
        }
    }

    /// <summary>This player is done as a pilot, whatever the reason (disconnected, died): the drone, if they had one, is gone.</summary>
    public IReadOnlyList<Seat> ReleaseSession(SessionId session)
    {
        lock (gate)
        {
            if (!cyclopsBySession.TryGetValue(session, out NitroxId cyclopsId) || !seatByCyclops.TryGetValue(cyclopsId, out Seat seat))
            {
                return [];
            }
            return [Remove(seat, Clock())];
        }
    }

    /// <summary>The Cyclops was destroyed (it is a wreck, or gone): its drone is gone and its cooldown is forgotten.</summary>
    public IReadOnlyList<Seat> CyclopsGone(NitroxId cyclopsId)
    {
        lock (gate)
        {
            cooldownUntil.Remove(cyclopsId);
            if (!seatByCyclops.TryGetValue(cyclopsId, out Seat seat))
            {
                return [];
            }
            seatByCyclops.Remove(cyclopsId);
            cyclopsBySession.Remove(seat.Session);
            return [seat];
        }
    }

    /// <summary>The player changed the sub root they are in: a pilot who is no longer in their Cyclops loses the drone.</summary>
    public IReadOnlyList<Seat> PlayerMoved(SessionId session, Optional<NitroxId> nowIn)
    {
        lock (gate)
        {
            if (!cyclopsBySession.TryGetValue(session, out NitroxId cyclopsId))
            {
                return [];
            }
            if (nowIn.HasValue && nowIn.Value.Equals(cyclopsId))
            {
                return [];
            }
            if (!seatByCyclops.TryGetValue(cyclopsId, out Seat seat))
            {
                return [];
            }
            return [Remove(seat, Clock())];
        }
    }

    /// <summary>
    ///     The launches that are over without anybody saying so: a drone past its time and the grace (<see cref="ScoutDroneRules.IsOverdue" />, the pilot's client froze) and a payment that was never answered
    ///     (<see cref="ScoutDroneRules.PAY_TIMEOUT_MILLISECONDS" />). They are removed; the caller tells everybody.
    /// </summary>
    public (IReadOnlyList<Seat> TimedOut, IReadOnlyList<Seat> Unpaid) Sweep()
    {
        long now = Clock();
        lock (gate)
        {
            if (seatByCyclops.Count == 0)
            {
                return ([], []);
            }
            List<Seat> timedOut = [];
            List<Seat> unpaid = [];
            foreach (Seat seat in seatByCyclops.Values.ToList())
            {
                if (seat.Phase == Phase.Flying && ScoutDroneRules.IsOverdue(seat.EndsAt, now))
                {
                    timedOut.Add(Remove(seat, now));
                }
                else if (seat.Phase == Phase.Paying && now - seat.Since > ScoutDroneRules.PAY_TIMEOUT_MILLISECONDS)
                {
                    unpaid.Add(Remove(seat, now));
                }
            }
            return (timedOut, unpaid);
        }
    }

    /// <summary>The cooldown that starts when this seat ended, seconds (none for a launch that never flew).</summary>
    public static float CooldownSecondsOf(Seat seat)
    {
        return seat.Phase == Phase.Flying ? seat.CooldownMilliseconds / 1000f : 0f;
    }

    /// <summary>Removes the seat (under the lock); a drone that flew starts the cooldown of its Cyclops.</summary>
    private Seat Remove(Seat seat, long now)
    {
        seatByCyclops.Remove(seat.CyclopsId);
        cyclopsBySession.Remove(seat.Session);
        if (seat.Phase == Phase.Flying && seat.CooldownMilliseconds > 0)
        {
            cooldownUntil[seat.CyclopsId] = now + seat.CooldownMilliseconds;
            if (cooldownUntil.Count > 32)
            {
                // Cyclopses come and go: forget the cooldowns that are over
                foreach (NitroxId over in cooldownUntil.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToList())
                {
                    cooldownUntil.Remove(over);
                }
            }
        }
        return seat;
    }

    // ---- telling people

    /// <summary>Tells everybody that these drones are gone (everybody but <paramref name="except" /> when it is given, for a player who is gone), each with the cooldown that started.</summary>
    public async Task BroadcastEndedAsync(IReadOnlyList<Seat> ended, CyclopsDroneSeatReason reason, SessionId? except = null)
    {
        foreach (Seat seat in ended)
        {
            CyclopsDroneSeat packet = new(CyclopsDroneSeatMessage.Released, seat.CyclopsId, seat.Session, seat.Name, reason, CooldownSecondsOf(seat));
            if (except.HasValue)
            {
                await packetSender.SendPacketToOthersAsync(packet, except.Value);
            }
            else
            {
                await packetSender.SendPacketToAllAsync(packet);
            }
        }
    }

    /// <summary>Tells a client that joined about the drones that fly (with their time) and about the Cyclopses that wait for a cooldown.</summary>
    public async Task SendSnapshotAsync(SessionId session)
    {
        long now = Clock();
        List<Seat> flying;
        List<(NitroxId CyclopsId, float Seconds)> cooling;
        lock (gate)
        {
            flying = seatByCyclops.Values.Where(seat => seat.Phase == Phase.Flying).ToList();
            cooling = cooldownUntil.Where(pair => pair.Value > now).Select(pair => (pair.Key, ScoutDroneRules.SecondsLeft(pair.Value, now))).ToList();
        }
        foreach (Seat seat in flying)
        {
            await packetSender.SendPacketAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Seated, seat.CyclopsId, seat.Session, seat.Name, CyclopsDroneSeatReason.None, ScoutDroneRules.SecondsLeft(seat.EndsAt, now)),
                                               session);
        }
        foreach ((NitroxId cyclopsId, float seconds) in cooling)
        {
            await packetSender.SendPacketAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Cooldown, cyclopsId, default, string.Empty, CyclopsDroneSeatReason.Cooldown, seconds), session);
        }
    }

    /// <summary>Ends the launches that are over without anybody saying so (<see cref="Sweep" />) and tells everybody; the pilot of an unpaid launch is told that it got no answer.</summary>
    public async Task SweepAsync()
    {
        (IReadOnlyList<Seat> timedOut, IReadOnlyList<Seat> unpaid) = Sweep();
        await BroadcastEndedAsync(timedOut, CyclopsDroneSeatReason.TimeUp);
        foreach (Seat seat in unpaid)
        {
            await packetSender.SendPacketAsync(new CyclopsDroneSeat(CyclopsDroneSeatMessage.Denied, seat.CyclopsId, seat.Session, seat.Name, CyclopsDroneSeatReason.NoAnswer), seat.Session);
        }
    }

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        await BroadcastEndedAsync(ReleaseSession(args.Session.Id), CyclopsDroneSeatReason.Disconnected, args.Session.Id);
    }
}
