using System.Collections;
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

        // Gear is hidden while the player sits, and shown again (what he wears now) as soon as he starts to stand up, even if the bench itself can't be found here.
        // Not waiting for UNSET: the sitter sends it from a coroutine on the bench after the stand-up animation, which never runs if the bench is gone by then
        remotePlayer.SetSeated(benchChanged.ChangeState == BenchChanged.BenchChangeState.SITTING_DOWN);

        if (!NitroxEntity.TryGetObjectFrom(benchChanged.BenchId, out GameObject bench))
        {
            Log.Error($"Couldn't find GameObject for {benchChanged.BenchId}");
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

        RemotePlayerBenchBlocker benchBlocker;
        if (bench.GetComponent<Constructable>())
        {
            benchBlocker = bench.EnsureComponent<RemotePlayerBenchBlocker>();
        }
        else if (bench.transform.parent.GetComponent<Constructable>()) // For MultiplayerBenches
        {
            benchBlocker = bench.transform.parent.gameObject.EnsureComponent<RemotePlayerBenchBlocker>();
        }
        else
        {
            Log.Error($"Couldn't find Constructable component on {benchChanged.BenchId} or its parent");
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
