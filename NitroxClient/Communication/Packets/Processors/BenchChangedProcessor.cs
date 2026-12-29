using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using UWE;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class BenchChangedProcessor(PlayerManager remotePlayerManager) : IClientPacketProcessor<BenchChanged>
{
    /// <summary>How long the sitter's own game waits between STANDING_UP and UNSET (the stand-up cinematic's interpolationTimeOut, 0.25 s), with a little margin.</summary>
    private const float STAND_UP_TIME = 0.3f;

    private readonly PlayerManager remotePlayerManager = remotePlayerManager;

    public Task Process(ClientProcessorContext context, BenchChanged benchChanged)
    {
        if (!remotePlayerManager.TryFind(benchChanged.SessionId, out RemotePlayer remotePlayer))
        {
            Log.Error($"Couldn't find {nameof(RemotePlayer)} for {benchChanged.SessionId}");
            return Task.CompletedTask;
        }

        NitroxId benchId = benchChanged.BenchId;
        bool sittingDown = benchChanged.ChangeState == BenchChanged.BenchChangeState.SITTING_DOWN;
        NitroxEntity.TryGetObjectFrom(benchId, out GameObject bench);
        RemotePlayerBenchBlocker benchBlocker = bench ? FindBlocker(bench, benchId) : null;

        if (!sittingDown && remotePlayer.SeatBenchId != null && remotePlayer.SeatBenchId != benchId)
        {
            // A stand-up from a seat he no longer sits on (he sits on another one now): that seat is free again, the body stays seated where it is
            Log.Info($"[Chairs] {remotePlayer.PlayerName} {benchChanged.ChangeState} from {benchId}, but he sits on {remotePlayer.SeatBenchId}: only that seat is given back");
            if (benchBlocker && benchBlocker != remotePlayer.SeatBlocker)
            {
                benchBlocker.RemovePlayerFromBench(remotePlayer);
            }
            return Task.CompletedTask;
        }

        if (sittingDown && remotePlayer.SeatBenchId != null && remotePlayer.SeatBenchId != benchId)
        {
            // Sat down on another seat without a stand-up from the first one: the first seat is free again, and the body goes to the new one
            Log.Info($"[Chairs] {remotePlayer.PlayerName} sits on {benchId} while still on {remotePlayer.SeatBenchId}: moved to the new seat");
            if (remotePlayer.SeatBlocker && remotePlayer.SeatBlocker != benchBlocker)
            {
                remotePlayer.SeatBlocker.RemovePlayerFromBench(remotePlayer);
            }
            remotePlayer.RestartSeat();
        }

        if (sittingDown)
        {
            remotePlayer.SeatBenchId = benchId;
            remotePlayer.SeatBlocker = benchBlocker;
        }
        else if (benchChanged.ChangeState == BenchChanged.BenchChangeState.UNSET)
        {
            remotePlayer.SeatBenchId = null;
            remotePlayer.SeatBlocker = null;
        }

        // Gear is hidden while the player sits, and shown again (what he wears now) as soon as he starts to stand up, even if the bench itself can't be found here.
        // Not waiting for UNSET: the sitter sends it from a coroutine on the bench after the stand-up animation, which never runs if the bench is gone by then
        remotePlayer.SetSeated(sittingDown);

        if (!bench)
        {
            Log.Error($"Couldn't find GameObject for {benchId}");
            return Task.CompletedTask;
        }

        int generation = ++remotePlayer.BenchPacketGeneration;
        if (benchChanged.ChangeState == BenchChanged.BenchChangeState.UNSET)
        {
            ApplyUnset(remotePlayer, generation);
        }
        else
        {
            ApplyAnimation(remotePlayer, benchChanged.ChangeState);
        }

        if (!benchBlocker)
        {
            return Task.CompletedTask;
        }

        switch (benchChanged.ChangeState)
        {
            case BenchChanged.BenchChangeState.SITTING_DOWN:
                benchBlocker.AddPlayerToBench(remotePlayer);
                break;
            case BenchChanged.BenchChangeState.UNSET:
                benchBlocker.RemovePlayerFromBench(remotePlayer);
                break;
        }
        return Task.CompletedTask;
    }

    /// <summary>The blocker that keeps a bench with a sitter from being deconstructed: on the bench, or on the wide bench that a seat of it (MultiplayerBench) belongs to.</summary>
    private static RemotePlayerBenchBlocker FindBlocker(GameObject bench, NitroxId benchId)
    {
        if (bench.GetComponent<Constructable>())
        {
            return bench.EnsureComponent<RemotePlayerBenchBlocker>();
        }
        if (bench.transform.parent && bench.transform.parent.GetComponent<Constructable>()) // For MultiplayerBenches
        {
            return bench.transform.parent.gameObject.EnsureComponent<RemotePlayerBenchBlocker>();
        }

        Log.Error($"Couldn't find Constructable component on {benchId} or its parent");
        return null;
    }

    private static void ApplyAnimation(RemotePlayer remotePlayer, BenchChanged.BenchChangeState state)
    {
        remotePlayer.AnimationController["cinematics_enabled"] = state != BenchChanged.BenchChangeState.UNSET;
        remotePlayer.AnimationController["bench_sit"] = state == BenchChanged.BenchChangeState.SITTING_DOWN;
        remotePlayer.AnimationController["bench_stand_up"] = state == BenchChanged.BenchChangeState.STANDING_UP;
        remotePlayer.BenchAnimationState = state;
        remotePlayer.BenchAnimationStateTime = Time.time;
    }

    /// <summary>
    ///     The sitter sends UNSET STAND_UP_TIME after STANDING_UP, but on a slow connection both can arrive in the same frame (or the STANDING_UP not at all): the animator then never sees
    ///     bench_stand_up and the body stays in the seated pose. So the stand-up is played first when it was missed, and UNSET waits until it has run for that long here.
    /// </summary>
    private static void ApplyUnset(RemotePlayer remotePlayer, int generation)
    {
        if (remotePlayer.BenchAnimationState == BenchChanged.BenchChangeState.UNSET)
        {
            ApplyAnimation(remotePlayer, BenchChanged.BenchChangeState.UNSET);
            return;
        }

        if (remotePlayer.BenchAnimationState == BenchChanged.BenchChangeState.SITTING_DOWN)
        {
            Log.Info($"[Chairs] {remotePlayer.PlayerName} stood up without a stand-up packet before it, playing the stand-up first");
            ApplyAnimation(remotePlayer, BenchChanged.BenchChangeState.STANDING_UP);
        }

        float wait = STAND_UP_TIME - (Time.time - remotePlayer.BenchAnimationStateTime);
        if (wait <= 0f)
        {
            ApplyAnimation(remotePlayer, BenchChanged.BenchChangeState.UNSET);
            return;
        }

        CoroutineHost.StartCoroutine(UnsetDelayed(remotePlayer, generation, wait));
    }

    private static IEnumerator UnsetDelayed(RemotePlayer remotePlayer, int generation, float wait)
    {
        yield return new WaitForSeconds(wait);
        // A newer bench packet (he sat down again) or the player left: that one decides
        if (remotePlayer.BenchPacketGeneration != generation || !remotePlayer.Body)
        {
            yield break;
        }

        ApplyAnimation(remotePlayer, BenchChanged.BenchChangeState.UNSET);
    }
}
