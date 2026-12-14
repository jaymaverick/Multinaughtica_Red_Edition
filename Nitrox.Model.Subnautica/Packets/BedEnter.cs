using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     A player lay down in a bed. The server counts the sleepers (all of them in bed: the night is skipped) and tells the others where this player lies, so that they draw him lying
///     in it (<see cref="PlayerBedChanged" />). The pose is the one of the player's own body once he lies: his place and rotation relative to the bed's entity, and the state of his animator
///     (the bools that are on, and the state of each layer with its time), so the others need no knowledge of the game's bed animations.
/// </summary>
[Serializable]
public class BedEnter : Packet
{
    /// <summary>The entity of the bed (empty: the bed has no id, the player is only counted as a sleeper).</summary>
    public Optional<NitroxId> BedId { get; }
    /// <summary>The side of the bed the player got in from (<see cref="BedSide" />).</summary>
    public BedSide Side { get; }
    public NitroxVector3 LocalPosition { get; }
    public NitroxQuaternion LocalRotation { get; }
    public List<string> AnimatorBools { get; }
    public List<int> AnimatorStates { get; }
    public List<float> AnimatorTimes { get; }

    public BedEnter(Optional<NitroxId> bedId, BedSide side, NitroxVector3 localPosition, NitroxQuaternion localRotation, List<string> animatorBools, List<int> animatorStates, List<float> animatorTimes)
    {
        BedId = bedId;
        Side = side;
        LocalPosition = localPosition;
        LocalRotation = localRotation;
        AnimatorBools = animatorBools;
        AnimatorStates = animatorStates;
        AnimatorTimes = animatorTimes;
    }
}
