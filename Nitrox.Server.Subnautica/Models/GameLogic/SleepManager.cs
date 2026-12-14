using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

internal sealed class SleepManager(IPacketSender packetSender, PlayerManager playerManager, TimeService timeService, ILogger<SleepManager> logger) : ISessionCleaner
{
    private const string LOG_TAG = "[Beds]";

    /// <summary>Duration of the sleep animation/screen fade in seconds.</summary>
    private const float SLEEP_DURATION = 5f;
    /// <summary>Time to skip when sleeping. From Bed.kSleepEndTime - Bed.kSleepStartTime (1188 - 792 = 396).</summary>
    private const float SLEEP_TIME_SKIP_SECONDS = 396f;

    private readonly IPacketSender packetSender = packetSender;
    private readonly TimeService timeService = timeService;
    private readonly ThreadSafeSet<SessionId> sessionIdsInBed = [];
    private bool isSleepInProgress;
    private readonly PlayerManager playerManager = playerManager;
    private readonly ILogger<SleepManager> logger = logger;

    public async Task PlayerEnteredBed(Player player, BedEnter packet)
    {
        if (!sessionIdsInBed.Add(player.SessionId))
        {
            return;
        }

        // The others draw him lying in the bed (only a bed with an id can be found on their side)
        if (packet.BedId.HasValue)
        {
            logger.ZLogInformation($"{LOG_TAG} {player.Name} lies down in bed {packet.BedId.Value} on the {packet.Side} side, at {packet.LocalPosition} in the bed, {packet.AnimatorBools.Count} animator bools on ({string.Join(", ", packet.AnimatorBools)}), {packet.AnimatorStates.Count} animator layers");
            await packetSender.SendPacketToOthersAsync(PlayerBedChanged.LayDown(player.SessionId, packet), player.SessionId);
        }
        else
        {
            logger.ZLogInformation($"{LOG_TAG} {player.Name} lies down in a bed without an id: counted as a sleeper, the others do not see him in it");
        }

        await BroadcastStatus();
        if (!isSleepInProgress && AreAllPlayersInBed())
        {
            await StartSleep();
        }
    }

    public async Task PlayerExitedBed(Player player)
    {
        if (!sessionIdsInBed.Remove(player.SessionId))
        {
            return;
        }

        logger.ZLogInformation($"{LOG_TAG} {player.Name} got up");
        await packetSender.SendPacketToOthersAsync(PlayerBedChanged.GotUp(player.SessionId), player.SessionId);
        await BroadcastStatus();
    }

    private bool AreAllPlayersInBed()
    {
        int totalPlayers = playerManager.GetConnectedPlayers().Count;
        return totalPlayers > 0 && sessionIdsInBed.Count >= totalPlayers;
    }

    private async Task BroadcastStatus()
    {
        int totalPlayers = playerManager.GetConnectedPlayers().Count;
        await packetSender.SendPacketToAllAsync(new SleepStatusUpdate(sessionIdsInBed.Count, totalPlayers));
    }

    private async Task StartSleep()
    {
        isSleepInProgress = true;
        sessionIdsInBed.Clear();

        logger.ZLogInformation($"{LOG_TAG} every player is in bed: the night is skipped");
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(SLEEP_DURATION));
            await timeService.SkipTimeAsync(TimeSpan.FromSeconds(SLEEP_TIME_SKIP_SECONDS));
            await packetSender.SendPacketToAllAsync(new SleepComplete());
        } finally
        {
            isSleepInProgress = false;
        }
    }

    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        if (sessionIdsInBed.Remove(args.Session.Id))
        {
            // His bed is free again for the others (his body is gone from their games anyway)
            logger.ZLogInformation($"{LOG_TAG} a player left the game while lying in bed, the others are told his place is free");
            await packetSender.SendPacketToOthersAsync(PlayerBedChanged.GotUp(args.Session.Id), args.Session.Id);
        }
        // If sleep is already in progress, let it complete - don't cancel just because someone disconnected
        if (isSleepInProgress)
        {
            return;
        }
        if (sessionIdsInBed.Count <= 0)
        {
            return;
        }

        // Send to all players except the disconnecting one
        SleepStatusUpdate packet = new(sessionIdsInBed.Count, args.NewSessionTotal);
        await packetSender.SendPacketToOthersAsync(packet, args.Session.Id);

        // Check if remaining players are now all sleeping (disconnected player was the only one awake)
        if (args.NewSessionTotal > 0 && sessionIdsInBed.Count >= args.NewSessionTotal)
        {
            await StartSleep();
        }
    }
}
