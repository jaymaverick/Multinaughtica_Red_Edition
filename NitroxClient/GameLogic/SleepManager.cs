using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class SleepManager(IPacketSender packetSender, PlayerManager playerManager)
{
    private const string LOG_TAG = "[Beds]";

    private readonly IPacketSender packetSender = packetSender;
    private readonly PlayerManager playerManager = playerManager;
    private Bed? currentBed;
    private bool isSleepInProgress;
    private float timeLastSleepBeforeEntering;

    /// <summary>The side the local player stood on when he clicked the bed (<see cref="TryUseBed" />), used when he lies down.</summary>
    private BedSide? approachSide;

    /// <summary>The other players who lie in a bed, by session: the bed, the side, and the body and blocker that were put there.</summary>
    private readonly Dictionary<SessionId, RemoteSleeper> remoteSleepers = [];

    private sealed class RemoteSleeper(NitroxId bedId, BedSide side, RemotePlayer? player, RemotePlayerBenchBlocker? blocker)
    {
        public NitroxId BedId { get; } = bedId;
        public BedSide Side { get; } = side;
        public RemotePlayer? Player { get; } = player;
        public RemotePlayerBenchBlocker? Blocker { get; } = blocker;
    }

    [MemberNotNullWhen(true, nameof(currentBed))]
    private bool IsInBed => currentBed != null;

    /// <summary>Whether the local player lies in a bed (a custom player model shows its version without gear then).</summary>
    public bool IsLocalPlayerInBed => currentBed != null;

    public bool CanExitBed => IsInBed && !isSleepInProgress;

    /// <summary>
    ///     The local player clicked a bed: whether he may lie down in it, with the others who lie in it already (<see cref="BedSpotRules" />). A refusal says why on screen.
    /// </summary>
    public bool TryUseBed(Bed bed)
    {
        approachSide = null;
        if (!bed.TryGetComponentInParent(out NitroxEntity entity, true))
        {
            return true;
        }

        BedSide side = BedSpotRules.SideOf(entity.transform.InverseTransformPoint(Player.main.transform.position).x);
        List<BedSide> taken = remoteSleepers.Values.Where(sleeper => sleeper.BedId == entity.Id).Select(sleeper => sleeper.Side).ToList();
        bool narrow = IsNarrowBed(bed);
        BedSpotRules.Answer answer = BedSpotRules.Check(narrow, taken, side);
        if (answer == BedSpotRules.Answer.FREE)
        {
            approachSide = side;
            if (taken.Count > 0)
            {
                Log.Info($"{LOG_TAG} get into bed {entity.Id} on the {side} side, the other side is taken");
            }
            return true;
        }

        Log.Info($"{LOG_TAG} refused to get into {(narrow ? "narrow" : "double")} bed {entity.Id} on the {side} side: {answer} (taken: {string.Join(", ", taken)})");
        ErrorMessage.AddMessage(Language.main.Get(answer == BedSpotRules.Answer.SIDE_TAKEN ? "Nitrox_BedSideTaken" : "Nitrox_BedTaken"));
        return false;
    }

    /// <summary>The local player lies in the bed: the server counts him as a sleeper, and the others are told where and how he lies.</summary>
    public void EnterBed(Bed bed)
    {
        currentBed = bed;
        isSleepInProgress = false;
        timeLastSleepBeforeEntering = Player.main.timeLastSleep;

        Optional<NitroxId> bedId = Optional.Empty;
        BedSide side = approachSide ?? BedSide.RIGHT;
        Vector3 localPosition = Vector3.zero;
        Quaternion localRotation = Quaternion.identity;
        if (bed.TryGetComponentInParent(out NitroxEntity entity, true))
        {
            Transform root = entity.transform;
            bedId = entity.Id;
            // The body of the others is placed where Player.main is and turned as the view model is (PlayerMovementBroadcaster): the same two, relative to the bed
            localPosition = root.InverseTransformPoint(Player.main.transform.position);
            localRotation = Quaternion.Inverse(root.rotation) * MainCameraControl.main.viewModel.transform.rotation;
            side = approachSide ?? BedSpotRules.SideOf(localPosition.x);
        }
        approachSide = null;

        List<string> bools = [];
        List<int> states = [];
        List<float> times = [];
        Animator animator = Player.main.armsController ? Player.main.armsController.GetComponent<Animator>() : null;
        AnimatorPose.Capture(animator, bools, states, times);

        Log.Info($"{LOG_TAG} lie down in bed {(bedId.HasValue ? bedId.Value.ToString() : "without an id")} on the {side} side, at {localPosition.ToString("F2")} in the bed, animator bools on: {string.Join(", ", bools)}");
        packetSender.Send(new BedEnter(bedId, side, localPosition.ToDto(), localRotation.ToDto(), bools, states, times));
    }

    public void ExitBed()
    {
        if (!IsInBed || isSleepInProgress)
        {
            return;
        }

        currentBed.ExitInUseMode(Player.main);
        Player.main.timeLastSleep = timeLastSleepBeforeEntering;
        packetSender.Send(new BedExit());
        currentBed = null;
    }

    public void OnAllPlayersSleeping()
    {
        isSleepInProgress = true;
        uGUI_PlayerSleep.main.StartSleepScreen();
    }

    public void OnSleepComplete()
    {
        if (IsInBed)
        {
            currentBed.ExitInUseMode(Player.main);
        }

        currentBed = null;
        isSleepInProgress = false;

        // The night is over for everybody: every sleeper gets up (the server sends no packet for each)
        foreach (SessionId sessionId in remoteSleepers.Keys.ToList())
        {
            RemoveRemoteSleeper(sessionId);
        }
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            remotePlayer.LeaveBed();
        }
    }

    /// <summary>Another player lay down in a bed or got up (<see cref="PlayerBedChanged" />).</summary>
    public void OnRemoteBedChanged(PlayerBedChanged packet)
    {
        RemoveRemoteSleeper(packet.SessionId);
        playerManager.TryFind(packet.SessionId, out RemotePlayer? remotePlayer);

        if (!packet.BedId.HasValue)
        {
            if (remotePlayer != null)
            {
                remotePlayer.LeaveBed();
                Log.Info($"{LOG_TAG} {remotePlayer.PlayerName} got up");
            }
            return;
        }

        NitroxId bedId = packet.BedId.Value;
        if (remotePlayer == null)
        {
            // His side is taken all the same
            remoteSleepers[packet.SessionId] = new RemoteSleeper(bedId, packet.Side, null, null);
            Log.Info($"{LOG_TAG} a player who is not in this game yet lies in bed {bedId} on the {packet.Side} side");
            return;
        }

        if (!NitroxEntity.TryGetObjectFrom(bedId, out GameObject? bedObject))
        {
            remoteSleepers[packet.SessionId] = new RemoteSleeper(bedId, packet.Side, remotePlayer, null);
            Log.Info($"{LOG_TAG} {remotePlayer.PlayerName} lies in bed {bedId} on the {packet.Side} side, a bed that is not loaded here: his body is left where it is");
            return;
        }

        // Nobody deconstructs the bed under him: his body is a child of it
        RemotePlayerBenchBlocker blocker = bedObject.EnsureComponent<RemotePlayerBenchBlocker>();
        blocker.AddPlayerToBench(remotePlayer);
        remoteSleepers[packet.SessionId] = new RemoteSleeper(bedId, packet.Side, remotePlayer, blocker);

        int layers = remotePlayer.EnterBed(bedObject.transform, packet.LocalPosition.ToUnity(), packet.LocalRotation.ToUnity(), packet.AnimatorBools, packet.AnimatorStates, packet.AnimatorTimes);
        Log.Info($"{LOG_TAG} {remotePlayer.PlayerName} lies in bed {bedId} ({bedObject.name}) on the {packet.Side} side, at {packet.LocalPosition} in the bed, {layers} of {packet.AnimatorStates.Count} animator layers put in his pose, bools on: {string.Join(", ", packet.AnimatorBools)}");
    }

    private void RemoveRemoteSleeper(SessionId sessionId)
    {
        if (!remoteSleepers.TryGetValue(sessionId, out RemoteSleeper? sleeper))
        {
            return;
        }

        remoteSleepers.Remove(sessionId);
        if (sleeper.Blocker && sleeper.Player != null)
        {
            sleeper.Blocker.RemovePlayerFromBench(sleeper.Player);
        }
    }

    private static bool IsNarrowBed(Bed bed)
    {
        return bed.TryGetComponentInParent(out Constructable constructable, true) && constructable.techType == TechType.NarrowBed;
    }
}
