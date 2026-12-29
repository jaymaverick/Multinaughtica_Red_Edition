using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Makes "follow" and "stay" of a Cuddlefish last. The game only keeps it on the loaded fish, which is made anew when the players come back to it or rejoin. While the local player controls the
/// fish, this gives it the command that the server remembers and reports every new one.
/// </summary>
public class CuteFishFollowSync : MonoBehaviour
{
    private CuteFish cuteFish;
    private WaterParkCreature waterParkCreature;

    /// <summary>What the server remembers was given to the fish since the local player controls it.</summary>
    private bool applied;
    private string appliedFollower;
    private bool wasFollowing;

    /// <summary>The cell level the fish has when it follows nobody, the one the server knows it by.</summary>
    private LargeWorldEntity.CellLevel homeLevel;
    /// <summary>The fish does not follow any more but is still kept loaded: see <see cref="ReturnToCell" />.</summary>
    private bool returnToCell;

    private void Awake()
    {
        cuteFish = GetComponent<CuteFish>();
        waterParkCreature = GetComponent<WaterParkCreature>();
        LargeWorldEntity largeWorldEntity = cuteFish.largeWorldEntity;
        if (largeWorldEntity)
        {
            homeLevel = largeWorldEntity.cellLevel <= LargeWorldEntity.CellLevel.VeryFar ? largeWorldEntity.cellLevel : largeWorldEntity.initialCellLevel;
        }
    }

    /// <summary>
    /// Ends the following without a command of the player, wherever the fish is. Only the bare value is set: the property may put the fish back into a cell, and one that is not loaded here takes the fish with it.
    /// </summary>
    public static void StopFollowing(CuteFish cuteFish)
    {
        if (cuteFish.followingPlayer)
        {
            cuteFish._followingPlayer = false;
            cuteFish.gameObject.EnsureComponent<CuteFishFollowSync>().returnToCell = true;
        }
    }

    private void Update()
    {
        if (!cuteFish.TryGetNitroxId(out NitroxId id) || !this.Resolve<SimulationOwnership>().HasAnyLockType(id) || (waterParkCreature && waterParkCreature.currentWaterPark))
        {
            applied = false;
            if (wasFollowing)
            {
                // Another player controls it now (SimulationOwnership made it follow nobody here)
                wasFollowing = false;
                returnToCell = true;
            }
            ReturnToCell();
            return;
        }

        string localPlayer = this.Resolve<LocalPlayer>().PlayerName;
        bool known = this.Resolve<CuteFishFollowers>().TryGet(id, out string follower);
        if (!applied || (known && follower != appliedFollower))
        {
            applied = true;
            appliedFollower = follower;
            // Unknown: the fish was just released and does what the game told it
            if (known && follower == localPlayer)
            {
                cuteFish.followingPlayer = true;
            }
            else if (known)
            {
                StopFollowing(cuteFish);
            }
            wasFollowing = cuteFish.followingPlayer;
            if (wasFollowing)
            {
                KeepLoaded();
                // Also when the server knows: it leaves us in control of a fish that follows us wherever we go
                Report(id, localPlayer);
            }
            return;
        }

        if (cuteFish.followingPlayer != wasFollowing)
        {
            wasFollowing = cuteFish.followingPlayer;
            if (wasFollowing)
            {
                KeepLoaded();
            }
            else
            {
                returnToCell = true;
            }
            Report(id, wasFollowing ? localPlayer : string.Empty);
        }
        ReturnToCell();
    }

    /// <summary>
    /// The swimming after the player is done by a component of its own, which is switched on on every newly loaded fish whatever the fish was told: only a new command switches it off. So it is kept in line
    /// with the command here, also on the copy of a fish that another player controls.
    /// </summary>
    private void LateUpdate()
    {
        CreatureFollowPlayer followBehaviour = cuteFish.creatureFollowPlayer;
        if (!followBehaviour || (waterParkCreature && waterParkCreature.currentWaterPark) || !cuteFish.TryGetNitroxId(out NitroxId id))
        {
            return;
        }

        bool follows = cuteFish.followingPlayer && this.Resolve<SimulationOwnership>().HasAnyLockType(id);
        if (followBehaviour.enabled != follows)
        {
            followBehaviour.enabled = follows;
            Log.Info($"[Cuddlefish] {id} swam after the player: {!follows}, corrected to {follows}");
        }
    }

    private void Report(NitroxId id, string follower)
    {
        appliedFollower = follower;
        this.Resolve<CuteFishFollowers>().Set(id, follower);
        this.Resolve<IPacketSender>().Send(new CuteFishFollowChanged(id, follower));
        Log.Info($"[Cuddlefish] {id} {(follower.Length > 0 ? "follows us" : "stays")}");
    }

    /// <summary>
    /// A fish that follows must not be unloaded with the place it was in when we outrun it: it would be left behind instead of catching up.
    /// </summary>
    private void KeepLoaded()
    {
        returnToCell = false;
        MoveToLevel(LargeWorldEntity.CellLevel.Global);
    }

    /// <summary>
    /// A fish that follows nobody any more is loaded and unloaded with its place again. Only once that place is loaded: a fish that is put into a cell that is not is gone from this game, and nobody is told.
    /// </summary>
    private void ReturnToCell()
    {
        LargeWorldEntity largeWorldEntity = cuteFish.largeWorldEntity;
        if (!returnToCell || !largeWorldEntity || (waterParkCreature && waterParkCreature.currentWaterPark) || !IsCellLoaded(homeLevel) || !IsCellLoaded(largeWorldEntity.initialCellLevel))
        {
            return;
        }

        returnToCell = false;
        cuteFish.followingPlayer = false;
        MoveToLevel(homeLevel);
    }

    private bool IsCellLoaded(LargeWorldEntity.CellLevel level)
    {
        return level > LargeWorldEntity.CellLevel.VeryFar || this.Resolve<GameLogic.Terrain>().IsCellListedAsLoaded(new AbsoluteEntityCell(transform.position.ToDto(), (int)level));
    }

    private void MoveToLevel(LargeWorldEntity.CellLevel level)
    {
        LargeWorldEntity largeWorldEntity = cuteFish.largeWorldEntity;
        if (largeWorldEntity && largeWorldEntity.cellLevel != level && LargeWorldStreamer.main && LargeWorldStreamer.main.cellManager != null)
        {
            largeWorldEntity.cellLevel = level;
            LargeWorldStreamer.main.cellManager.RegisterEntity(largeWorldEntity);
        }
    }
}
