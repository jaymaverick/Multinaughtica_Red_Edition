using Nitrox.Model.DataStructures;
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

    private void Awake()
    {
        cuteFish = GetComponent<CuteFish>();
        waterParkCreature = GetComponent<WaterParkCreature>();
    }

    private void Update()
    {
        if (!cuteFish.TryGetNitroxId(out NitroxId id) || !this.Resolve<SimulationOwnership>().HasAnyLockType(id) || (waterParkCreature && waterParkCreature.currentWaterPark))
        {
            applied = false;
            if (wasFollowing)
            {
                // Another player controls it now (SimulationOwnership made it follow nobody here): it is loaded and unloaded like every fish again
                wasFollowing = false;
                KeepLoaded(false);
            }
            return;
        }

        string localPlayer = this.Resolve<LocalPlayer>().PlayerName;
        bool known = this.Resolve<CuteFishFollowers>().TryGet(id, out string follower);
        if (!applied || (known && follower != appliedFollower))
        {
            applied = true;
            appliedFollower = follower;
            // Unknown: the fish was just released and does what the game told it
            if (known && cuteFish.followingPlayer != (follower == localPlayer))
            {
                cuteFish.followingPlayer = follower == localPlayer;
            }
            wasFollowing = cuteFish.followingPlayer;
            KeepLoaded(wasFollowing);
            if (wasFollowing)
            {
                // Also when the server knows: it leaves us in control of a fish that follows us wherever we go
                Report(id, localPlayer);
            }
            return;
        }

        if (cuteFish.followingPlayer != wasFollowing)
        {
            wasFollowing = cuteFish.followingPlayer;
            KeepLoaded(wasFollowing);
            Report(id, wasFollowing ? localPlayer : string.Empty);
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
    private void KeepLoaded(bool following)
    {
        LargeWorldEntity largeWorldEntity = cuteFish.largeWorldEntity;
        if (!largeWorldEntity || !LargeWorldStreamer.main || LargeWorldStreamer.main.cellManager == null)
        {
            return;
        }

        LargeWorldEntity.CellLevel level = following ? LargeWorldEntity.CellLevel.Global : largeWorldEntity.initialCellLevel;
        if (largeWorldEntity.cellLevel != level)
        {
            largeWorldEntity.cellLevel = level;
            LargeWorldStreamer.main.cellManager.RegisterEntity(largeWorldEntity);
        }
    }
}
