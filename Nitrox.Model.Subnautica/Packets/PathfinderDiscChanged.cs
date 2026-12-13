using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>What a <see cref="PathfinderDiscChanged" /> says happened to the discs of a Pathfinder Tool.</summary>
public enum PathfinderDiscChange : byte
{
    /// <summary>A disc was thrown (or, sent to a joining player, is out) at <see cref="PathfinderDiscChanged.Position" />.</summary>
    Placed = 0,

    /// <summary>The disc <see cref="PathfinderDiscChanged.DiscId" /> came to rest at <see cref="PathfinderDiscChanged.Position" />.</summary>
    Settled = 1,

    /// <summary>Every disc of the tool was taken back (the player held the alt tool key), or the tool is gone.</summary>
    Cleared = 2
}

/// <summary>
/// The discs of a Pathfinder Tool (the game's <c>DiveReel</c>, docs/coop/PATHFINDER.md): in the game the discs are local objects of the tool that only the thrower sees. The thrower's client tells the server about
/// each throw, where the disc came to rest and a reset; the server keeps the discs of each tool (by the tool's id), saves them with the world and passes every change on to everybody else, who draw copies of the
/// discs. A client that joins is sent the discs that are out as <see cref="PathfinderDiscChange.Placed" /> packets without a push. The discs belong to the tool, not to the player: whoever holds the tool
/// can take them back.
/// </summary>
[Serializable]
public class PathfinderDiscChanged : Packet
{
    public PathfinderDiscChange Change { get; }

    /// <summary>The Pathfinder Tool that the discs belong to.</summary>
    public NitroxId ReelId { get; }

    /// <summary>The disc (made up by the thrower's client; unused for <see cref="PathfinderDiscChange.Cleared" />).</summary>
    public NitroxId DiscId { get; }

    public NitroxVector3 Position { get; }

    public NitroxQuaternion Rotation { get; }

    /// <summary>The direction of the push of a throw (a unit vector), or zero for a disc that is placed where it is.</summary>
    public NitroxVector3 ThrowDirection { get; }

    /// <summary>The first disc of the tool (it has the start marker instead of an arrow). Filled in by the server.</summary>
    public bool First { get; }

    /// <summary>The player who threw the disc or cleared the discs (the server puts the sender's name in).</summary>
    public string PlayerName { get; }

    public PathfinderDiscChanged(PathfinderDiscChange change, NitroxId reelId, NitroxId discId, NitroxVector3 position, NitroxQuaternion rotation, NitroxVector3 throwDirection, bool first, string playerName)
    {
        Change = change;
        ReelId = reelId;
        DiscId = discId;
        Position = position;
        Rotation = rotation;
        ThrowDirection = throwDirection;
        First = first;
        PlayerName = playerName;
    }
}
