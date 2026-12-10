using System;
using NitroxClient.Communication.NetworkingLayer.LiteNetLib;
using Nitrox.Model.Networking;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.GameLogic;

public partial class TimeManager
{
    private readonly NtpSyncer ntpSyncer;

    /// <summary>
    /// Whether or not the local player could obtain a correction from the global NTP server
    /// </summary>
    private bool clientOnlineMode;
    /// <summary>
    /// Local's UTC correction with a global NTP server ("real"). Client Correction = Real UTC Time - Client UTC Time
    /// </summary>
    private TimeSpan clientCorrection;


    /// <summary>
    /// Whether or not server could obtain a correction from the global NTP server
    /// </summary>
    private bool serverOnlineMode;
    /// <summary>
    /// Server's UTC correction with a global NTP server ("real"). Server Correction = Real UTC Time - Server UTC Time
    /// </summary>
    private TimeSpan serverCorrection;

    /// <summary>
    /// Correction Delta = Server UTC Time - Client UTC Time. Calculated thanks to <see cref="ClockSyncProcedure"/>
    /// </summary>
    private TimeSpan correctionDelta;

    /// <summary>
    /// What the drift of the two UTC clocks since the offset was measured has added up to, taken out a little with every <see cref="TimeChange"/> (<see cref="GameClockRules.DriftCorrection"/>).
    /// Starts again at zero whenever the measured offset changes.
    /// </summary>
    private TimeSpan driftCorrection;

    /// <summary>
    /// What has to be added to this computer's UTC clock to get the server's UTC clock (<see cref="GameClockRules.ServerUtcOffset"/>, kept on the server's clock by <see cref="driftCorrection"/>)
    /// </summary>
    public TimeSpan ServerUtcOffset => GameClockRules.ServerUtcOffset(clientOnlineMode, serverOnlineMode, clientCorrection, serverCorrection, correctionDelta) + driftCorrection;

    /// <summary>
    /// Takes out what the UTC estimate of the server has drifted, judged by a <see cref="TimeChange"/> stamped at <paramref name="serverStamp"/> that arrives now (see <see cref="GameClockRules.DriftCorrection"/>).
    /// </summary>
    /// <param name="roundTripMs">The round trip of the connection in milliseconds, negative when it is not known (then nothing is changed).</param>
    private void CorrectDrift(DateTimeOffset serverStamp, int roundTripMs)
    {
        if (roundTripMs < 0)
        {
            return;
        }

        double packetAgeSeconds = (ServerUtcNow() - serverStamp).TotalSeconds;
        double correction = GameClockRules.DriftCorrection(packetAgeSeconds, roundTripMs / 1000d);
        if (correction == 0d)
        {
            return;
        }

        driftCorrection += TimeSpan.FromTicks((long)Math.Round(correction * TimeSpan.TicksPerSecond));
        Log.Info($"[Clock] the estimate of the server's UTC clock had drifted: the packet arrived {packetAgeSeconds:F3} s after its stamp with a round trip of {roundTripMs} ms, " +
                 $"moved by {correction:+0.000;-0.000} s, drift corrected since the join {driftCorrection.TotalSeconds:+0.000;-0.000;0.000} s");
    }

    public DateTimeOffset ServerUtcNow()
    {
        // With NTP on both sides: Server UTC Time + Server correction = Client UTC Time + Client correction, so Server UTC Time = Client UTC Time + Client correction - Server correction.
        // In any other case we can only rely on the clock sync procedure (Server UTC Time = Client UTC Time + correction delta)
        return DateTimeOffset.UtcNow + ServerUtcOffset;
    }

    public void SetCorrectionDelta(long remoteTimeDelta)
    {
        correctionDelta = new TimeSpan(remoteTimeDelta);
        driftCorrection = TimeSpan.Zero;
        Log.Info($"OFFLINE mode: delta = {correctionDelta}");
    }

    public void SetClientCorrectionData(bool clientOnlineMode, TimeSpan correctionOffset)
    {
        this.clientOnlineMode = clientOnlineMode;
        clientCorrection = correctionOffset;
        driftCorrection = TimeSpan.Zero;
        Log.Info($"Client ONLINE: correction = {correctionOffset}");
    }

    public void SetServerCorrectionData(bool serverOnlineMode, long serverUtcCorrectionTicks)
    {
        TimeSpan newServerCorrection = new(serverUtcCorrectionTicks);
        if (this.serverOnlineMode != serverOnlineMode || serverCorrection != newServerCorrection)
        {
            // A new measurement (the offline server sends the same values with every packet: those do not undo the drift correction)
            driftCorrection = TimeSpan.Zero;
        }
        this.serverOnlineMode = serverOnlineMode;
        serverCorrection = newServerCorrection;
        Log.Info($"Server ONLINE: correction = {serverCorrection}");
    }

    /// <summary>
    /// The one retry of the NTP sync a client without NTP makes once it learns that the server has it (see <see cref="TimeManager.ProcessUpdate"/>).
    /// </summary>
    private bool ntpRetryAttempted;

    public void AttemptNtpSync()
    {
        // The syncer of this client is complete after the initial sync, so a later request is never handed to the callback below (NtpSyncer.Complete ends early). Every call would only start a
        // NetManager (a socket and a thread) that nothing stops again, once per TimeChange (every minute) for the rest of the session: one try is all it can do.
        if (ntpRetryAttempted)
        {
            return;
        }
        ntpRetryAttempted = true;

        ntpSyncer.Setup((onlineMode, correction) =>
        {
            if (onlineMode)
            {
                SetClientCorrectionData(onlineMode, correction);
            }
        });
        ntpSyncer.RequestNtpService();
    }
}
