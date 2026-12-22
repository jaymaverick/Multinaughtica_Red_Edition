using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Keeps a Cuddlefish in place while somebody plays with it. The game only stops the fish of the player who plays, but the fish is steered by the player who simulates it: without this it
/// swims on there, and the copy of the player who plays is pulled along during the animation.
/// Only exists on a fish while it is played with.
/// </summary>
public class CuteFishPlayHold : MonoBehaviour
{
    /// <summary>
    /// The fish is let go after this many seconds even if the other player never says that they are done (they left the game during the animation).
    /// </summary>
    private const float MAX_OTHER_PLAYER_SECONDS = 30f;

    private CuteFishHandTarget handTarget;
    private Rigidbody body;
    private bool playedHere;
    private bool playedByOther;
    private float otherPlayerEndTime;
    private bool holding;

    /// <summary>
    /// Called every frame by the hand target of the fish, tells the other players when the local player starts and stops playing.
    /// </summary>
    public static void UpdatePlayedHere(CuteFishHandTarget handTarget)
    {
        bool playing = handTarget.state is CuteFishHandTarget.State.Rotate or CuteFishHandTarget.State.Play;
        CuteFish cuteFish = handTarget.cuteFish;
        if (!cuteFish)
        {
            return;
        }

        CuteFishPlayHold hold = cuteFish.GetComponent<CuteFishPlayHold>();
        if (playing == (hold && hold.playedHere) || !cuteFish.TryGetNitroxId(out NitroxId id))
        {
            return;
        }

        if (!hold)
        {
            hold = Create(cuteFish, handTarget);
        }
        hold.Resolve<IPacketSender>().Send(new CuteFishPlayChanged(id, playing));
        hold.playedHere = playing;
        hold.Refresh(); // Last, it destroys the hold when nobody plays any more
    }

    public static void SetPlayedByOther(CuteFish cuteFish, bool playing)
    {
        if (!cuteFish.TryGetComponent(out CuteFishPlayHold hold))
        {
            if (!playing)
            {
                return;
            }
            hold = Create(cuteFish, cuteFish.GetComponentInChildren<CuteFishHandTarget>(true));
        }
        hold.playedByOther = playing;
        hold.otherPlayerEndTime = Time.time + MAX_OTHER_PLAYER_SECONDS;
        hold.Refresh();
    }

    private static CuteFishPlayHold Create(CuteFish cuteFish, CuteFishHandTarget handTarget)
    {
        CuteFishPlayHold hold = cuteFish.gameObject.AddComponent<CuteFishPlayHold>();
        hold.handTarget = handTarget;
        hold.body = cuteFish.GetComponent<Rigidbody>();
        return hold;
    }

    private void FixedUpdate()
    {
        if (playedByOther && Time.time > otherPlayerEndTime)
        {
            playedByOther = false;
        }
        Refresh();
    }

    private void Refresh()
    {
        // The game stops the fish by itself for the player who both simulates it and plays with it
        bool shouldHold = playedByOther || (playedHere && !(this.TryGetNitroxId(out NitroxId id) && this.Resolve<SimulationOwnership>().HasAnyLockType(id)));
        if (shouldHold)
        {
            SetHeld(true);
        }
        else if (holding)
        {
            SetHeld(false);
        }
        holding = shouldHold;

        if (!playedHere && !playedByOther)
        {
            // At once and not at the end of the frame: a new hold can start before that
            DestroyImmediate(this);
        }
    }

    private void SetHeld(bool held)
    {
        // Looked up every time: the copy gets it with the first position of the other player and loses it when the simulation moves
        if (TryGetComponent(out RemotelyControlled remotelyControlled))
        {
            remotelyControlled.Held = held;
        }

        // While the local player still plays, the game itself lets the fish go at the end
        bool gameHolds = handTarget && handTarget.state != CuteFishHandTarget.State.None;
        if (body && body.isKinematic != held && (held || !gameHolds))
        {
            UWE.Utils.SetIsKinematicAndUpdateInterpolation(body, held, false);
        }
    }
}
