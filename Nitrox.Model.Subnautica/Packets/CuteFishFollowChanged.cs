using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
/// The player who controls a Cuddlefish told it to follow or to stay. The server keeps it with the world and tells everybody, so that the fish still knows when it is loaded again.
/// </summary>
[Serializable]
public class CuteFishFollowChanged : Packet
{
    public NitroxId Id { get; }

    /// <summary>
    /// The name of the player it follows, empty when it stays. The server only takes from it whether there is one: the name is the sender's.
    /// </summary>
    public string Follower { get; }

    public CuteFishFollowChanged(NitroxId id, string follower)
    {
        Id = id;
        Follower = follower;
    }
}
